using System.Collections.Generic;
using Windows.UI;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeNode
{
    public const double MinimumWidth = 190;

    public const double HeaderHeight = 22;

    public const double RowHeight = 20;

    public const double ChevronSpace = 12;

    public const double IconSize = 16;

    public const double OperatorHeight = 28;

    public const double IconGap = 6;

    public const double CellWidth = 56;

    public const double DataValueWidth = 220;

    public const double RowValueWidth = 150;

    public const double RowNameCharacterWidth = 6.7;

    public const double RowValueCharacterWidth = 7.3;

    public const double ExpressionIconSize = 12;

    public const double VerticalNameWidth = 14;

    public const double StepSize = 10;

    public const double StepGap = 5;

    public const double StepButtonsWidth = 2 * (StepSize + StepGap);

    public const double ActivityHeight = 5;

    public required long Id { get; init; }

    public required string Name { get; init; }

    public required string Detail { get; init; }

    public int MaximumNameLength { get; init; }

    public string ToolTip { get; init; } = string.Empty;

    public string? Operator { get; init; }

    public double ActivitySpace => Activity is null ? 0 : ActivityHeight;

    public double TitleTop => (Operator is null ? 0 : OperatorHeight) + ActivitySpace;

    public double RowsTop => TitleTop + HeaderHeight;

    public string? OperatorIcon { get; init; }

    public double X { get; set; }

    public double Y { get; set; }

    public double Width { get; set; }

    public double? DraggedWidth { get; set; }

    public double? FixedWidth { get; set; }

    public long? Panel { get; init; }

    public long? Container { get; set; }

    public Color? ContainerColour { get; init; }

    public QueryTreeBadge? ContainerBadge { get; init; }

    public string? Align { get; init; }

    public double Height { get; set; }

    public bool IsStage { get; init; }

    public bool IsActive { get; init; }

    public bool IsNew { get; init; }

    public bool IsCollapsed { get; init; }

    public bool IsPinned { get; init; }

    public bool IsIdle { get; init; }

    public bool IsEmpty { get; init; }

    public bool IsObjectLink { get; init; }

    public bool IsBottomRight { get; init; }

    public bool IsOutsideContainer { get; init; }

    public bool IsData { get; init; }

    public bool IsHeld { get; init; }

    public bool IsContainerCollapsed { get; init; }

    public bool IsContainerInTab { get; init; }

    public bool IsSteppable { get; init; }

    public IReadOnlyList<QueryTreeBadge> Badges { get; init; } = [];

    public QueryTreeWatch? Watch { get; init; }

    public QueryTreeWatch? ContainerWatch { get; init; }

    public IReadOnlyList<QueryTreeRow> Rows { get; init; } = [];

    public QueryTreeActivity? Activity { get; init; }

    public QueryTreeFieldMenu? FieldMenu { get; init; }

    public Action? Open { get; init; }

    public Action? Toggle { get; init; }

    public Action? ExpandAll { get; init; }

    public Action? CollapseAll { get; init; }

    public Action? ToggleContainer { get; init; }

    public Action? OpenContainerTab { get; init; }

    public Action? SetStart { get; init; }

    public Action? ClearStart { get; init; }

    public Action? StepBack { get; init; }

    public Action? Step { get; init; }

    public Action<bool>? Hover { get; init; }

    public static double GetMinimumValueWidth(QueryTreeRow row, double reserve) => row.MaximumDetailLength > 0 ? CellWidth : reserve;
}
