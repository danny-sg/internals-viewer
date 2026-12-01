using InternalsViewer.Internals.Annotations;
using InternalsViewer.Internals.Metadata.Structures;

namespace InternalsViewer.Internals.Engine.Records.Data;

public sealed class SparseVector : DataStructure
{
    internal SparseVector(byte[] sparseRecord, TableStructure structure, DataRecord parentRecord, short recordOffset)
    {
        Data = sparseRecord;
        Structure = structure;
        ParentRecord = parentRecord;
        RecordOffset = recordOffset;
    }

    public byte[] Data { get; set; }

    public ushort[] Offset { get; set; } = [];

    public short RecordOffset { get; set; }

    internal DataRecord ParentRecord { get; set; }

    internal TableStructure Structure { get; set; }
}