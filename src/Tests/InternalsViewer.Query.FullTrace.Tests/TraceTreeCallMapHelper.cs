using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tests;

internal static class TraceTreeCallMapHelper
{
    public static TraceTreeCallMap Empty { get; } = new(_ => [], _ => [], _ => [], _ => [], (_, _, _) => [], _ => []);
}
