using System.Diagnostics.CodeAnalysis;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.UI.App.Models;

namespace InternalsViewer.UI.App.Helpers.Trace;

public static class TextLabel
{
    public const string OffsetSeparator = MemoryLabelText.OffsetSeparator;

    private const char Quote = '"';

    private const char TypeSeparator = ' ';

    private const string TruncatedSuffix = " (Truncated)";

    [return: NotNullIfNotNull(nameof(label))]
    public static string? Shorten(string? label) => MemoryLabelText.Shorten(label);

    public static string GetOffsetText(string label, long offset) => MemoryLabelText.GetOffsetText(label, offset);

    public static string GetFieldText(string label, string? field, long offset) => MemoryLabelText.GetFieldText(label, field, offset);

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
