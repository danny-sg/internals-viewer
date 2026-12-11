using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Snapshots;

[Trait("Category", "Unit")]
public class TraceTreeRunMapTests
{
    [Fact]
    public void A_Cell_Missing_At_A_Position_Is_Kept_Empty_With_The_Longest_Value_The_Run_Gave_It()
    {
        var map = new TraceTreeRunMap();

        map.Add([Node(1) with { Cells = [new TraceTreeProperty("Status", "Value"), new TraceTreeProperty("Type", "int NOT NULL")] }]);

        map.Add([Node(1) with { Cells = [new TraceTreeProperty("Type", "varchar(100) NOT NULL")] }]);

        var cells = map.GetCells(1, []);

        Assert.Equal([("Status", string.Empty, 5), ("Type", string.Empty, 21)], cells.Select(c => (c.Name, c.Value, c.MaximumLength)));
    }

    [Fact]
    public void A_Cell_Of_A_Node_The_Run_Never_Surveyed_Has_No_Longest_Value()
    {
        var cells = new TraceTreeRunMap().GetCells(1, [new TraceTreeProperty("Type", "int NOT NULL")]);

        Assert.Equal(0, cells.Single().MaximumLength);
    }

    [Fact]
    public void Without_A_Run_The_Longest_Value_Is_The_Current_One()
    {
        var map = TraceTreeRunMap.Empty;

        var property = new TraceTreeProperty("Value", "%Blah%");

        Assert.Equal((4, 6, 6, 12),
                     (map.GetTitleLength(1, "Scan"),
                      map.GetDetailLength(1, "%Blah%", null),
                      map.GetProperties(1, [property], []).Single().MaximumLength,
                      map.GetCells(1, [new TraceTreeProperty("Type", "int NOT NULL")]).Single().MaximumLength));
    }

    [Fact]
    public void Trailing_Spaces_Do_Not_Count_Towards_The_Longest_Value()
    {
        var map = new TraceTreeRunMap();

        var cell = new TraceTreeProperty("Type", "int   ");

        map.Add([Node(1) with { Title = "Scan  ", Detail = "Table   ", Cells = [cell] }]);

        Assert.Equal((4, 5, 3),
                     (map.GetTitleLength(1, "Scan  "),
                      map.GetDetailLength(1, "Table   ", null),
                      map.GetCells(1, [cell]).Single().MaximumLength));
    }

    [Fact]
    public void A_Node_Whose_Detail_Only_Ever_Names_Its_Field_Has_No_Detail()
    {
        var map = new TraceTreeRunMap();

        map.Add([Node(1) with { Field = "Range Enumerator", Detail = "Range Enumerator" }]);

        map.Add([Node(2) with { Field = "Column", Detail = "Column" }]);

        map.Add([Node(2) with { Field = "Column", Detail = "42" }]);

        Assert.Equal((string.Empty, 0, "Column", "Rowset"),
                     (map.GetDetail(1, "Range Enumerator", "Range Enumerator"),
                      map.GetDetailLength(1, string.Empty, "Range Enumerator"),
                      map.GetDetail(2, "Column", "Column"),
                      map.GetDetail(3, "Rowset", "Rowset")));
    }

    [Fact]
    public void A_Detail_That_Names_Its_Field_Until_A_Value_Is_Written_Has_The_Length_Of_The_Values()
    {
        var map = new TraceTreeRunMap();

        map.Add([Node(1) with { Field = "Variable", Detail = "Variable" }]);

        map.Add([Node(1) with { Field = "Variable", Detail = "80" }]);

        Assert.Equal((2, 0),
                     (map.GetDetailLength(1, "Variable", "Variable"), TraceTreeRunMap.Empty.GetDetailLength(2, "Variable", "Variable")));
    }

    private static TraceTreeSnapshotNode Node(long key)
        => new(key, -1, TraceTreeNodeType.EmbeddedObject, $"Node {key}", 0, default);
}
