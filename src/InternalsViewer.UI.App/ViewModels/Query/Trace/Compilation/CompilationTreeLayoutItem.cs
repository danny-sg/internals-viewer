using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal readonly record struct CompilationTreeLayoutItem(CompilationTreeBox Box, long Parent, bool IsNewLink);
