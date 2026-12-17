using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeRowLabelTests
{
    [Fact]
    public void A_Label_Wraps_Over_The_Rows_Of_Its_List_On_Its_Narrowest_Split()
        => Assert.Equal(["Build Input", "Values"], QueryTreeRowLabel.Wrap("Build Input Values", 2, l => l.Length));

    [Fact]
    public void A_Label_On_One_Row_Or_A_Single_Word_Does_Not_Wrap()
        => Assert.Equal(("Build Input Values", "Inputs"),
                        (string.Join("|", QueryTreeRowLabel.Wrap("Build Input Values", 1, l => l.Length)),
                         string.Join("|", QueryTreeRowLabel.Wrap("Inputs", 2, l => l.Length))));

    [Fact]
    public void A_Label_Spans_Its_List_And_The_Rows_Nested_In_It()
    {
        QueryTreeRow[] rows =
        [
        new() { Name = "A", Label = "Build Input Values", Depth = 1 },
        new() { Name = "B", Depth = 1 },
        new() { Name = "C", Depth = 2 },
        new() { Name = "D", Label = "Probe Input Values", Depth = 1 },
        new() { Name = "E", Depth = 0 }
        ];

        Assert.Equal((3, 1), (QueryTreeRowLabel.GetSpan(rows, 0, 0), QueryTreeRowLabel.GetSpan(rows, 3, 0)));
    }

    [Fact]
    public void A_Row_Line_Starts_At_Its_Own_Label_And_Leaves_The_Labels_Around_It_As_One_Cell()
    {
        QueryTreeRow[] rows =
        [
        new() { Name = "HeapDataSetSession", Depth = 0 },
        new() { Name = "HeapRowScanner", Label = "Row Scanner", Depth = 1 },
        new() { Name = "AllocationOrderPageScanner", Label = "Page Scanner", Depth = 2 },
        new() { Name = "BUF", Label = "IAM Page", Depth = 3 },
        new() { Name = "Latch State", Depth = 3 }
        ];

        Assert.Equal([0, 0, 1, 2, 3], rows.Select(QueryTreeRowLabel.GetLineDepth));
    }

    [Fact]
    public void Each_Label_Column_Of_A_Row_Belongs_To_The_Label_Above_It_At_That_Depth()
    {
        QueryTreeRow[] rows =
        [
        new() { Name = "HeapRowObject", Label = "Heap Row", Depth = 1 },
        new() { Name = "Record", Label = "Primary", Depth = 2 },
        new() { Name = "Slot", Depth = 2 },
        new() { Name = "Page", Label = "Page Handle", Depth = 3 },
        new() { Name = "Page", Label = "Buffer", Depth = 4 },
        new() { Name = "Page Lock Owner", Depth = 2 }
        ];

        Assert.Equal(("0,1,3,4", "0,1,-1"),
                     (string.Join(",", Enumerable.Range(0, 4).Select(c => QueryTreeRowLabel.GetLabelIndex(rows, 4, c))),
                      string.Join(",", Enumerable.Range(0, 3).Select(c => QueryTreeRowLabel.GetLabelIndex(rows, 5, c)))));
    }

    [Fact]
    public void Only_The_Rows_Of_A_List_Element_Are_In_The_Index_Column_Of_Their_Depth()
    {
        QueryTreeRow[] rows =
        [
        new() { Name = "Page Scanner", Depth = 1 },
        new() { Name = "PageHandle", Index = "0", Depth = 1 },
        new() { Name = "Page Reference", Depth = 2 },
        new() { Name = "Buffer Descriptor", Depth = 1 }
        ];

        Assert.Equal("False,True,True,False", string.Join(",", Enumerable.Range(0, 4).Select(i => QueryTreeRowLabel.IsInElement(rows, i, 1))));
    }

    [Fact]
    public void A_List_Label_Pushed_Out_By_An_Element_Label_Keeps_Its_Toggle()
    {
        var isToggled = false;

        var row = new QueryTreeRow
        {
            Name = "Page Reference",
            Label = "0",
            Depth = 2,
            OuterLabels = [new("Page Handles") { ToggleList = () => isToggled = true, IsListCollapsed = true }]
        };

        QueryTreeRowLabel.GetToggleList(row, QueryTreeRowLabel.GetListColumn(row))?.Invoke();

        Assert.Equal((0, true, true, false), (QueryTreeRowLabel.GetListColumn(row),
                                              isToggled,
                                              QueryTreeRowLabel.IsListCollapsed(row, 0),
                                              QueryTreeRowLabel.IsListCollapsed(row, 1)));
    }

    [Fact]
    public void A_Row_Carries_The_Labels_Of_The_Objects_That_Start_On_It_Each_In_Its_Own_Column()
    {
        QueryTreeRow[] rows =
        [
        new() { Name = "AllocationOrderPageScanner", Label = "Page Scanner", Depth = 2, OuterLabels = [new("Row Scanner")] },
        new() { Name = "Page", Label = "Buffer", Depth = 4, OuterLabels = [new("Page Handle")] },
        new() { Name = "Latch State", Depth = 4 },
        new() { Name = "Page", Label = "Buffer", Depth = 4, OuterLabels = [new("Next Page Handle")] },
        new() { Name = "Count", Depth = 0 }
        ];

        Assert.Equal((4, 4, 2, 2, "1,0", "Next Page Handle", "0,2,4"),
                     (QueryTreeRowLabel.GetSpan(rows, 0, 0),
                      QueryTreeRowLabel.GetSpan(rows, 0, rows[0].Depth - 1),
                      QueryTreeRowLabel.GetSpan(rows, 1, 2),
                      QueryTreeRowLabel.GetSpan(rows, 1, rows[1].Depth - 1),
                      $"{QueryTreeRowLabel.GetLabelIndex(rows, 2, 2)},{QueryTreeRowLabel.GetLabelIndex(rows, 2, 0)}",
                      QueryTreeRowLabel.GetText(rows[3], 2),
                      string.Join(",", rows.Take(3).Select(QueryTreeRowLabel.GetLineDepth))));
    }

    [Fact]
    public void A_Label_Does_Not_Reach_Past_A_Row_Outside_It()
    {
        QueryTreeRow[] rows =
        [
        new() { Name = "Column 1", Label = "Slots", Index = "0", Depth = 1 },
        new() { Name = "Count", Depth = 0 },
        new() { Name = "Column 2", Depth = 1 }
        ];

        Assert.Equal(-1, QueryTreeRowLabel.GetLabelIndex(rows, 2, 0));
    }
}
