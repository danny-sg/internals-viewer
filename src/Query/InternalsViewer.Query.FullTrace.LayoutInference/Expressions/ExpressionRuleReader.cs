using System.Globalization;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Symbols.Categories;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionRuleReader
{
    private const string TreeFileType = "CompilationTree";

    public const string MatchKey = "Match";

    public const string JumpKey = "Jump";

    private const string NamesStart = "names[";

    private const char NamesEnd = ']';

    private const char NameSeparator = ';';

    private const char NameValueSeparator = '=';

    private const int ColumnCount = 6;

    public static List<ExistingExpressionRule> Read()
    {
        var rules = new List<ExistingExpressionRule>();

        using var reader = DefinitionFile.Open(TreeFileType);

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            if (columns.Length == ColumnCount && columns[0] is MatchKey or JumpKey)
            {
                rules.Add(new ExistingExpressionRule(columns[0],
                                                     columns[1],
                                                     columns[2],
                                                     columns[3],
                                                     GlobPattern.Parse(columns[4]),
                                                     line,
                                                     ReadNames(columns[5])));
            }
        }

        return rules;
    }

    public static Dictionary<long, string> ReadNames(string format)
    {
        var names = new Dictionary<long, string>();

        var start = format.IndexOf(NamesStart, StringComparison.Ordinal);

        var end = format.LastIndexOf(NamesEnd);

        if (start < 0 || end < start)
        {
            return names;
        }

        foreach (var pair in format[(start + NamesStart.Length)..end].Split(NameSeparator))
        {
            var parts = pair.Split(NameValueSeparator, 2);

            if (parts.Length == 2 && long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                names[value] = parts[1];
            }
        }

        return names;
    }
}
