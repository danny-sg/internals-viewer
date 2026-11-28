using System.Data;
using InternalsViewer.Internals.Annotations;
using InternalsViewer.Internals.Converters;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Parsers;
using InternalsViewer.Internals.Engine.Records;
using InternalsViewer.Internals.Engine.Records.CdRecordType;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Internals.Interfaces.Engine;
using InternalsViewer.Internals.Metadata.Structures;
using InternalsViewer.Internals.Services.Loaders.Records.Fields;

namespace InternalsViewer.Internals.Services.Loaders.Records.Cd;

/// <summary>
/// Loader for records in the CD (Column Descriptor) format
/// </summary>
/// <remarks>
/// CD format is used for compressed records and is a different format to the standard FixedVar record format.
/// 
/// Every column has a CD (Column Descriptor) byte which describes the column data.
/// 
/// The layout is:
/// 
///     - Header
///         1 byte bit array setting flags for the row
///         
///     - CD (Column Descriptor) Region
///         Either 1 or 2 bytes for the number of columns
///         
///         Then 4 bits per column to describe the length of the column data either specifically for the short region
///         or generally for the long region
///         
///     - Short Data Region 
///         The short data region is for values where the length has been specified in the CD region.
///         
///         - Short Data Cluster Array
///         
///             Short columns are grouped into clusters of 30. The short data cluster array describes the length of
///             each cluster, a byte for each length that can be used to find the offset. This can be used to shortcut
///             finding the column data
///             
///             The size of the array is (Short Column Count - 1) / 30.
///             
///             The first cluster is directly after the cluster array, so less than 30 columns and there is no array.
///     
///     Long Data Region
///         Data longer than 8 bytes.
///         
///         The region has three parts:
///         
///         1. Offset Array
///         
///             - Header - 1 byte 
///             - Entry Count - 2 bytes
///             - Offset Entry Array - 2 bytes per offset
///             
///         2. Long Data Cluster Array
///         
///         3. Long Data
///         
///         Defined by the offset array
///         
///     Special Information 
///     
///         Indicated by the header byte. It could be a forwarding pointer, back pointer, or version info.
/// </remarks>
public class CdRecordLoader<TStructure>(ILogger<CdRecordLoader<TStructure>> logger)
    where TStructure : ColumnStructure
{
    /// <summary>
    /// Columns are grouped into clusters of 30 in the short and long data regions
    /// </summary>
    private const int ClusterSize = 30;

    private ILogger<CdRecordLoader<TStructure>> Logger { get; } = logger;

    public CdIndexRecord Load(AllocationUnitPage page, ushort slotOffset, Structure<TStructure> structure)
    {
        int currentPosition = slotOffset;

        var record = new CdIndexRecord(page.CompressionInfo!)
        {
            Offset = slotOffset,
            RowIdentifier = new RowIdentifier(page.PageAddress, slotOffset),
            IsMarkEnabled = page.IsMarkEnabled
        };

        LoadHeader(record, page.Data, currentPosition);

        currentPosition += sizeof(byte);

        if (record.RecordType == CompressedRecordType.Forwarding)
        {
            LoadForwardingRecord(record);

            return record;
        }

        var columnCountSize = LoadColumnCount(record, page.Data, currentPosition);

        record.MarkProperty(nameof(record.ColumnCount), currentPosition, columnCountSize);

        currentPosition += columnCountSize;

        LoadColumnDescriptorArray(record, page.Data, currentPosition);

        var columnDescriptorArraySize = (int)Math.Ceiling(record.ColumnCount / 2.0);

        record.MarkProperty(nameof(record.ColumnDescriptors), currentPosition, columnDescriptorArraySize);

        currentPosition += (int)Math.Ceiling(record.ColumnCount / 2.0);

        LoadShortDataRegion(record, structure, page.CompressionInfo?.AnchorRecord, page.Data, (ushort)currentPosition);

        if (record.HasLongDataRegion)
        {
            // Calculate the size of the short data region
            currentPosition += record.ColumnDescriptors.Sum(c => c.Size);

            LoadLongDataRegion(record, structure, page.CompressionInfo?.AnchorRecord, page.Data, currentPosition);
        }

        return record;
    }

    /// <summary>
    /// Loads the header byte
    /// </summary>
    /// <remarks>
    /// Bit 0 - CD Record Field Flag
    /// Bit 1 - If the record uses row versioning
    /// Bit 2 - 4 - Record Type - <see cref="CompressedRecordType"/>
    /// Bit 5 - If the record has a long data region
    /// </remarks>
    public void LoadHeader(CdRecord record, byte[] data, int offset)
    {
        record.Header = data[offset];

        record.IsCompressedDataRecord = (record.Header & 0b00000001) != 0;
        record.HasVersioning = (record.Header & 0b00000010) != 0;
        record.HasLongDataRegion = (record.Header & 0b00100000) != 0;

        record.RecordType = (CompressedRecordType)((record.Header >> 2) & 7);

        if (record.IsMarkEnabled)
        {
            var tags = new List<string> { record.RecordType.ToString() };

            tags.AddIf("Compressed", record.IsCompressedDataRecord);
            tags.AddIf("Has Long Data Region", record.HasLongDataRegion);
            tags.AddIf("Has Versioning", record.HasVersioning);

            record.MarkProperty(nameof(record.Header), offset, sizeof(byte), [.. tags]);
        }
    }

    /// <summary>
    /// Loads Short Data Region
    /// </summary>
    /// <remarks>
    /// Short Data Region:
    /// 
    ///     Short Data Cluster Array | Short Fields
    /// </remarks>
    private static void LoadShortDataRegion(CdIndexRecord record,
                                            Structure<TStructure> structure,
                                            CdRecord? anchorRecord,
                                            byte[] data,
                                            ushort offset)
    {
        var currentPosition = offset;

        ParseShortDataClusterArray(record, data, currentPosition);

        currentPosition += (ushort)record.ShortDataClusterArray.Length;

        LoadShortFields(record, structure, anchorRecord, data, currentPosition);
    }

    /// <summary>
    /// Loads Long Data Region
    /// </summary>
    /// <remarks>
    /// Short Data Region:
    /// 
    ///     Long Data Header | Long Data Offset Count | Long Data Offset Array | Long Data Cluster Array | Long Data
    /// </remarks>
    private static void LoadLongDataRegion(CdIndexRecord record,
                                           Structure<TStructure> structure,
                                           CdRecord? anchorRecord,
                                           byte[] data,
                                           int offset)
    {
        var currentPosition = offset;

        record.LongDataHeader = data[currentPosition];

        record.MarkProperty(nameof(record.LongDataHeader), currentPosition, sizeof(byte));

        currentPosition += sizeof(byte);

        record.LongDataOffsetCount = BitConverter.ToUInt16(data, currentPosition);

        record.MarkProperty(nameof(record.LongDataOffsetCount), currentPosition, sizeof(short));

        currentPosition += sizeof(ushort);

        record.LongDataOffsetArray = RecordHelpers.GetOffsetArray(data, record.LongDataOffsetCount, currentPosition);

        record.MarkProperty(nameof(record.LongDataOffsetArray),
                            currentPosition,
                            record.LongDataOffsetCount * sizeof(ushort));

        currentPosition += record.LongDataOffsetCount * sizeof(ushort);

        ParseLongDataClusterArray(record, data, currentPosition);

        record.MarkProperty(nameof(record.LongDataClusterArray),
                            currentPosition,
                            record.LongDataClusterArray.Length);

        currentPosition += record.LongDataClusterArray.Length;

        LoadLongFields(currentPosition, record, anchorRecord, structure, data);
    }

    private static void ParseLongDataClusterArray(CdRecord record, byte[] data, int offset)
    {
        var longDataClusterArraySize = (record.ColumnCount - 1) / ClusterSize;

        record.LongDataClusterArray = data[offset..(offset + longDataClusterArraySize)];

        if (longDataClusterArraySize > 0)
        {
            record.MarkProperty(nameof(record.LongDataClusterArray), offset, longDataClusterArraySize);
        }
    }

    private static void ParseShortDataClusterArray(CdRecord record, byte[] data, int offset)
    {
        var shortDataClusterArraySize = (record.ColumnCount - 1) / ClusterSize;

        record.ShortDataClusterArray = data[offset..(offset + shortDataClusterArraySize)];

        if (shortDataClusterArraySize > 0)
        {
            record.MarkProperty(nameof(record.ShortDataClusterArray), offset, shortDataClusterArraySize);
        }
    }

    private static void LoadForwardingRecord(CdRecord record)
    {
        throw new NotImplementedException();
    }

    /// <summary>
    /// Column Count
    /// </summary>
    /// <remarks>
    /// Either a 1 or 2 byte integer giving the total number of columns in the record.
    /// 
    /// The first bit indicates if the column count is 1 or 2 bytes. If it is set/high it is 2, else 1.
    /// </remarks>
    private static short LoadColumnCount(CdRecord record, byte[] data, int offset)
    {
        short size;

        if ((data[offset] & 0x80) != 0)
        {
            // Check if the first bit is high, if it is it indicates 2-byte int - stored big-endian with flag bit
            // cleared
            size = 2;

            record.ColumnCount = (short)(((data[offset] ^ 0x80) << 8) | data[offset + 1]);
        }
        else
        {
            size = 1;

            record.ColumnCount = data[offset];
        }

        return size;
    }

    private static void LoadShortFields(CdIndexRecord record,
                                        Structure<TStructure> structure,
                                        CdRecord? anchorRecord,
                                        byte[] data,
                                        ushort offset)
    {
        for (var i = 0; i < record.ColumnCount; i++)
        {
            var cluster = i / ClusterSize;

            var columnDescriptor = record.ColumnDescriptors[i];

            if (columnDescriptor.Value == ColumnDescriptorFlag.Long)
            {
                continue;
            }

            if (i >= structure.Columns.Count && columnDescriptor.Value == ColumnDescriptorFlag.SixByteShort)
            {
                // 6 bytes post columns is the Down Page Pointer
                record.DownPagePointer = PageAddressParser.Parse(data.AsSpan(offset, PageAddress.Size));

                record.MarkProperty(nameof(CdIndexRecord.DownPagePointer), offset, PageAddress.Size);

                continue;
            }

            var field = new CdRecordField(structure.Columns[i], record) { IsMarkEnabled = record.IsMarkEnabled };

            field.Cluster = cluster;

            if (structure.Columns[i].DataType == SqlDbType.Bit)
            {
                // A bit takes no data bytes. The descriptor is the value: NULL, EMPTY (false) or BIT_COLUMN (true)
                field.Length = 1;
                field.IsNull = columnDescriptor.Value == ColumnDescriptorFlag.Null;
                field.Data = new ReadOnlyMemory<byte>([(byte)(columnDescriptor.Value == ColumnDescriptorFlag.BitTrue ? 1 : 0)]);
            }
            else
            {
                var size = columnDescriptor.Size;

                field.IsNull = columnDescriptor.Value == ColumnDescriptorFlag.Null;
                field.Length = size;

                field.IsPageSymbol = columnDescriptor.Value == ColumnDescriptorFlag.PageSymbol;

                if (size > 0)
                {
                    field.Data = data.AsMemory(offset, size);

                    field.Offset = offset;
                    offset += size;
                }
            }

            field.AnchorField = anchorRecord?.Fields
                                             .Cast<CdRecordField>()
                                             .FirstOrDefault(f => f.ColumnStructure.ColumnId == i + 1);

            if (record.IsMarkEnabled)
            {
                string[] tags = ["Short Field", .. GetFieldCompressionTags(field)];

                record.MarkValue(ItemType.ShortFieldValue, field.Name, field, field.Offset, field.Length, tags);
            }

            record.Fields.Add(field);
        }
    }

    private static void LoadLongFields(int offset,
                                       CdRecord record,
                                       IRecord? anchorRecord,
                                       Structure<TStructure> structure,
                                       byte[] data)
    {
        var columnIndex = 0;
        ushort previousOffset = 0;

        for (var i = 0; i < record.ColumnCount; i++)
        {
            var cluster = i / ClusterSize;

            if (record.ColumnDescriptors[i].Value == ColumnDescriptorFlag.Long)
            {
                var nextOffset = record.LongDataOffsetArray[columnIndex];

                var field = new CdRecordField(structure.Columns[i], record) { IsMarkEnabled = record.IsMarkEnabled };

                field.Cluster = cluster;
                field.Length = (ushort)(RecordHelpers.DecodeOffset(nextOffset) - previousOffset);
                field.Offset = (ushort)(offset + previousOffset);
                field.Data = data.AsMemory(field.Offset, field.Length);

                var isLob = (nextOffset & 0x8000) == 0x8000;

                field.AnchorField = anchorRecord?.Fields
                                                 .Cast<CdRecordField>()
                                                 .FirstOrDefault(f => f.ColumnStructure.ColumnId == i + 1);

                record.Fields.Add(field);

                if (isLob)
                {
                    field.MarkProperty(nameof(field.BlobInlineRoot));

                    field.BlobInlineRoot = LobFieldLoader.Load(field.Data.ToArray(), field.Offset, field.IsMarkEnabled);
                }

                if (record.IsMarkEnabled)
                {
                    string[] tags = ["Long Field", ..GetFieldCompressionTags(field)];

                    record.MarkValue(ItemType.LongFieldValue,
                                     field.Name, 
                                     field, 
                                     field.Offset, 
                                     field.Length,
                                     [.. tags]);
                }

                previousOffset = RecordHelpers.DecodeOffset(nextOffset);

                columnIndex++;
            }
        }
    }

    private static string[] GetFieldCompressionTags(CdRecordField field)
    {
        var hasAnchor = field.AnchorField is { IsNull: false, Data.IsEmpty: false };

        if (field.IsPageSymbol)
        {
            var dictionaryEntry = CompressedDataConverter.DecodeInternalInt(field.Data.ToArray(), 0);

            if (hasAnchor)
            {
                return [$"Anchor + Dictionary Entry {dictionaryEntry}"];
            }

            return [$"Dictionary Entry {dictionaryEntry}"];
        }

        if (hasAnchor)
        {
            return ["Anchor"];
        }

        return [];
    }

    /// <summary>
    /// Loads the CD (column descriptor) array.
    /// </summary>
    /// <remarks>
    /// The CD array describes the length of each column in the record. Each column has a 4-bit value, a byte describes
    /// two columns.
    /// </remarks>
    private static void LoadColumnDescriptorArray(CdRecord record, byte[] data, int offset)
    {
        var columnDescriptors = new List<ColumnDescriptor>();
        var bytePosition = offset;

        var isMarkEnabled = record.IsMarkEnabled;

        var column = 1;

        while (column <= record.ColumnCount)
        {
            var byteValue = data[bytePosition];

            // Get the first four bits by masking with 15 (00001111)
            var value1 = (byte)(byteValue & 15);

            var item1 = new ColumnDescriptor(value1) { IsMarkEnabled = isMarkEnabled };

            if (isMarkEnabled)
            {
                item1.MarkValue(ItemType.ColumnDescriptor,
                                $"Column {column}",
                                value1,
                                bytePosition,
                                sizeof(byte),
                                [item1.ToString()]);
            }

            columnDescriptors.Add(item1);

            column++;

            // If there are still columns to process, parse the next four bits
            if (column <= record.ColumnCount)
            {
                // Get the last four bits by shifting right 4 bits
                var value2 = (byte)(byteValue >> 4);

                var item2 = new ColumnDescriptor(value2) { IsMarkEnabled = isMarkEnabled };

                if (isMarkEnabled)
                {
                    item2.MarkValue(ItemType.ColumnDescriptor,
                                    $"Column {column}",
                                    value2,
                                    bytePosition,
                                    sizeof(byte),
                                    [item2.ToString()]);
                }

                columnDescriptors.Add(item2);

                column++;
            }

            bytePosition++;
        }

        record.ColumnDescriptors = [.. columnDescriptors];
    }
}