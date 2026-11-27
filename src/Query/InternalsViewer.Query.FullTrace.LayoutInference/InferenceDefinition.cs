using System.Text;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Symbols.Categories;

namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal sealed class InferenceDefinition
{
    private const string NameKey = "Name";

    private const string ListKey = "List";

    private const string SkipWriterKey = "Skip Writer";

    private const string ClassPrefixKey = "Class Prefix";

    private const string FunctionPrefixKey = "Function Prefix";

    private const string VerbKey = "Verb";

    private const string NoiseWordKey = "Noise Word";

    private const string AbbreviationKey = "Abbreviation";

    private const string OperatorKey = "Operator";

    private const string BatchKey = "Batch";

    private const char PatternSeparator = ',';

    private const string ScopeSeparator = "::";

    private const char TemplateStart = '<';

    private const char WordSeparator = ' ';

    private const char NameJoiner = '_';

    private const int NameColumnCount = 3;

    private const int SkipWriterColumnCount = 2;

    private const int WordColumnCount = 2;

    private const int AbbreviationColumnCount = 3;

    private InferenceDefinition(List<NameRule> names,
                                List<NameRule> lists,
                                List<GlobPattern> skippedWriters,
                                List<string> classPrefixes,
                                List<string> functionPrefixes,
                                List<string> verbs,
                                HashSet<string> noiseWords,
                                Dictionary<string, string> abbreviations,
                                List<GlobPattern> operators,
                                string batchFunction)
    {
        Names = names;

        Lists = lists;

        SkippedWriters = skippedWriters;

        ClassPrefixes = classPrefixes;

        FunctionPrefixes = functionPrefixes;

        Verbs = [.. verbs.OrderByDescending(v => v.Length)];

        NoiseWords = noiseWords;

        Abbreviations = abbreviations;

        Operators = operators;

        BatchFunction = batchFunction;
    }

    public string OperatorText => string.Join(PatternSeparator, Operators.Select(o => o.Text));

    public string BatchFunction { get; }

    private List<NameRule> Names { get; }

    private List<NameRule> Lists { get; }

    private List<GlobPattern> SkippedWriters { get; }

    private List<string> ClassPrefixes { get; }

    private List<string> FunctionPrefixes { get; }

    private List<string> Verbs { get; }

    private HashSet<string> NoiseWords { get; }

    private Dictionary<string, string> Abbreviations { get; }

    private List<GlobPattern> Operators { get; }

    public static InferenceDefinition Read(string path)
    {
        var names = new List<NameRule>();

        var lists = new List<NameRule>();

        var skippedWriters = new List<GlobPattern>();

        var classPrefixes = new List<string>();

        var functionPrefixes = new List<string>();

        var verbs = new List<string>();

        var noiseWords = new HashSet<string>(StringComparer.Ordinal);

        var abbreviations = new Dictionary<string, string>(StringComparer.Ordinal);

        var operators = new List<GlobPattern>();

        var batchFunction = string.Empty;

        foreach (var line in File.ReadLines(path))
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            switch (columns[0])
            {
                case NameKey when columns.Length == NameColumnCount:
                    names.Add(new NameRule(GlobPattern.Parse(columns[1]), columns[2]));
                    break;

                case ListKey when columns.Length == NameColumnCount:
                    lists.Add(new NameRule(GlobPattern.Parse(columns[1]), columns[2]));
                    break;

                case SkipWriterKey when columns.Length == SkipWriterColumnCount:
                    skippedWriters.Add(GlobPattern.Parse(columns[1]));
                    break;

                case ClassPrefixKey when columns.Length == WordColumnCount:
                    classPrefixes.Add(columns[1]);
                    break;

                case FunctionPrefixKey when columns.Length == WordColumnCount:
                    functionPrefixes.Add(columns[1]);
                    break;

                case VerbKey when columns.Length == WordColumnCount:
                    verbs.Add(columns[1]);
                    break;

                case NoiseWordKey when columns.Length == WordColumnCount:
                    noiseWords.Add(columns[1]);
                    break;

                case AbbreviationKey when columns.Length == AbbreviationColumnCount:
                    abbreviations[columns[1]] = columns[2];
                    break;

                case OperatorKey when columns.Length == WordColumnCount:
                    operators.Add(GlobPattern.Parse(columns[1]));
                    break;

                case BatchKey when columns.Length == WordColumnCount:
                    batchFunction = columns[1];
                    break;

                default:
                    throw new InvalidDataException($"Unknown inference rule: {line}");
            }
        }

        return new InferenceDefinition(names,
                                       lists,
                                       skippedWriters,
                                       classPrefixes,
                                       functionPrefixes,
                                       verbs,
                                       noiseWords,
                                       abbreviations,
                                       operators,
                                       batchFunction);
    }

    public static string GetWords(string text)
    {
        var words = new StringBuilder();

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index] == NameJoiner ? WordSeparator : text[index];

            if (index > 0 && char.IsUpper(character) && words[^1] != WordSeparator && IsWordStart(text, index))
            {
                words.Append(WordSeparator);
            }

            words.Append(character);
        }

        return words.ToString();
    }

    public string GetDisplayName(string className)
    {
        var name = GetLastScope(className);

        var stripped = true;

        while (stripped)
        {
            stripped = false;

            foreach (var prefix in ClassPrefixes.Where(p => HasPrefix(name, p)))
            {
                name = name[prefix.Length..];

                stripped = true;

                break;
            }
        }

        return Expand(GetWords(name));
    }

    public string Expand(string words)
        => string.Join(WordSeparator, words.Split(WordSeparator).Select(w => Abbreviations.GetValueOrDefault(w, w)));

    public string? GetActedType(string function)
    {
        var name = GetLastScope(function);

        if (FunctionPrefixes.Find(p => HasPrefix(name, p)) is { } prefix)
        {
            name = name[prefix.Length..];
        }

        if (Verbs.Find(v => HasPrefix(name, v)) is not { } verb)
        {
            return null;
        }

        var words = GetWords(name[verb.Length..]).Split(WordSeparator).ToList();

        while (words.Count > 0 && NoiseWords.Contains(words[^1]))
        {
            words.RemoveAt(words.Count - 1);
        }

        return words.Count == 0 ? null : Expand(string.Join(WordSeparator, words));
    }

    public string? GetName(IEnumerable<string> classNames) => Find(Names, classNames);

    public string? GetListName(IEnumerable<string> classNames) => Find(Lists, classNames);

    public bool IsSkippedWriter(string symbol) => SkippedWriters.Exists(p => p.Matches(symbol));

    public bool IsOperator(string className) => Operators.Exists(p => p.Matches(className));

    private static bool IsWordStart(string text, int index)
        => char.IsLower(text[index - 1])
           || char.IsDigit(text[index - 1])
           || index + 1 < text.Length && char.IsUpper(text[index - 1]) && char.IsLower(text[index + 1]);

    private static bool HasPrefix(string name, string prefix)
        => name.Length > prefix.Length && name.StartsWith(prefix, StringComparison.Ordinal) && char.IsUpper(name[prefix.Length]);

    private static string GetLastScope(string name)
    {
        var plain = name.IndexOf(TemplateStart) is > 0 and var start ? name[..start] : name;

        return plain.LastIndexOf(ScopeSeparator, StringComparison.Ordinal) is >= 0 and var scope
            ? plain[(scope + ScopeSeparator.Length)..]
            : plain;
    }

    private static string? Find(List<NameRule> rules, IEnumerable<string> classNames)
        => classNames.Select(c => rules.Find(r => r.Class.Matches(c))?.Name).FirstOrDefault(n => n is not null);

    private sealed record NameRule(GlobPattern Class, string Name);
}
