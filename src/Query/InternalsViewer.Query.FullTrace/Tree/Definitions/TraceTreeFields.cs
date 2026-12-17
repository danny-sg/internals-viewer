using InternalsViewer.Query.FullTrace.Tree.Templates;

namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

public sealed class TraceTreeFields(IReadOnlyDictionary<string, IReadOnlySet<string>> shown,
                                    IReadOnlyDictionary<string, IReadOnlySet<string>> hidden,
                                    IReadOnlyDictionary<string, IReadOnlySet<string>>? objectShown = null,
                                    IReadOnlyDictionary<string, IReadOnlySet<string>>? objectHidden = null,
                                    TraceTreeTemplateLayer? templates = null)
{
    public const string ValueField = "Value";

    public const string CurrentCallReturnField = "Current Call + Return";

    private const string PathSeparator = " > ";

    public static TraceTreeFields Default { get; } = new(new Dictionary<string, IReadOnlySet<string>>(),
                                                         new Dictionary<string, IReadOnlySet<string>>());

    public TraceTreeTemplateLayer Templates { get; } = templates ?? TraceTreeTemplateLayer.Empty;

    internal string Signature
        => field ??= $"{GetSignature(Shown)}|{GetSignature(Hidden)}|{GetSignature(ObjectShown)}|{GetSignature(ObjectHidden)}"
                     + $"|{Templates.Signature}";

    private IReadOnlyDictionary<string, IReadOnlySet<string>> Shown { get; } = shown;

    private IReadOnlyDictionary<string, IReadOnlySet<string>> Hidden { get; } = hidden;

    private IReadOnlyDictionary<string, IReadOnlySet<string>> ObjectShown { get; }
        = objectShown ?? new Dictionary<string, IReadOnlySet<string>>();

    private IReadOnlyDictionary<string, IReadOnlySet<string>> ObjectHidden { get; }
        = objectHidden ?? new Dictionary<string, IReadOnlySet<string>>();

    private Func<string, TraceTreeTemplateFields>? GetTemplateFields { get; init; }

    public static string GetObjectPath(string ownerPath, string field) => $"{ownerPath}{PathSeparator}{field}";

    internal bool IsShown(string objectPath, string className, string field)
        => Contains(ObjectShown, objectPath, field)
           || (!Contains(ObjectHidden, objectPath, field)
               && (Contains(Shown, className, field) || GetTemplate(className).Shown.Contains(field)));

    internal bool IsHidden(string objectPath, string className, string field)
        => Contains(ObjectHidden, objectPath, field)
           || (!Contains(ObjectShown, objectPath, field)
               && (Contains(Hidden, className, field) || GetTemplate(className).Hidden.Contains(field)));

    internal IEnumerable<string> GetShown(string objectPath, string className)
        => GetFields(Shown, className).Concat(GetTemplate(className).Shown)
                                      .Concat(GetFields(ObjectShown, objectPath))
                                      .Where(f => !Contains(ObjectHidden, objectPath, f))
                                      .Distinct();

    internal TraceTreeFields Bind(TraceTree tree)
        => Templates.IsEmpty
            ? this
            : new TraceTreeFields(Shown, Hidden, ObjectShown, ObjectHidden, Templates)
            {
                GetTemplateFields = c => tree.GetTemplateFields(Templates, c)
            };

    private TraceTreeTemplateFields GetTemplate(string className)
        => GetTemplateFields?.Invoke(className) ?? TraceTreeTemplateFields.Empty;

    private static bool Contains(IReadOnlyDictionary<string, IReadOnlySet<string>> choices, string key, string field)
        => choices.TryGetValue(key, out var fields) && fields.Contains(field);

    private static IEnumerable<string> GetFields(IReadOnlyDictionary<string, IReadOnlySet<string>> choices, string key)
        => choices.TryGetValue(key, out var fields) ? fields : [];

    private static string GetSignature(IReadOnlyDictionary<string, IReadOnlySet<string>> fields)
        => string.Join(';', fields.OrderBy(f => f.Key, StringComparer.Ordinal)
                                  .Select(f => $"{f.Key}={string.Join(',', f.Value.Order(StringComparer.Ordinal))}"));
}
