using System.Globalization;
using System.Text;
using InternalsViewer.Query.FullTrace.Definitions;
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

    private const string ReadVerbKey = "Read Verb";

    private const string NoiseWordKey = "Noise Word";

    private const string StopWordKey = "Stop Word";

    private const string AllowedPhraseKey = "Allowed Phrase";

    private const string AbbreviationKey = "Abbreviation";

    private const string OperatorKey = "Operator";

    private const string BatchKey = "Batch";

    private const string PlanDoubleKey = "Plan Double";

    private const string PlanMinimumNumberKey = "Plan Minimum Number";

    private const string PlanMinimumDoubleKey = "Plan Minimum Double";

    private const string PlanMinimumDigitsKey = "Plan Minimum Digits";

    private const string PlanNodeKey = "Plan Node";

    private const string PlanNodeLinkKey = "Plan Node Link";

    private const string PlanFlagKey = "Plan Flag";

    private const string PlanMinimumTracesKey = "Plan Minimum Traces";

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
                                List<string> readVerbs,
                                HashSet<string> noiseWords,
                                HashSet<string> stopWords,
                                List<string> allowedPhrases,
                                Dictionary<string, string> abbreviations,
                                List<GlobPattern> operators,
                                string batchFunction,
                                List<GlobPattern> planDoubles,
                                ulong planMinimumNumber,
                                double planMinimumDouble,
                                int planMinimumDigits,
                                List<PlanNodeRule> planNodes,
                                List<PlanNodeRule> planNodeLinks,
                                List<GlobPattern> planFlags,
                                int planMinimumTraces)
    {
        Names = names;

        Lists = lists;

        SkippedWriters = skippedWriters;

        ClassPrefixes = classPrefixes;

        FunctionPrefixes = functionPrefixes;

        Verbs = [.. verbs.OrderByDescending(v => v.Length)];

        ReadVerbs = [.. readVerbs.OrderByDescending(v => v.Length)];

        NoiseWords = noiseWords;

        StopWords = stopWords;

        AllowedPhrases = [.. allowedPhrases.Select(p => GetWords(p).Split(WordSeparator)).OrderByDescending(p => p.Length)];

        Abbreviations = abbreviations;

        Operators = operators;

        BatchFunction = batchFunction;

        PlanDoubles = planDoubles;

        PlanMinimumNumber = planMinimumNumber;

        PlanMinimumDouble = planMinimumDouble;

        PlanMinimumDigits = planMinimumDigits;

        PlanNodes = planNodes;

        PlanNodeLinks = planNodeLinks;

        PlanFlags = planFlags;

        PlanMinimumTraces = planMinimumTraces;
    }

    public string OperatorText => string.Join(PatternSeparator, Operators.Select(o => o.Text));

    public string BatchFunction { get; }

    public ulong PlanMinimumNumber { get; }

    public double PlanMinimumDouble { get; }

    public int PlanMinimumDigits { get; }

    public int PlanMinimumTraces { get; }

    private List<NameRule> Names { get; }

    private List<NameRule> Lists { get; }

    private List<GlobPattern> SkippedWriters { get; }

    private List<string> ClassPrefixes { get; }

    private List<string> FunctionPrefixes { get; }

    private List<string> Verbs { get; }

    private List<string> ReadVerbs { get; }

    private HashSet<string> NoiseWords { get; }

    private HashSet<string> StopWords { get; }

    private List<string[]> AllowedPhrases { get; }

    private Dictionary<string, string> Abbreviations { get; }

    private List<GlobPattern> Operators { get; }

    private List<GlobPattern> PlanDoubles { get; }

    private List<PlanNodeRule> PlanNodes { get; }

    private List<PlanNodeRule> PlanNodeLinks { get; }

    private List<GlobPattern> PlanFlags { get; }

    public static InferenceDefinition Read(string path)
    {
        var names = new List<NameRule>();

        var lists = new List<NameRule>();

        var skippedWriters = new List<GlobPattern>();

        var classPrefixes = new List<string>();

        var functionPrefixes = new List<string>();

        var verbs = new List<string>();

        var readVerbs = new List<string>();

        var noiseWords = new HashSet<string>(StringComparer.Ordinal);

        var stopWords = new HashSet<string>(StringComparer.Ordinal);

        var allowedPhrases = new List<string>();

        var abbreviations = new Dictionary<string, string>(StringComparer.Ordinal);

        var operators = new List<GlobPattern>();

        var batchFunction = string.Empty;

        var planDoubles = new List<GlobPattern>();

        ulong? planMinimumNumber = null;

        double? planMinimumDouble = null;

        int? planMinimumDigits = null;

        var planNodes = new List<PlanNodeRule>();

        var planNodeLinks = new List<PlanNodeRule>();

        var planFlags = new List<GlobPattern>();

        int? planMinimumTraces = null;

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

                case ReadVerbKey when columns.Length == WordColumnCount:
                    readVerbs.Add(columns[1]);
                    break;

                case NoiseWordKey when columns.Length == WordColumnCount:
                    noiseWords.Add(columns[1]);
                    break;

                case StopWordKey when columns.Length == WordColumnCount:
                    stopWords.Add(columns[1]);
                    break;

                case AllowedPhraseKey when columns.Length == WordColumnCount:
                    allowedPhrases.Add(columns[1]);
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

                case PlanDoubleKey when columns.Length == WordColumnCount:
                    planDoubles.Add(GlobPattern.Parse(columns[1]));
                    break;

                case PlanMinimumNumberKey when columns.Length == WordColumnCount:
                    planMinimumNumber = ulong.Parse(columns[1], NumberStyles.None, CultureInfo.InvariantCulture);
                    break;

                case PlanMinimumDoubleKey when columns.Length == WordColumnCount:
                    planMinimumDouble = double.Parse(columns[1], NumberStyles.Float, CultureInfo.InvariantCulture);
                    break;

                case PlanMinimumDigitsKey when columns.Length == WordColumnCount:
                    planMinimumDigits = int.Parse(columns[1], NumberStyles.None, CultureInfo.InvariantCulture);
                    break;

                case PlanNodeKey when columns.Length == NameColumnCount:
                    planNodes.Add(new PlanNodeRule(GlobPattern.Parse(columns[1]), columns[2]));
                    break;

                case PlanNodeLinkKey when columns.Length == NameColumnCount:
                    planNodeLinks.Add(new PlanNodeRule(GlobPattern.Parse(columns[1]), columns[2]));
                    break;

                case PlanFlagKey when columns.Length == WordColumnCount:
                    planFlags.Add(GlobPattern.Parse(columns[1]));
                    break;

                case PlanMinimumTracesKey when columns.Length == WordColumnCount:
                    planMinimumTraces = int.Parse(columns[1], NumberStyles.None, CultureInfo.InvariantCulture);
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
                                       readVerbs,
                                       noiseWords,
                                       stopWords,
                                       allowedPhrases,
                                       abbreviations,
                                       operators,
                                       batchFunction,
                                       planDoubles,
                                       planMinimumNumber ?? throw GetMissingRule(path, PlanMinimumNumberKey),
                                       planMinimumDouble ?? throw GetMissingRule(path, PlanMinimumDoubleKey),
                                       planMinimumDigits ?? throw GetMissingRule(path, PlanMinimumDigitsKey),
                                       planNodes,
                                       planNodeLinks,
                                       planFlags,
                                       planMinimumTraces ?? throw GetMissingRule(path, PlanMinimumTracesKey));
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

    public string? GetActedType(string function) => GetActedType(function, Verbs);

    public string? GetReadType(string function) => GetActedType(function, ReadVerbs);

    public string? GetName(IEnumerable<string> classNames) => Find(Names, classNames);

    public string? GetListName(IEnumerable<string> classNames) => Find(Lists, classNames);

    public bool IsSkippedWriter(string symbol) => SkippedWriters.Exists(p => p.Matches(symbol));

    public bool IsOperator(string className) => Operators.Exists(p => p.Matches(className));

    public bool IsPlanDouble(string attribute) => PlanDoubles.Exists(p => p.Matches(attribute));

    public string? GetPlanNodeField(string className) => PlanNodes.Find(r => r.Class.Matches(className))?.Field;

    public string? GetPlanNodeLinkField(string className) => PlanNodeLinks.Find(r => r.Class.Matches(className))?.Field;

    public bool IsPlanFlag(string attribute) => PlanFlags.Exists(p => p.Matches(attribute));

    private string? GetActedType(string function, List<string> verbs)
    {
        var name = GetLastScope(function);

        if (FunctionPrefixes.Find(p => HasPrefix(name, p)) is { } prefix)
        {
            name = name[prefix.Length..];
        }

        if (verbs.Find(v => HasPrefix(name, v)) is not { } verb)
        {
            return null;
        }

        var words = GetWords(name[verb.Length..]).Split(WordSeparator).ToList();

        var end = GetTypeEnd(words);

        words.RemoveRange(end, words.Count - end);

        while (words.Count > 0 && NoiseWords.Contains(words[^1]))
        {
            words.RemoveAt(words.Count - 1);
        }

        return words.Count == 0 ? null : Expand(string.Join(WordSeparator, words));
    }

    private int GetTypeEnd(List<string> words)
    {
        for (var index = 0; index < words.Count; index++)
        {
            if (!StopWords.Contains(words[index]))
            {
                continue;
            }

            if (GetAllowedEnd(words, index) is not { } end)
            {
                return index;
            }

            index = end - 1;
        }

        return words.Count;
    }

    private int? GetAllowedEnd(List<string> words, int index)
    {
        foreach (var phrase in AllowedPhrases)
        {
            for (var position = 0; position < phrase.Length; position++)
            {
                var start = index - position;

                if (start >= 0 && IsPhraseAt(words, start, phrase))
                {
                    return start + phrase.Length;
                }
            }
        }

        return null;
    }

    private static bool IsPhraseAt(List<string> words, int index, string[] phrase)
        => index + phrase.Length <= words.Count && words.GetRange(index, phrase.Length).SequenceEqual(phrase, StringComparer.Ordinal);

    private static InvalidDataException GetMissingRule(string path, string key) => new($"{path} has no {key} rule");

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

    private sealed record PlanNodeRule(GlobPattern Class, string Field);
}
