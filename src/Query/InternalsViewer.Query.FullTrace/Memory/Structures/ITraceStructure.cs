namespace InternalsViewer.Query.FullTrace.Memory.Structures;

public interface ITraceStructure<TSelf> where TSelf : class, ITraceStructure<TSelf>
{
    static abstract TSelf? Read(TraceState state, ulong address);
}
