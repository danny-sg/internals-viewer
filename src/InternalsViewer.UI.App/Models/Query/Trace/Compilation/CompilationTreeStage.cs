using InternalsViewer.Query.FullTrace;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed record CompilationTreeStage(string Name, TracePoint Point, int Stage);
