using InternalsViewer.Query.Results;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Timeline.Memory;

[Trait("Category", "Unit")]
public class MemoryFieldTableBuilderTests
{
    [Fact]
    public void An_Inserted_Column_Shifts_The_Columns_And_Cells_After_It()
    {
        var table = new QueryResultSet
        {
            Columns = [new ResultColumn(0, "Index", typeof(string), false), new ResultColumn(1, "Count", typeof(string), true)],
            Rows = [new ResultRow<long>(["0", "-1"]) { Id = 0 }, new ResultRow<long>(["1", "4"]) { Id = 1 }]
        };

        var inserted = MemoryFieldTableBuilder.InsertColumn(table, 1, "Depth", ["1", "0"]);

        Assert.Equal(["Index:0", "Depth:1", "Count:2"], inserted.Columns.Select(c => $"{c.Name}:{c.Ordinal}"));

        Assert.Equal(["0,1,-1", "1,0,4"], inserted.Rows.Select(r => $"{r[0]},{r[1]},{r[2]}"));

        Assert.Equal([0L, 1L], inserted.Rows.Select(r => r.Id));
    }
}
