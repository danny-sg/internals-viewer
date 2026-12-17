using System.Collections.Generic;
using Windows.UI;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeRow
{
    public const int FirstCellHeading = 2;

    public string Index { get; init; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public QueryTreeOuterLabel[] OuterLabels { get; set; } = [];

    public required string Name { get; set; }

    public string Detail { get; set; } = string.Empty;

    public int MaximumNameLength { get; init; }

    public int MaximumDetailLength { get; set; }

    public double MinimumValueWidth { get; init; }

    public string? ValueName { get; set; }

    public List<QueryTreeCell> Cells { get; set; } = [];

    public int Depth { get; set; }

    public IReadOnlyList<string> Headings { get; init; } = Array.Empty<string>();

    public string ToolTip { get; init; } = string.Empty;

    public bool IsNew { get; init; }

    public bool IsCurrent { get; set; }

    public bool IsOutput { get; init; }

    public bool IsCopy { get; init; }

    public bool IsExpression { get; init; }

    public bool IsData { get; init; }

    public bool IsValue { get; set; }

    public bool IsAddress { get; init; }

    public bool IsId { get; init; }

    public bool IsHeld { get; init; }

    public bool IsRole { get; init; }

    public bool IsRight { get; init; }

    public bool IsLeft { get; init; }

    public bool IsHeader { get; set; }

    public bool IsBoxTitle { get; set; }

    public bool IsElementTitle { get; set; }

    public long? Node { get; init; }

    public long? LabelNode { get; set; }

    public QueryTreeRowField? Field { get; set; }

    public int? Offset { get; set; }

    public bool IsLinked { get; set; }

    public bool IsVertical { get; set; }

    public bool IsCollapsed { get; set; }

    public bool IsListCollapsed { get; set; }

    public bool IsInTab { get; set; }

    public Action? ToggleList { get; set; }

    public Action? Toggle { get; set; }

    public Action? OpenTab { get; set; }

    public Action? OpenObjectTab { get; set; }

    public Action? OpenLabelTab { get; set; }

    public Action? Open { get; init; }

    public Action? LabelOpen { get; set; }

    public QueryTreeFieldMenu? FieldMenu { get; set; }

    public QueryTreeFieldMenu? LabelFieldMenu { get; set; }

    public Action? Embed { get; set; }

    public Action? ClearEmbed { get; set; }

    public Action<bool>? Hover { get; init; }

    public QueryTreeWatch? Watch { get; set; }

    public QueryTreeCurrentCall? CurrentCall { get; init; }

    public Color? CallColour { get; set; }

    public int CallDepth { get; set; }

    public string OffsetText => Offset is { } offset ? $"+0x{offset:X}" : string.Empty;

    public bool IsNameOnly => Headings.Count == 0 && Cells.Count == 0 && Detail == Name;

    public int TableCellCount => Math.Max(0, Headings.Count - FirstCellHeading);
}
