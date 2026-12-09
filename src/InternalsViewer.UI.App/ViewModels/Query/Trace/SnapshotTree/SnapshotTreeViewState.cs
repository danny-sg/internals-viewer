using System.Collections.Generic;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal sealed class SnapshotTreeViewState
{
    public HashSet<long> CollapsedNodes { get; private init; } = [];

    public HashSet<(long Node, int Row)> ToggledRows { get; private init; } = [];

    public HashSet<(long Owner, string Field)> ToggledLists { get; private init; } = [];

    public HashSet<long> ToggledContainers { get; private init; } = [];

    public HashSet<long> ToggledSummaries { get; private init; } = [];

    public Dictionary<long, double> DraggedWidths { get; private init; } = [];

    public long? Start { get; set; }

    public SnapshotTreeViewState Copy()
        => new()
        {
            CollapsedNodes = [.. CollapsedNodes],
            ToggledRows = [.. ToggledRows],
            ToggledLists = [.. ToggledLists],
            ToggledContainers = [.. ToggledContainers],
            ToggledSummaries = [.. ToggledSummaries],
            DraggedWidths = new Dictionary<long, double>(DraggedWidths),
            Start = Start
        };

    public void Clear()
    {
        CollapsedNodes.Clear();

        ToggledRows.Clear();

        ToggledLists.Clear();

        ToggledContainers.Clear();

        ToggledSummaries.Clear();

        DraggedWidths.Clear();

        Start = null;
    }
}
