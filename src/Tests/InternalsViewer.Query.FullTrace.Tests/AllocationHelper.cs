namespace InternalsViewer.Query.FullTrace.Tests;

internal static class AllocationHelper
{
    private const int WarmUpCount = 3;

    public static long GetAllocatedBytes(Action action)
    {
        for (var index = 0; index < WarmUpCount; index++)
        {
            action();
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        action();

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
