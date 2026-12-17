using System.Collections.ObjectModel;

namespace InternalsViewer.UI.App.Models.Query.Trace.ExecutionTrace;

public sealed class ExecutionTraceStackThread(uint threadId)
{
    public uint ThreadId { get; } = threadId;

    public ObservableCollection<ExecutionTraceStackCall> Calls { get; } = [];
}
