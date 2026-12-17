using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public static class QueryTreeRowLabel
{
    private const char WordSeparator = ' ';

    public static int GetSpan(IReadOnlyList<QueryTreeRow> rows, int index, int column)
    {
        var span = 1;

        while (index + span < rows.Count && rows[index + span].Depth > column && GetFirstColumn(rows[index + span]) > column)
        {
            span++;
        }

        return span;
    }

    public static int GetTableSpan(IReadOnlyList<QueryTreeRow> rows, int index) => GetSpan(rows, index, rows[index].Depth);

    public static int GetLabelIndex(IReadOnlyList<QueryTreeRow> rows, int index, int column)
    {
        for (var label = index; label >= 0 && rows[label].Depth > column; label--)
        {
            if (HasLabel(rows[label], column))
            {
                return label;
            }
        }

        return -1;
    }

    public static int GetFirstColumn(QueryTreeRow row) => row.Label.Length > 0 ? row.Depth - 1 - row.OuterLabels.Length : row.Depth;

    public static bool HasLabel(QueryTreeRow row, int column) => column >= 0 && column >= GetFirstColumn(row) && column < row.Depth;

    public static string GetText(QueryTreeRow row, int column)
        => column == row.Depth - 1 ? row.Label : GetOuterLabel(row, column).Text;

    public static QueryTreeOuterLabel GetOuterLabel(QueryTreeRow row, int column) => row.OuterLabels[row.Depth - 2 - column];

    public static Action? GetToggleList(QueryTreeRow row, int column)
        => column == row.Depth - 1 ? row.ToggleList : HasLabel(row, column) ? GetOuterLabel(row, column).ToggleList : null;

    public static bool IsListCollapsed(QueryTreeRow row, int column)
        => column == row.Depth - 1 ? row.IsListCollapsed : HasLabel(row, column) && GetOuterLabel(row, column).IsListCollapsed;

    public static int GetListColumn(QueryTreeRow row)
    {
        for (var column = row.Depth - 1; column >= Math.Max(GetFirstColumn(row), 0); column--)
        {
            if (GetToggleList(row, column) is not null)
            {
                return column;
            }
        }

        return -1;
    }

    public static bool IsInElement(IReadOnlyList<QueryTreeRow> rows, int index, int depth)
    {
        for (var row = index; row >= 0 && rows[row].Depth >= depth; row--)
        {
            if (rows[row].Depth == depth)
            {
                return rows[row].Index.Length > 0;
            }
        }

        return false;
    }

    public static int GetLineDepth(QueryTreeRow row) => row.Label.Length > 0 ? Math.Max(GetFirstColumn(row), 0) : row.Depth;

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
