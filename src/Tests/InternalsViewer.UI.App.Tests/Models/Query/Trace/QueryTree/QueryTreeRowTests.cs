using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeRowTests
{
    [Fact]
    public void An_Empty_Table_Row_Keeps_Its_Columns()
        => Assert.False(new QueryTreeRow { Index = "0", Name = string.Empty, Cells = [new QueryTreeCell(string.Empty)] }.IsNameOnly);
}
