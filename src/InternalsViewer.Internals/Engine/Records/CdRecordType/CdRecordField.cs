using System.Diagnostics;
using InternalsViewer.Internals.Converters;
using InternalsViewer.Internals.Engine.Records.Blob.BlobPointers;
using InternalsViewer.Internals.Metadata.Structures;

namespace InternalsViewer.Internals.Engine.Records.CdRecordType;

internal sealed class CdRecordField(ColumnStructure columnStructure, CdRecord parentRecord)
    : RecordField(columnStructure)
{
    public int Cluster { get; set; }

    public int AnchorLength { get; set; }

    public CdRecordField? AnchorField { get; set; }

    public BlobField? BlobInlineRoot { get; set; }

    public CdRecord Record { get; set; } = parentRecord;

    public short SymbolOffset { get; set; }

    public bool IsPageSymbol { get; set; }

    public override string Value
    {
        get
        {
            // A NULL reads as an empty string, the same as in an uncompressed record
            if (IsNull)
            {
                return string.Empty;
            }

            if (IsPageSymbol)
            {
                return GetPageSymbolValue();
            }

            if (AnchorField is { IsNull: false, Data.IsEmpty: false })
            {
                return GetValueWithAnchor();
            }

            return CompressedDataConverter.CompressedBinaryToString(Data.Span,
                                                                    ColumnStructure.DataType,
                                                                    ColumnStructure.Precision,
                                                                    ColumnStructure.Scale);
        }
    }

    public override T? GetValue<T>()
        where T : default
    {
        if (IsNull)
        {
            return default;
        }

        var source = DecompressData();

        if (source.IsEmpty)
        {
            return default;
        }

        var (expanded, dataType) = CompressedDataConverter.Expand(source.Span, ColumnStructure.DataType, ColumnStructure.Scale);

        return DataConverter.GetValue<T>(expanded,
                                         dataType,
                                         ColumnStructure.Precision,
                                         ColumnStructure.Scale);
    }

    private ReadOnlyMemory<byte> DecompressData()
    {
        if (IsPageSymbol)
        {
            var dictionaryEntry = CompressedDataConverter.DecodeInternalInt(Data.ToArray(), 0);

            ReadOnlyMemory<byte> dictionaryValue =
                Record.CompressionInfo.CompressionDictionary?.DictionaryEntries[dictionaryEntry].Data ?? [];

            if (AnchorField is { IsNull: false, Data.IsEmpty: false })
            {
                return ExpandAnchor(dictionaryValue.Span);
            }

            return dictionaryValue;
        }

        if (AnchorField is { IsNull: false, Data.IsEmpty: false })
        {
            return Data.IsEmpty ? AnchorField.Data : ExpandAnchor(Data.Span);
        }

        return Data;
    }

    /// <summary>
    /// Uses the anchor field to expand the compressed data
    /// </summary>
    /// <remarks>
    /// In row compression the anchor record represents the longest prefix that could be used. Values don't necessarily
    /// use the whole anchor value.
    /// 
    /// The length of the anchor is determined by the first one or two bytes of the data. If the first bit is set, the anchor length is 2 
    /// bytes long, else it is 1 byte long.
    /// 
    /// The anchor length determines how many bytes of the anchor is used, then the rest of the data is appended.
    /// </remarks>
    /// <param name="fieldData">
    /// The field data representing the length of the anchor and suffix data
    /// </param>
    private byte[] ExpandAnchor(ReadOnlySpan<byte> fieldData)
    {
        AnchorLength = CompressedDataConverter.DecodeInternalInt([.. fieldData], 0);

        var dataOffset = (fieldData[0] & 0x80) != 0 ? 2 : 1;

        var compositeData = new byte[AnchorLength + fieldData.Length - dataOffset];

        Debug.Assert(AnchorField != null, nameof(AnchorField) + " != null");

        var anchorCopyLength = Math.Min(AnchorLength, AnchorField.Data.Length);

        AnchorField.Data.Span[..anchorCopyLength].CopyTo(compositeData);

        fieldData[dataOffset..].CopyTo(compositeData.AsSpan(AnchorLength));

        return compositeData;
    }

    private string GetValueWithAnchor()
    {
        if (!Data.IsEmpty)
        {
            var compositeData = ExpandAnchor(Data.Span);

            return CompressedDataConverter.CompressedBinaryToString(compositeData,
                                                                    ColumnStructure.DataType,
                                                                    ColumnStructure.Precision,
                                                                    ColumnStructure.Scale);
        }

        return CompressedDataConverter.CompressedBinaryToString(AnchorField!.Data.Span,
                                                                ColumnStructure.DataType,
                                                                ColumnStructure.Precision,
                                                                ColumnStructure.Scale);
    }

    private string GetPageSymbolValue()
    {
        var dictionaryEntry = CompressedDataConverter.DecodeInternalInt(Data.ToArray(), 0);

        ReadOnlySpan<byte> dictionaryValue = Record.CompressionInfo.CompressionDictionary?.DictionaryEntries[dictionaryEntry].Data ?? [];

        string value;

        if (AnchorField is { IsNull: false, Data.IsEmpty: false })
        {
            var compositeData = ExpandAnchor(dictionaryValue);

            value = CompressedDataConverter.CompressedBinaryToString(compositeData,
                                                                     ColumnStructure.DataType,
                                                                     ColumnStructure.Precision,
                                                                     ColumnStructure.Scale);
        }
        else
        {
            value = CompressedDataConverter.CompressedBinaryToString(dictionaryValue,
                                                                     ColumnStructure.DataType,
                                                                     ColumnStructure.Precision,
                                                                     ColumnStructure.Scale);
        }

        return value;
    }
}
