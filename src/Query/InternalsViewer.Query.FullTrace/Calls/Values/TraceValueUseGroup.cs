using InternalsViewer.Query.FullTrace.Calls.Values.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Calls.Values;

public sealed record TraceValueUseGroup(TraceValueRole Role, List<TraceValueUse> Uses)
{
    internal int CallCount => Uses.Sum(u => u.CallCount);

    public static List<TraceValueUseGroup> Build(IEnumerable<TraceValueUse> uses, Func<TraceValueUse, FunctionType?> getFunctionType)
        => [.. uses.GroupBy(u => u.GetRole(getFunctionType(u)))
                   .OrderBy(g => g.Key)
                   .Select(g => new TraceValueUseGroup(g.Key, [.. g]))];
}
