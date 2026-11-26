using System;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public readonly record struct CompilationTreeContainer(double X,
                                                       double Y,
                                                       double Width,
                                                       double Height,
                                                       string? Operator,
                                                       string? OperatorIcon,
                                                       Action? ExpandAll,
                                                       Action? CollapseAll,
                                                       Action? Toggle = null,
                                                       bool IsCollapsed = false);
