using System;
using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeRow
{
    public const int FirstCellHeading = 2;

    public string Index { get; init; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public required string Name { get; init; }

    public string Detail { get; init; } = string.Empty;

    public IReadOnlyList<CompilationTreeCell> Cells { get; init; } = Array.Empty<CompilationTreeCell>();

    public int Depth { get; init; }

    public IReadOnlyList<string> Headings { get; init; } = Array.Empty<string>();

    public string ToolTip { get; init; } = string.Empty;

    public bool IsNew { get; init; }

    public bool IsCurrent { get; init; }

    public bool IsOutput { get; init; }

    public bool IsExpression { get; init; }

    public bool IsData { get; init; }

    public bool IsValue { get; init; }

    public bool IsAddress { get; init; }

    public bool IsHeld { get; init; }

    public long? Node { get; init; }

    public bool IsLinked { get; set; }

    public bool IsVertical { get; set; }

    public bool IsCollapsed { get; set; }

    public bool IsListCollapsed { get; set; }

    public Action? ToggleList { get; set; }

    public Action? Toggle { get; set; }

    public Action? ExpandAll { get; set; }

    public Action? CollapseAll { get; set; }

    public Action? Open { get; init; }

    public CompilationTreeFieldMenu? FieldMenu { get; init; }

    public Action<bool>? Hover { get; init; }

    public bool IsNameOnly => Headings.Count == 0 && Detail == Name;

    public int TableCellCount => Math.Max(0, Headings.Count - FirstCellHeading);

    public bool HasTableDetail => Headings.Count < FirstCellHeading || Headings[FirstCellHeading - 1].Length > 0;
}
