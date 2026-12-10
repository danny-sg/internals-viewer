using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeViewModelTemplateTests
{
    [Fact]
    public void Applying_A_Template_Clears_The_Object_Choices_It_Covers_And_Keeps_The_Rest()
    {
        var applied = Layer("Show|CQScanTopNew|Top Count", "Current Call|CQScan*");

        Dictionary<string, SnapshotTreeFieldSetting> fieldSettings = new()
        {
            ["Top"] = new SnapshotTreeFieldSetting { Hidden = ["Top Count", "Rows"] },
            ["Second Top"] = new SnapshotTreeFieldSetting { Hidden = ["Top Count"] },
            ["Sort"] = new SnapshotTreeFieldSetting { Hidden = ["Top Count"] },
            ["Statement"] = new SnapshotTreeFieldSetting { Shown = ["Output"] }
        };

        Dictionary<string, bool> currentCalls = new() { ["Top"] = false, ["Statement"] = true };

        Dictionary<string, string> classes = new()
        {
            ["Top"] = "CQScanTopNew",
            ["Second Top"] = "CQScanTopNew",
            ["Sort"] = "CQScanSortNew",
            ["Statement"] = "CXStmtQuery"
        };

        SnapshotTreeViewModel.ClearChoices(applied, fieldSettings, currentCalls, classes, c => [c], c => applied.GetFields([c], []));

        Assert.Equal(("Top: Rows, Sort: Top Count, Statement: Output", "Statement"),
                     (string.Join(", ", fieldSettings.Select(s => $"{s.Key}: {string.Join(",", s.Value.Shown.Concat(s.Value.Hidden))}")),
                      string.Join(",", currentCalls.Keys)));
    }

    [Fact]
    public void Saving_A_Template_Writes_Object_Choices_As_Rules_For_Their_Classes_Over_The_Applied_Templates()
    {
        var applied = Layer("Show|CQScanTopNew|Top Count", "Current Call|CQScan*");

        Dictionary<string, SnapshotTreeFieldSetting> fieldSettings = new()
        {
            ["Top"] = new SnapshotTreeFieldSetting { Shown = ["Rows"], Hidden = ["Top Count"] },
            ["Closed"] = new SnapshotTreeFieldSetting { Shown = ["Output"] }
        };

        Dictionary<string, bool> currentCalls = new() { ["Sort"] = false };

        Dictionary<string, string> classes = new() { ["Top"] = "CQScanTopNew", ["Sort"] = "CQScanSortNew" };

        var rules = SnapshotTreeViewModel.GetTemplateRules(applied, fieldSettings, currentCalls, classes);

        Assert.Equal("Current Call|CQScan*, Show|CQScanTopNew|Rows, Hide|CQScanTopNew|Top Count, Hide Current Call|CQScanSortNew",
                     string.Join(", ", rules.Select(r => r.Line)));
    }

    [Fact]
    public void A_Template_Current_Call_Rule_Beats_Calls_And_An_Object_Choice_Beats_The_Template()
    {
        Dictionary<string, bool> settings = new() { ["Top"] = true };

        bool IsVisible(string path, bool isCallsVisible, bool? templateChoice)
            => SnapshotTreeViewModel.IsObjectCurrentCallVisible(settings, path, isCallsVisible, true, templateChoice);

        Assert.Equal((true, false, true, true),
                     (IsVisible("Top", true, false),
                      IsVisible("Sort", true, false),
                      IsVisible("Sort", false, true),
                      IsVisible("Sort", true, null)));
    }

    [Theory]
    [InlineData("Summary|CQScan*", "2")]
    [InlineData("Expand|CQScanTopNew", "2")]
    [InlineData("Show|CQScanTopNew|Top Count", "1,2")]
    public void Applying_A_Template_That_Sets_A_Box_To_Summary_Or_Detail_Clears_The_Toggle_Of_Each_Box_It_Covers(string rule,
                                                                                                                 string expected)
    {
        var state = new SnapshotTreeViewState();

        state.ToggledSummaries.UnionWith([1, 2]);

        List<TraceTreeSnapshotNode> snapshots = [Node(1, "CQScanTopNew"), Node(2, "CXStmtQuery")];

        SnapshotTreeViewModel.ClearToggles(Layer(rule), state, snapshots, c => [c]);

        Assert.Equal(expected, string.Join(",", state.ToggledSummaries.Order()));
    }

    private static TraceTreeSnapshotNode Node(long key, string layoutClass)
        => new(key, TraceTreeSnapshotNode.NoParent, TraceTreeNodeType.LinkedObject, layoutClass, 0, default) { LayoutClass = layoutClass };

    private static TraceTreeTemplateLayer Layer(params string[] lines) => new([.. lines.Select(l => TraceTreeTemplateFile.ReadRule(l)!)]);
}
