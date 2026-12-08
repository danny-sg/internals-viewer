using System.Text;
using System.Text.RegularExpressions;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal static partial class ProbeReader
{
    private const string DirectivePrefix = "-- #";

    private const string ProbeKey = "Probe";

    private const string FindKey = "Find";

    private const string ClearBufferPoolKey = "Clear Buffer Pool";

    private const string ClassMarker = "in ";

    private const string ScriptPattern = "*.sql";

    private const string SetupFolder = "Setup";

    private const char KeySeparator = ':';

    private const char ValueSeparator = '=';

    private const char Quote = '\'';

    private const char ReferenceStart = '{';

    private const char ReferenceEnd = '}';

    private const char Space = ' ';

    private const char LineEnd = '\n';

    private const char CarriageReturn = '\r';

    public static List<string> GetSetupScripts(string folder)
    {
        var setup = Path.Combine(folder, SetupFolder);

        return Directory.Exists(setup) ? [.. Directory.GetFiles(setup, ScriptPattern).Order(StringComparer.Ordinal)] : [];
    }

    public static List<Probe> Read(string folder)
    {
        var probes = Directory.GetFiles(folder, ScriptPattern)
                              .Order(StringComparer.Ordinal)
                              .SelectMany(ReadFile)
                              .ToList();

        if (probes.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } repeated)
        {
            throw new ProbeException($"More than one probe is named {repeated.Key}");
        }

        return probes;
    }

    public static IEnumerable<string> SplitBatches(string sql)
        => GoPattern().Split(sql).Where(b => !string.IsNullOrWhiteSpace(b));

    private static IEnumerable<Probe> ReadFile(string path)
    {
        foreach (var batch in SplitBatches(File.ReadAllText(path)))
        {
            string? name = null;

            var finds = new List<ProbeFind>();

            var isClearBufferPool = false;

            var sql = new StringBuilder();

            foreach (var line in batch.Split(LineEnd).Select(l => l.TrimEnd(CarriageReturn)))
            {
                var text = line.Trim();

                if (!text.StartsWith(DirectivePrefix, StringComparison.Ordinal))
                {
                    sql.AppendLine(line);

                    continue;
                }

                var directive = text[DirectivePrefix.Length..];

                var separator = directive.IndexOf(KeySeparator);

                var key = (separator > 0 ? directive[..separator] : directive).Trim();

                var value = separator > 0 ? directive[(separator + 1)..].Trim() : string.Empty;

                switch (key)
                {
                    case ProbeKey when value.Length > 0:
                        name = value;
                        break;

                    case FindKey:
                        finds.Add(ReadFind(path, value));
                        break;

                    case ClearBufferPoolKey when separator < 0:
                        isClearBufferPool = true;
                        break;

                    default:
                        throw new ProbeException($"Unknown directive in {path}: {text}");
                }
            }

            var sqlText = sql.ToString().Trim();

            if (name is null)
            {
                throw new ProbeException($"A batch in {path} has no {DirectivePrefix} {ProbeKey}: line");
            }

            if (sqlText.Length == 0)
            {
                throw new ProbeException($"Probe {name} in {path} has no query");
            }

            yield return new Probe(name, path, sqlText, finds, isClearBufferPool);
        }
    }

    private static ProbeFind ReadFind(string path, string text)
    {
        var separator = text.IndexOf(ValueSeparator);

        var name = separator > 0 ? text[..separator].Trim() : string.Empty;

        var rest = separator > 0 ? text[(separator + 1)..].Trim() : string.Empty;

        var end = rest.Length == 0 ? 0 : GetValueEnd(rest);

        if (name.Length == 0 || end <= 0)
        {
            throw new ProbeException($"Find in {path} is not <Name> = <Value> [in <Class>]: {text}");
        }

        var value = rest[..end];

        var remainder = rest[end..].Trim();

        if (remainder.Length == 0)
        {
            return new ProbeFind(name, value, null);
        }

        if (!remainder.StartsWith(ClassMarker, StringComparison.OrdinalIgnoreCase) || remainder.Length == ClassMarker.Length)
        {
            throw new ProbeException($"Find in {path} has text after its value that is not in <Class>: {text}");
        }

        return new ProbeFind(name, value, remainder[ClassMarker.Length..].Trim());
    }

    private static int GetValueEnd(string text) => text[0] switch
    {
        Quote => text.IndexOf(Quote, 1) + 1,
        ReferenceStart => text.IndexOf(ReferenceEnd) + 1,
        _ => text.IndexOf(Space) is > 0 and var space ? space : text.Length
    };

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex GoPattern();
}
