using System.Diagnostics.CodeAnalysis;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Memory.History.Labels;

public static class MemoryLabelText
{
    public const string OffsetSeparator = " +0x";

    private const char Quote = '"';

    [return: NotNullIfNotNull(nameof(label))]
    public static string? Shorten(string? label) => label is null or [Quote, ..] ? label : TypeNameText.Shorten(label);

    public static string GetOffsetText(string label, long offset) => offset == 0 ? label : $"{label}{OffsetSeparator}{offset:X}";

    public static string GetFieldText(string label, string? field, long offset)
        => field is null ? GetOffsetText(label, offset) : $"{label}.{field}";
}
