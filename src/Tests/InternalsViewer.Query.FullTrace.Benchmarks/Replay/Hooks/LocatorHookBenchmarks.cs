using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Hooks;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Hooks;

[MemoryDiagnoser]
public class LocatorHookBenchmarks
{
    private const int CallCount = 1 << 16;

    private const int PageCount = 1024;

    private const int ArgumentSlot = 1;

    private const int BlockAlignment = 0x40;

    private const uint Thread = 1;

    private const ulong EntryRead = 0x7FF6_1000_1000;

    private const ulong ReturnRead = 0x7FF6_1000_2000;

    private const ulong PageHandleRead = 0x7FF6_1000_3000;

    private const ulong ImageBase = 0x1F4_0000_0000;

    private const ulong PageBase = 0x1_0000_0100;

    private MemoryImageReplay Replay { get; set; } = null!;

    private LocatorRead[] Reads { get; } =
    [
        new(EntryRead, ArgumentSlot, false, LocatorValueType.Page),
        new(ReturnRead, ArgumentSlot, true, LocatorValueType.Page),
        new(PageHandleRead, ArgumentSlot, false, LocatorValueType.Page, LocatorPageSource.PageHandle)
    ];

    private ulong[] DirectArguments { get; set; } = [];

    private ulong[] PageHandleArguments { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        var layout = EngineLayout.Latest;

        var handleOffset = (ulong)layout.PageLocation.PageHandleBufferField.Offset;

        var pageIdOffset = (ulong)layout.Buffer.PageIdField.Offset;

        var fieldEnd = (int)Math.Max(handleOffset, pageIdOffset) + sizeof(ulong);

        var blockSize = (fieldEnd + BlockAlignment - 1) / BlockAlignment * BlockAlignment;

        Replay = new MemoryImageReplay(ImageBase, PageCount * blockSize * 3);

        DirectArguments = new ulong[PageCount * ArgumentLayout.RegisterCount];

        PageHandleArguments = new ulong[PageCount * ArgumentLayout.RegisterCount];

        for (var page = 0; page < PageCount; page++)
        {
            var value = ImageBase + (ulong)(page * blockSize * 3);

            var handle = value + (ulong)blockSize;

            var buffer = handle + (ulong)blockSize;

            Replay.Write(value, PageBase + (ulong)page)
                  .Write(value + sizeof(ulong), handle)
                  .Write(handle + handleOffset, buffer)
                  .Write(buffer + pageIdOffset, PageBase + (ulong)page);

            DirectArguments[page * ArgumentLayout.RegisterCount + ArgumentSlot] = value;

            PageHandleArguments[page * ArgumentLayout.RegisterCount + ArgumentSlot] = value + sizeof(ulong);
        }

        if (Read_Entry_Locators() != PageCount || Read_Return_Locators() != PageCount || Read_Page_Handle_Locators() != PageCount)
        {
            throw new InvalidOperationException("The locators were not read from the memory image");
        }
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Read_Entry_Locators()
    {
        var log = new ReplayCallLog();

        var hook = new LocatorHook(Reads, log);

        for (var index = 0; index < CallCount; index++)
        {
            hook.OnEntry(GetCall(EntryRead, DirectArguments, index), Replay);
        }

        return log.LocatorPool.Count;
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Read_Return_Locators()
    {
        var log = new ReplayCallLog();

        var hook = new LocatorHook(Reads, log);

        for (var index = 0; index < CallCount; index++)
        {
            hook.OnEntry(GetCall(ReturnRead, DirectArguments, index), Replay);

            hook.OnReturn(GetCall(ReturnRead, DirectArguments, index), Replay);
        }

        return log.LocatorPool.Count;
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Read_Page_Handle_Locators()
    {
        var log = new ReplayCallLog();

        var hook = new LocatorHook(Reads, log);

        for (var index = 0; index < CallCount; index++)
        {
            hook.OnEntry(GetCall(PageHandleRead, PageHandleArguments, index), Replay);
        }

        return log.LocatorPool.Count;
    }

    private static TraceHookCall GetCall(ulong function, ulong[] arguments, int index)
    {
        var page = index % PageCount;

        return new TraceHookCall
        {
            FunctionAddress = function,
            CallId = (ulong)index + 1,
            CallIndex = (uint)index,
            Thread = Thread,
            Arguments = arguments.AsSpan(page * ArgumentLayout.RegisterCount, ArgumentLayout.RegisterCount),
            Position = new TracePosition((ulong)index + 1, 0)
        };
    }
}
