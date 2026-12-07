using System.Collections.Generic;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal sealed class SnapshotTreeViewState
{
    public HashSet<long> CollapsedNodes { get; private init; } = [];

    public HashSet<(long Node, int Row)> ToggledRows { get; private init; } = [];

    public HashSet<(long Owner, string Field)> ToggledLists { get; private init; } = [];

    public HashSet<long> CollapsedContainers { get; private init; } = [];

    public Dictionary<long, double> DraggedWidths { get; private init; } = [];

    public long? Start { get; set; }

    public SnapshotTreeViewState Copy()
        => new()
        {
            CollapsedNodes = [.. CollapsedNodes],
            ToggledRows = [.. ToggledRows],
            ToggledLists = [.. ToggledLists],
            CollapsedContainers = [.. CollapsedContainers],
            DraggedWidths = new Dictionary<long, double>(DraggedWidths),
            Start = Start
        };

    public void Clear()
    {
        CollapsedNodes.Clear();

        ToggledRows.Clear();

        ToggledLists.Clear();

        CollapsedContainers.Clear();

        DraggedWidths.Clear();

        Start = null;
    }
}
