using InternalsViewer.Query.FullTrace.Tree.Templates;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Templates;

[Trait("Category", "Unit")]
public class TraceTreeTemplateLayerTests
{
    [Fact]
    public void A_Later_Rule_For_The_Same_Class_And_Field_Replaces_The_Earlier_One()
    {
        var layer = Layer("Show|CQScanTopNew|Top Count", "Show|CQScanTopNew|Rows", "Current Call|CQScan*")
            .Add([Rule("Hide|cqscantopnew|Top Count"), Rule("Hide Current Call|CQScan*")]);

        var fields = layer.GetFields(["CQScanTopNew"], []);

        Assert.Equal(("Show|CQScanTopNew|Rows, Hide|cqscantopnew|Top Count, Hide Current Call|CQScan*", "Rows", "Top Count"),
                     (string.Join(", ", layer.Rules.Select(r => r.Line)), string.Join(",", fields.Shown), string.Join(",", fields.Hidden)));
    }

    [Fact]
    public void The_Last_Current_Call_Rule_That_Matches_A_Class_Or_Its_Bases_Decides_Its_Bar()
    {
        var layer = Layer("Current Call|CQScan*", "Hide Current Call|CQScanTopNew");

        Assert.Equal((false, true, false, (bool?)null),
                     (layer.GetCurrentCall(["CQScanTopNew"]),
                      layer.GetCurrentCall(["CQScanSortNew"]),
                      layer.GetCurrentCall(["CQScanProfileNew", "CQScanTopNew"]),
                      layer.GetCurrentCall(["CXStmtQuery"])));
    }

    [Fact]
    public void Show_Class_Turns_On_The_Fields_That_Lead_To_The_Class_Or_One_Derived_From_It()
    {
        List<(string Name, IReadOnlyList<string> Targets)> targets =
        [
            ("Predicate", ["CEsExec"]),
            ("Rowset", ["RowsetNewSS", "Rowset"]),
            ("Lock Owner", ["LockOwner"])
        ];

        var fields = Layer("Show Class|CEsExec", "Show Class|Rowset", "Hide|RowsetNewSS|Rowset").GetFields(["RowsetNewSS"], targets);

        var other = Layer("Show Class|CEsExec", "Show Class|Rowset", "Hide|RowsetNewSS|Rowset").GetFields(["CQScanRowsetNew"], targets);

        Assert.Equal(("Predicate", "Rowset", "Predicate,Rowset"),
                     (string.Join(",", fields.Shown), string.Join(",", fields.Hidden), string.Join(",", other.Shown)));
    }

    [Fact]
    public void Expand_Matches_A_Class_Or_Its_Bases()
    {
        var layer = Layer("Expand|CQScanNew");

        Assert.Equal((true, false), (layer.IsExpanded(["CQScanTopNew", "CQScanNew"]), layer.IsExpanded(["CXStmtQuery"])));
    }

    [Fact]
    public void Summary_And_Expand_Are_One_Choice_So_A_Later_Rule_For_The_Same_Class_Replaces_The_Earlier_One()
    {
        var layer = Layer("Expand|CQScanTopNew", "Expand|CQScanNew").Add([Rule("Summary|CQScanTopNew")]);

        Assert.Equal(("Expand|CQScanNew, Summary|CQScanTopNew", true, false),
                     (string.Join(", ", layer.Rules.Select(r => r.Line)),
                      layer.IsSummary(["CQScanTopNew"]),
                      layer.IsExpanded(["CQScanTopNew"])));
    }

    private static TraceTreeTemplateLayer Layer(params string[] lines) => new([.. lines.Select(Rule)]);

    private static TraceTreeTemplateRule Rule(string line) => TraceTreeTemplateFile.ReadRule(line)!;
}
