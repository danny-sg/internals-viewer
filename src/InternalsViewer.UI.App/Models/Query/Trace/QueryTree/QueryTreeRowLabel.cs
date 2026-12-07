using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public static class QueryTreeRowLabel
{
    private const char WordSeparator = ' ';

    public static int GetSpan(IReadOnlyList<QueryTreeRow> rows, int index)
    {
        var depth = rows[index].Depth;

        var span = 1;

        while (index + span < rows.Count
               && (rows[index + span].Depth > depth || rows[index + span].Depth == depth && rows[index + span].Label.Length == 0))
        {
            span++;
        }

        return span;
    }

    public static int GetLabelIndex(IReadOnlyList<QueryTreeRow> rows, int index, int column)
    {
        for (var label = index; label >= 0 && rows[label].Depth > column; label--)
        {
            if (rows[label].Depth == column + 1 && rows[label].Label.Length > 0)
            {
                return label;
            }
        }

        return -1;
    }

    public static int GetLineDepth(QueryTreeRow row) => row.Label.Length > 0 ? Math.Max(row.Depth - 1, 0) : row.Depth;

    public static IReadOnlyList<string> Wrap(string label, int lineCount, Func<string, double> measure)
    {
        var words = label.Split(WordSeparator, StringSplitOptions.RemoveEmptyEntries);

        return lineCount < 2 || words.Length < 2 ? [label] : Split(words, 0, Math.Min(lineCount, words.Length), measure).Lines;
    }

    private static (List<string> Lines, double Width) Split(string[] words, int start, int lineCount, Func<string, double> measure)
    {
        var whole = string.Join(WordSeparator, words[start..]);

        (List<string> Lines, double Width) best = ([whole], measure(whole));

        if (lineCount < 2)
        {
            return best;
        }

        for (var end = start + 1; end < words.Length; end++)
        {
            var first = string.Join(WordSeparator, words[start..end]);

            var rest = Split(words, end, lineCount - 1, measure);

            var width = Math.Max(measure(first), rest.Width);

            if (width < best.Width)
            {
                best = ([first, .. rest.Lines], width);
            }
        }

        return best;
    }
}
