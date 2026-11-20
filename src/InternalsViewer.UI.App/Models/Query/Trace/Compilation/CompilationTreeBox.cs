using System;
using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeBox
{
    public required long Node { get; init; }

    public required string Name { get; init; }

    public required string Detail { get; init; }

    public string ToolTip { get; init; } = string.Empty;

    public double X { get; set; }

    public double Y { get; set; }

    public bool IsStage { get; init; }

    public bool IsActive { get; init; }

    public bool IsNew { get; init; }

    public bool IsCollapsed { get; init; }

    public IReadOnlyList<CompilationTreeBadge> Badges { get; init; } = [];

    public List<CompilationTreeBox> Links { get; } = [];

    public Action? Open { get; init; }

    public Action? Toggle { get; init; }

    public Action<bool>? Hover { get; init; }
}
