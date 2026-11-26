using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.Compilation;

public class CompilationTreeRowLabelTests
{
    [Fact]
    public void A_Label_Wraps_Over_The_Rows_Of_Its_List_On_Its_Narrowest_Split()
        => Assert.Equal(["Build Input", "Values"], CompilationTreeRowLabel.Wrap("Build Input Values", 2, l => l.Length));

    [Fact]
    public void A_Label_On_One_Row_Or_A_Single_Word_Does_Not_Wrap()
        => Assert.Equal(("Build Input Values", "Inputs"),
                        (string.Join("|", CompilationTreeRowLabel.Wrap("Build Input Values", 1, l => l.Length)),
                         string.Join("|", CompilationTreeRowLabel.Wrap("Inputs", 2, l => l.Length))));

    [Fact]
    public void A_Label_Spans_Its_List_And_The_Rows_Nested_In_It()
    {
        CompilationTreeRow[] rows =
        [
            new() { Name = "A", Label = "Build Input Values", Depth = 1 },
            new() { Name = "B", Depth = 1 },
            new() { Name = "C", Depth = 2 },
            new() { Name = "D", Label = "Probe Input Values", Depth = 1 },
            new() { Name = "E", Depth = 0 }
        ];

        Assert.Equal((3, 1), (CompilationTreeRowLabel.GetSpan(rows, 0), CompilationTreeRowLabel.GetSpan(rows, 3)));
    }
}
