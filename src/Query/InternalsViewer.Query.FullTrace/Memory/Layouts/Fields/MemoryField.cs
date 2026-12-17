using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

public sealed record MemoryField(string Name, int Offset, int Length, bool IsHex = false)
{
    private const char AnySuffix = '*';

    public IReadOnlyList<string> Writers { get; init; } = [];

    public bool IsNumber { get; init; }

    public string? Structure { get; init; }

    public string? Target { get; init; }

    internal bool IsArray { get; init; }

    public string? CountField { get; init; }

    internal string? Condition { get; init; }

    internal bool IsObjectArray { get; init; }

    internal string? NextField { get; init; }

    internal bool IsPointerArray { get; init; }

    public bool IsFunction { get; init; }

    public bool IsBytes { get; init; }

    public bool IsText { get; init; }

    public bool IsLiteral { get; init; }

    internal bool IsRepeated { get; init; }

    public MemoryFieldDecoder? Decoder { get; init; }

    public MemoryFieldFormat? Format { get; init; }

    public bool IsPointer => Length == sizeof(ulong) && !IsNumber;

    internal bool IsWrittenBy(string writer)
        => Writers.Any(w => w[^1] == AnySuffix ? writer.StartsWith(w[..^1], StringComparison.Ordinal) : writer == w);
}
