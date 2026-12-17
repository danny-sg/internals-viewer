using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;

public sealed record ColumnBinding(int Index,
                                   int Ordinal,
                                   int RecordOffset,
                                   int ValueOffset,
                                   int StatusOffset,
                                   int? LengthOffset,
                                   int MaximumLength,
                                   byte Type,
                                   ColumnBindingFlags Flags,
                                   ulong ColumnAttributes,
                                   ulong InfrequentData,
                                   byte Precision = 0,
                                   byte Scale = 0)
{
    public bool IsVariableLength => RecordOffset < 0;

    public int VariableIndex => IsVariableLength ? -RecordOffset : 0;

    internal bool IsByReference => (Flags & ColumnBindingFlags.ByReference) != 0;

    internal int ValueLength => IsByReference ? sizeof(ulong) : MaximumLength;
}
