using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeViewModelConfigurationTests
{
    private static List<TraceTreeSnapshotNode> Snapshots { get; } =
    [
        Node(1, TraceTreeSnapshotNode.NoParent, TraceTreeNodeType.Stage, "Stage", string.Empty),
        Node(2, 1, TraceTreeNodeType.LinkedObject, "Range", "CXteRange") with { Field = "m_root" },
        Node(3, 2, TraceTreeNodeType.LinkedObject, "Column", "CXteColumn") with
        {
            Field = "m_pColumn",
            NodePosition = TraceTreeNodePosition.Left,
            IsOwned = true
        },
        Node(4, 2, TraceTreeNodeType.EmbeddedObject, "Value", "CValRef") with { Field = "m_value" }
    ];

    [Fact]
    public void A_Node_Takes_Its_Field_From_The_Parent_Class()
    {
        var target = GetTarget(new QueryTreeSelection(3, null, false));

        Assert.NotNull(target);
        Assert.Equal(("Column", "m_pColumn"), (target.Title, target.Field));
        Assert.Equal(["CXteRange", "XteRange Base"], target.FieldClasses);
        Assert.Equal(["CXteColumn", "XteColumn Base"], target.NodeClasses);
    }

    [Fact]
    public void A_Node_Under_A_Stage_Has_No_Field()
    {
        var target = GetTarget(new QueryTreeSelection(2, null, false));

        Assert.NotNull(target);
        Assert.Null(target.Field);
        Assert.Empty(target.FieldClasses);
    }

    [Fact]
    public void The_Placement_Lists_The_Position_And_What_Is_Set()
        => Assert.Equal(["Position: Left", "Owned"], GetTarget(new QueryTreeSelection(3, null, false))?.Placement);

    [Fact]
    public void A_Value_Row_Has_The_Field_Of_Its_Owner_And_No_Class_Rules()
    {
        var target = GetTarget(new QueryTreeSelection(2, new QueryTreeRowField(2, "m_count"), false));

        Assert.NotNull(target);
        Assert.Equal(("m_count", "m_count"), (target.Title, target.Field));
        Assert.Equal(["CXteRange", "XteRange Base"], target.FieldClasses);
        Assert.Empty(target.NodeClasses);
    }

    [Fact]
    public void An_Object_Row_Has_The_Class_Rules_Of_The_Object()
    {
        var target = GetTarget(new QueryTreeSelection(4, new QueryTreeRowField(2, "m_value"), false));

        Assert.NotNull(target);
        Assert.Equal(("Value", "m_value"), (target.Title, target.Field));
        Assert.Equal(["CValRef", "ValRef Base"], target.NodeClasses);
    }

    [Fact]
    public void A_Target_Names_How_Its_Field_Is_Drawn()
        => Assert.Equal((TraceTreeFieldDisplayType.Reference, TraceTreeFieldDisplayType.Table, TraceTreeFieldDisplayType.Value),
                        (GetTarget(new QueryTreeSelection(3, null, false))?.DisplayType,
                         GetTarget(new QueryTreeSelection(4, new QueryTreeRowField(2, "m_value"), false))?.DisplayType,
                         GetTarget(new QueryTreeSelection(2, new QueryTreeRowField(2, "m_count"), false))?.DisplayType));

    [Fact]
    public void A_Stage_Is_Not_A_Target()
        => Assert.Null(GetTarget(new QueryTreeSelection(1, null, false)));

    private static SnapshotTreeConfigurationTarget? GetTarget(QueryTreeSelection selection)
        => SnapshotTreeViewModel.GetConfigurationTarget(GetRuleClasses, Snapshots, selection);

    private static IReadOnlyList<string> GetRuleClasses(string className)
        => className.Length == 0 ? [string.Empty] : [className, $"{className[1..]} Base"];

    private static TraceTreeSnapshotNode Node(long key, long parent, TraceTreeNodeType type, string title, string layoutClass)
        => new(key, parent, type, layoutClass, 0, default) { Title = title, LayoutClass = layoutClass };
}
