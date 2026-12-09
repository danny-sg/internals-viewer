using System.Collections.Generic;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeWatch(bool IsBreakpoint, bool IsChanged, Action ToggleBreakpoint)
{
    public List<TraceCompileWatch> Watches { get; init; } = [];
}
