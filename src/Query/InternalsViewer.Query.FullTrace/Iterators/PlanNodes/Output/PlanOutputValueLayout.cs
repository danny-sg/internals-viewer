using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;

public static class PlanOutputValueLayout
{
    internal const string CachedSwitchClass = "CValHashCachedSwitch";

    internal const string StorageValueClass = "CValSSTable";

    internal const string StorageReferenceClass = "CValRefSS";

    internal const string CalculatedReferenceClass = "CValRefCalculated";

    internal const string ExpressionValueClass = "CValExpr";

    internal const string ExecValueClass = "CValExec";

    internal const string HeapSessionClass = "HeapDataSetSession";

    public static ulong GetCachedSwitchValue(ITraceMemoryReader memory, ulong value)
        => memory.TryRead(value, memory.Layout.CachedSwitch.ValueField, out ulong inner) ? inner : 0;
}
