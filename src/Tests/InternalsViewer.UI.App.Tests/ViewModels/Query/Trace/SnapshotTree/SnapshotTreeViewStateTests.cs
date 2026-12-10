using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeViewStateTests
{
    [Fact]
    public void Clearing_The_Toggles_Of_A_Box_Clears_Its_Own_And_Its_Parent_Rows_And_Keeps_Other_Boxes()
    {
        var state = new SnapshotTreeViewState();

        state.CollapsedNodes.UnionWith([1, 2]);

        state.ToggledRows.UnionWith([(1, 0), (3, 0), (2, 1)]);

        state.ToggledLists.UnionWith([(1, "Values"), (3, "Rows"), (4, "Keys")]);

        state.ToggledContainers.UnionWith([1, 2]);

        state.ToggledSummaries.UnionWith([1, 5]);

        state.DraggedWidths[1] = 200;

        state.ClearToggles(1, 3);

        Assert.Equal(("2", "(2, 1)", "(4, Keys)", "2", "5", 1),
                     (string.Join(",", state.CollapsedNodes),
                      string.Join(",", state.ToggledRows),
                      string.Join(",", state.ToggledLists),
                      string.Join(",", state.ToggledContainers),
                      string.Join(",", state.ToggledSummaries),
                      state.DraggedWidths.Count));
    }
}
