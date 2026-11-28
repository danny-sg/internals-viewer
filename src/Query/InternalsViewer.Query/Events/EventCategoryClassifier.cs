using InternalsViewer.Query.Events.Locks;
using InternalsViewer.Query.Events.Waits;

namespace InternalsViewer.Query.Events;

/// <summary>
/// Buckets lock and wait events into one of four families (IO, CPU, Concurrency, Parallelism)
/// </summary>
public static class EventCategoryClassifier
{
    public const int CategoryCount = 4;

    internal static EventCategory? GetCategory(EngineEvent engineEvent) => engineEvent switch
    {
        // A lock is always a concurrency/blocking concern
        LockEvent 
            => EventCategory.Concurrency,
        WaitEvent wait 
            => Categorise(wait.WaitTypeName),
        _ => null,
    };

    public static EventCategory Categorise(WaitType waitType) => Categorise(waitType.ToString());

    public static EventCategory Categorise(string name)
    {
        if (IsParallelism(name))
        {
            return EventCategory.Parallelism;
        }

        if (IsIo(name))
        {
            return EventCategory.Io;
        }

        if (IsCpu(name))
        {
            return EventCategory.Cpu;
        }

        if (IsConcurrency(name))
        {
            return EventCategory.Concurrency;
        }

        // Memory grants, compilation, preemptive, etc. fold into CPU as the catch-all
        return EventCategory.Cpu;
    }

    // ReSharper disable CommentTypo
    // ReSharper disable StringLiteralTypo
    private static bool IsParallelism(string name) =>
      
        // CXPACKET, CXCONSUMER, CXSYNC_*
        name.StartsWith("CX") ||              
        name == "EXCHANGE" ||
    
        name == "EXECSYNC" ||
        name.StartsWith("HASH_TABLE") ||
        name.StartsWith("BITMAP");

    private static bool IsIo(string name) =>
        // buffer IO
        name.StartsWith("PAGEIOLATCH") ||     
        name == "WRITELOG"

        // transaction log IO
        || name == "LOGBUFFER" 
        || name.StartsWith("LOGMGR") ||

        name.Contains("IO_COMPLETION") ||
        name == "ASYNC_IO_COMPLETION" ||
        name == "NETWORK_IO" ||
        name == "BACKUPIO" ||
        name.StartsWith("DISKIO") ||
        name == "WRITE_COMPLETION" ||
        name == "IO_RETRY" ||
        name == "IO_QUEUE_LIMIT";

    private static bool IsCpu(string name) =>
        name == "SOS_SCHEDULER_YIELD" ||
        name == "THREADPOOL" ||
        name.StartsWith("SOS_WORKER") ||
        name == "CMEMTHREAD" ||
        name == "CMEMPARTITIONED";

    private static bool IsConcurrency(string name) =>
        // locks
        name.StartsWith("LCK_") ||
        // non-buffer latches
        name.StartsWith("LATCH") ||
        // buffer (non-IO) latches
        name.StartsWith("PAGELATCH") ||       
        name.StartsWith("TRANMARKLATCH") ||
        name.Contains("TRANSACTION");
}
