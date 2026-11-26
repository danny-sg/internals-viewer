using System.Diagnostics.CodeAnalysis;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.UI.App.Models;

namespace InternalsViewer.UI.App.Helpers;

public static class TextLabel
{
    public const string OffsetSeparator = " +0x";

    private const char Quote = '"';

    private const char TypeSeparator = ' ';

    private const string TruncatedSuffix = " (Truncated)";

    [return: NotNullIfNotNull(nameof(label))]
    public static string? Shorten(string? label) => label is null or [Quote, ..] ? label : TypeNameText.Shorten(label);

    public static string GetOffsetText(string label, long offset) => offset == 0 ? label : $"{label}{OffsetSeparator}{offset:X}";

    public static string GetFieldText(string label, string? field, long offset)
        => field is null ? GetOffsetText(label, offset) : $"{label}.{field}";

    public static StringValue? GetString(string? label)
    {
        if (label is null)
        {
            return null;
        }

        var isTruncated = label.EndsWith(TruncatedSuffix, StringComparison.Ordinal);

        var text = isTruncated ? label[..^TruncatedSuffix.Length] : label;

        var start = text.IndexOf(Quote);

        if (start < 0 || text.Length - start < 2 || text[^1] != Quote)
        {
            return null;
        }

        if (start == 0)
        {
            return new StringValue(text[1..^1], isTruncated);
        }

        return start > 1 && text[start - 1] == TypeSeparator
            ? new StringValue(text[(start + 1)..^1], isTruncated) { Type = text[..(start - 1)] }
            : null;
    }
}
