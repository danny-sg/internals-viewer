using System;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeRow
{
    public required string Name { get; init; }

    public required string Detail { get; init; }

    public int Depth { get; init; }

    public string ToolTip { get; init; } = string.Empty;

    public bool IsNew { get; init; }

    public Action? Open { get; init; }

    public Action<bool>? Hover { get; init; }
}
