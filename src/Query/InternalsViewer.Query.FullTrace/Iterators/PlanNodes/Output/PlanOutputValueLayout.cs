using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory;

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
        => memory.TryRead(value + (ulong)memory.Layout.CachedSwitch.ValueField.Offset, out ulong inner) ? inner : 0;
}
