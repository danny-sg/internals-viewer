namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Enums;

public enum BufferLatchState
{
    Released,
    Keep,
    Shared,
    Exclusive,
    Waiting
}
