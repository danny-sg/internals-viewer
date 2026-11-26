using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static partial class ExpressionProbeReader
{
    public const string Folder = "Expressions";

    private const string DirectivePrefix = "-- #";

    private const string ExpressionsKey = "Expressions";

    private const string VariantKey = "Variant";

    private const string ValuesKey = "Values";

    private const string VariantPlaceholder = "{Variant}";

    private const string ScriptPattern = "*.sql";

    private const string NameSeparator = " - ";

    private const char KeySeparator = ':';

    private const char NameValueSeparator = '=';

    private const char ValueSeparator = '|';

    private const char LineEnd = '\n';

    private const char CarriageReturn = '\r';

    private const int MinimumVariantCount = 2;

    private static readonly char[] ReservedCharacters = ['|', ';', '=', '[', ']', '{', '}'];

    public static List<ExpressionProbe> Read(string probeFolder)
    {
        var folder = Path.Combine(probeFolder, Folder);

        if (!Directory.Exists(folder))
        {
            return [];
        }

        var probes = Directory.GetFiles(folder, ScriptPattern)
                              .Order(StringComparer.Ordinal)
                              .SelectMany(ReadFile)
                              .ToList();

        if (probes.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } repeated)
        {
            throw new ProbeException($"More than one expression probe is named {repeated.Key}");
        }

        return probes;
    }

    private static IEnumerable<ExpressionProbe> ReadFile(string path)
    {
        foreach (var batch in ProbeReader.SplitBatches(File.ReadAllText(path)))
        {
            string? family = null;

            var variants = new List<(string Label, string Text)>();

            var contexts = new List<(string Name, string[] Values)>();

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

                var key = separator > 0 ? directive[..separator].Trim() : string.Empty;

                var value = separator > 0 ? directive[(separator + 1)..].Trim() : string.Empty;

                switch (key)
                {
                    case ExpressionsKey when value.Length > 0:
                        family = ReadName(path, text, value);
                        break;

                    case VariantKey:
                        variants.Add(ReadPair(path, text, value));
                        break;

                    case ValuesKey:
                        contexts.Add(ReadValues(path, text, value));
                        break;

                    default:
                        throw new ProbeException($"Unknown directive in {path}: {text}");
                }
            }

            foreach (var probe in GetProbes(path, family, variants, contexts, sql.ToString().Trim()))
            {
                yield return probe;
            }
        }
    }

    private static List<ExpressionProbe> GetProbes(string path,
                                                   string? family,
                                                   List<(string Label, string Text)> variants,
                                                   List<(string Name, string[] Values)> contexts,
                                                   string template)
    {
        if (family is null)
        {
            throw new ProbeException($"A batch in {path} has no {DirectivePrefix} {ExpressionsKey}: line");
        }

        if (variants.Count < MinimumVariantCount)
        {
            throw new ProbeException($"{family} in {path} needs a {DirectivePrefix} {VariantKey}: line for each variant, and at least two");
        }

        if (!template.Contains(VariantPlaceholder, StringComparison.Ordinal))
        {
            throw new ProbeException($"The query of {family} in {path} has no {VariantPlaceholder}");
        }

        if ((GetRepeated(variants.Select(v => v.Label)) ?? GetRepeated(contexts.Select(c => c.Name))) is { } repeated)
        {
            throw new ProbeException($"{family} in {path} names {repeated} more than once");
        }

        List<(string Name, string[] Values)> filled = contexts.Count == 0 ? [(string.Empty, [])] : contexts;

        return
        [
            .. from context in filled
               from variant in variants
               select new ExpressionProbe(GetName(family, context.Name, variant.Label),
                                          family,
                                          context.Name,
                                          variant.Label,
                                          Fill(path, family, template.Replace(VariantPlaceholder, variant.Text), context.Values))
        ];
    }

    private static string? GetRepeated(IEnumerable<string> names)
        => names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1)?.Key;

    private static string GetName(params string[] parts) => string.Join(NameSeparator, parts.Where(p => p.Length > 0));

    private static string Fill(string path, string family, string sql, string[] values)
        => PlaceholderPattern().Replace(sql,
                                        m => GetValue(path,
                                                      family,
                                                      m.Value,
                                                      values,
                                                      int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)));

    private static string GetValue(string path, string family, string placeholder, string[] values, int number)
        => number >= 1 && number <= values.Length
            ? values[number - 1]
            : throw new ProbeException($"{family} in {path} uses {placeholder}, which its {ValuesKey} lines do not give");

    private static (string Label, string Text) ReadPair(string path, string line, string value)
    {
        var separator = value.IndexOf(NameValueSeparator);

        var name = separator > 0 ? value[..separator].Trim() : string.Empty;

        var text = separator > 0 ? value[(separator + 1)..].Trim() : string.Empty;

        if (name.Length == 0 || text.Length == 0)
        {
            throw new ProbeException($"A directive in {path} is not <Name> = <Text>: {line}");
        }

        return (ReadName(path, line, name), text);
    }

    private static (string Name, string[] Values) ReadValues(string path, string line, string value)
    {
        var (name, text) = ReadPair(path, line, value);

        return (name, [.. text.Split(ValueSeparator).Select(v => v.Trim())]);
    }

    private static string ReadName(string path, string line, string name)
        => name.IndexOfAny(ReservedCharacters) < 0
            ? name
            : throw new ProbeException($"A name in {path} uses one of {string.Join(' ', ReservedCharacters)}: {line}");

    [GeneratedRegex(@"\{(\d+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderPattern();
}
