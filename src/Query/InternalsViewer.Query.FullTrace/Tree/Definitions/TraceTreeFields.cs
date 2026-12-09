namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

public sealed class TraceTreeFields(IReadOnlyDictionary<string, IReadOnlySet<string>> shown,
                                    IReadOnlyDictionary<string, IReadOnlySet<string>> hidden,
                                    IReadOnlyDictionary<string, IReadOnlySet<string>>? objectShown = null,
                                    IReadOnlyDictionary<string, IReadOnlySet<string>>? objectHidden = null)
{
    public const string ValueField = "Value";

    private const string PathSeparator = " > ";

    public static TraceTreeFields Default { get; } = new(new Dictionary<string, IReadOnlySet<string>>(),
                                                         new Dictionary<string, IReadOnlySet<string>>());

    internal string Signature
        => field ??= $"{GetSignature(Shown)}|{GetSignature(Hidden)}|{GetSignature(ObjectShown)}|{GetSignature(ObjectHidden)}";

    private IReadOnlyDictionary<string, IReadOnlySet<string>> Shown { get; } = shown;

    private IReadOnlyDictionary<string, IReadOnlySet<string>> Hidden { get; } = hidden;

    private IReadOnlyDictionary<string, IReadOnlySet<string>> ObjectShown { get; }
        = objectShown ?? new Dictionary<string, IReadOnlySet<string>>();

    private IReadOnlyDictionary<string, IReadOnlySet<string>> ObjectHidden { get; }
        = objectHidden ?? new Dictionary<string, IReadOnlySet<string>>();

    public static string GetObjectPath(string ownerPath, string field) => $"{ownerPath}{PathSeparator}{field}";

    public bool IsShown(string objectPath, string className, string field)
        => Contains(ObjectShown, objectPath, field) || (!Contains(ObjectHidden, objectPath, field) && Contains(Shown, className, field));

    public bool IsHidden(string objectPath, string className, string field)
        => Contains(ObjectHidden, objectPath, field) || (!Contains(ObjectShown, objectPath, field) && Contains(Hidden, className, field));

    public IEnumerable<string> GetShown(string objectPath, string className)
        => GetFields(Shown, className).Concat(GetFields(ObjectShown, objectPath))
                                      .Where(f => !Contains(ObjectHidden, objectPath, f))
                                      .Distinct();

    private static bool Contains(IReadOnlyDictionary<string, IReadOnlySet<string>> choices, string key, string field)
        => choices.TryGetValue(key, out var fields) && fields.Contains(field);

    private static IEnumerable<string> GetFields(IReadOnlyDictionary<string, IReadOnlySet<string>> choices, string key)
        => choices.TryGetValue(key, out var fields) ? fields : [];

    private static string GetSignature(IReadOnlyDictionary<string, IReadOnlySet<string>> fields)
        => string.Join(';', fields.OrderBy(f => f.Key, StringComparer.Ordinal)
                                  .Select(f => $"{f.Key}={string.Join(',', f.Value.Order(StringComparer.Ordinal))}"));
}
