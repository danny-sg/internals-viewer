namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

public sealed class TraceCompileFields(IReadOnlyDictionary<string, IReadOnlySet<string>> shown,
                                       IReadOnlyDictionary<string, IReadOnlySet<string>> hidden)
{
    public const string ValueField = "Value";

    public static TraceCompileFields Default { get; } = new(new Dictionary<string, IReadOnlySet<string>>(),
                                                            new Dictionary<string, IReadOnlySet<string>>());

    private IReadOnlyDictionary<string, IReadOnlySet<string>> Shown { get; } = shown;

    private IReadOnlyDictionary<string, IReadOnlySet<string>> Hidden { get; } = hidden;

    public bool IsShown(string className, string field) => Shown.TryGetValue(className, out var fields) && fields.Contains(field);

    public bool IsHidden(string className, string field) => Hidden.TryGetValue(className, out var fields) && fields.Contains(field);

    public IEnumerable<string> GetShown(string className) => Shown.TryGetValue(className, out var fields) ? fields : [];
}
