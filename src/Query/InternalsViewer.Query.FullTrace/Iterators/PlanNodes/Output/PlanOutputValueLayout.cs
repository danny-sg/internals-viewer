using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;

public static class PlanOutputValueLayout
{
    public const string CachedSwitchClass = "CValHashCachedSwitch";

    public const string StorageValueClass = "CValSSTable";

    public const string StorageReferenceClass = "CValRefSS";

    public const string CalculatedReferenceClass = "CValRefCalculated";

    public const string ExpressionValueClass = "CValExpr";

    public const string ExecValueClass = "CValExec";

    public const string HeapSessionClass = "HeapDataSetSession";

    public static ulong GetCachedSwitchValue(ITraceMemoryReader memory, ulong value)
        => memory.TryRead(value, memory.Layout.CachedSwitch.ValueField, out ulong inner) ? inner : 0;
}
