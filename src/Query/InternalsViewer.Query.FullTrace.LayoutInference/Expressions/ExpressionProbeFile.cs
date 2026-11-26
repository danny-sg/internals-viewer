using System.Text;
using InternalsViewer.Query.FullTrace.Helpers;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionProbeFile
{
    private const string Extension = ".expression.psv";

    private const string NewLine = "\r\n";

    private const string Header = "# The expression probe this trace recorded, read by the expression derivation" + NewLine
                                  + "# Key|Value" + NewLine;

    private const string NameKey = "Name";

    private const string FamilyKey = "Family";

    private const string ValuesKey = "Values";

    private const string VariantKey = "Variant";

    private const string SqlKey = "Sql";

    private const char LineEnd = '\n';

    private const char CarriageReturn = '\r';

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static string GetPath(string tracePath) => Path.ChangeExtension(tracePath, null) + Extension;

    public static ExpressionProbe? Read(string tracePath)
    {
        var path = GetPath(tracePath);

        if (!File.Exists(path))
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        var sql = new List<string>();

        foreach (var line in File.ReadLines(path))
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var separator = line.IndexOf(DefinitionFile.Separator);

            if (separator <= 0)
            {
                throw new InvalidDataException($"Unreadable line in {path}: {line}");
            }

            if (line[..separator] == SqlKey)
            {
                sql.Add(line[(separator + 1)..]);
            }
            else
            {
                values[line[..separator]] = line[(separator + 1)..];
            }
        }

        return values.TryGetValue(NameKey, out var name)
               && values.TryGetValue(FamilyKey, out var family)
               && values.TryGetValue(VariantKey, out var variant)
            ? new ExpressionProbe(name, family, values.GetValueOrDefault(ValuesKey, string.Empty), variant, string.Join(LineEnd, sql))
            : throw new InvalidDataException($"{path} does not name the probe, its family and its variant");
    }

    public static void Write(string tracePath, ExpressionProbe probe)
    {
        var text = new StringBuilder(Header);

        text.Append($"{NameKey}|{probe.Name}{NewLine}");

        text.Append($"{FamilyKey}|{probe.Family}{NewLine}");

        text.Append($"{ValuesKey}|{probe.Values}{NewLine}");

        text.Append($"{VariantKey}|{probe.Variant}{NewLine}");

        foreach (var line in GetLines(probe.SqlText))
        {
            text.Append($"{SqlKey}|{line}{NewLine}");
        }

        File.WriteAllText(GetPath(tracePath), text.ToString(), TextEncoding);
    }

    public static bool IsCaptured(string tracePath, ExpressionProbe probe)
        => File.Exists(tracePath)
           && File.Exists(GetPath(tracePath))
           && Read(tracePath) is { } captured
           && captured == probe with { SqlText = string.Join(LineEnd, GetLines(probe.SqlText)) };

    private static IEnumerable<string> GetLines(string sql) => sql.Split(LineEnd).Select(l => l.TrimEnd(CarriageReturn));
}
