using InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using SkiaSharp;

namespace InternalsViewer.UI.App.Tests.Scratch;

public class ScratchVariableRowWidthTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void Dump(bool isData, bool hasToggle, bool hasOffset)
    {
        QueryTreeRow Row(string index, string detail, int maximum, bool isFirst) => new()
        {
            Index = index,
            Name = "CXVariant",
            Detail = detail,
            MaximumNameLength = 9,
            MaximumDetailLength = maximum,
            Depth = 1,
            IsData = isData,
            Label = isFirst ? "Variable" : string.Empty,
            ToggleList = isFirst && hasToggle ? () => { } : null,
            Offset = hasOffset ? (isFirst ? 0 : 0x20) : null
        };

        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "VariableRow",
            Detail = string.Empty,
            Rows = [Row("0", "80", 8, true), Row("1", "Row Id: 80", 11, false)]
        };

        QueryTreeLayout.Build([new QueryTreeLayoutItem(node, -1)]);

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(0, 0, (float)node.Width, 0), 1);

        measurer.DetailFont.Size = 12;

        var text = $"width {node.Width} fit {measurer.GetFitWidth(node)} lefts [{string.Join(",", columns.Lefts)}] starts [{string.Join(",", columns.Starts)}] values [{string.Join(",", columns.Values)}] textRight {node.Width - QueryTreeTextMeasurer.TextPadding} need {measurer.DetailFont.MeasureText("Row Id: 80")}";

        File.AppendAllText(@"C:\Users\danny_irma8r7\AppData\Local\Temp\claude\s\318049558793\scratchpad\widths.txt", $"{isData},{hasToggle},{hasOffset}: {text}\n");
    }
}
