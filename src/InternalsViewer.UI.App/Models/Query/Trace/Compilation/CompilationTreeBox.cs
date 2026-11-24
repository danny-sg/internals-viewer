using System;
using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeBox
{
    public const double HeaderHeight = 22;

    public const double RowHeight = 18;

    public const double ChevronSpace = 12;

    public required long Node { get; init; }

    public required string Name { get; init; }

    public required string Detail { get; init; }

    public string ToolTip { get; init; } = string.Empty;

    public double X { get; set; }

    public double Y { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }

    public bool IsStage { get; init; }

    public bool IsActive { get; init; }

    public bool IsNew { get; init; }

    public bool IsCollapsed { get; init; }

    public IReadOnlyList<CompilationTreeBadge> Badges { get; init; } = [];

    public IReadOnlyList<CompilationTreeRow> Rows { get; init; } = [];

    public Action? Open { get; init; }

    public Action? Toggle { get; init; }

    public Action<bool>? Hover { get; init; }
}
