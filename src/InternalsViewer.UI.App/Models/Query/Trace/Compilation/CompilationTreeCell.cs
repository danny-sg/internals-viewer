using System;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed record CompilationTreeCell(string Text, bool IsAddress = false, Action? Open = null);
