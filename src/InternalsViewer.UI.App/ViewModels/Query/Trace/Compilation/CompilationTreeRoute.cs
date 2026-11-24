using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed record CompilationTreeRoute(IReadOnlyList<CompilationTreeLine> Lines, IReadOnlyList<CompilationTreeLine> Path);
