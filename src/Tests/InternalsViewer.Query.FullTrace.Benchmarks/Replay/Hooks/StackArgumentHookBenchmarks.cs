using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Hooks;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Hooks;

[MemoryDiagnoser]
public class StackArgumentHookBenchmarks
{
    private const int CallCount = 1 << 16;

    private const int FrameCount = 256;

    private const int FrameSize = 0x100;

    private const int SlotCount = 3;

    private const uint Thread = 1;

    private const ulong Function = 0x7FF6_1000_1000;

    private const ulong ReturnAddress = 0x7FF6_1000_5000;

    private const ulong StackBase = 0x8F_0000_0000;

    private MemoryImageReplay Replay { get; set; } = null!;

    private ulong[] Arguments { get; } = new ulong[ArgumentLayout.RegisterCount];

    private AddressTable<int> Functions { get; } = new(new Dictionary<ulong, int> { [Function] = SlotCount });

    [GlobalSetup]
    public void Setup()
    {
        Replay = new MemoryImageReplay(StackBase, FrameCount * FrameSize);

        for (var frame = 0; frame < FrameCount; frame++)
        {
            var stackPointer = GetStackPointer(frame);

            Replay.Write(stackPointer, ReturnAddress);

            for (var slot = 0; slot < SlotCount; slot++)
            {
                var address = stackPointer + ArgumentLayout.StackArgumentOffset + (ulong)slot * sizeof(ulong);

                Replay.Write(address, StackBase + (ulong)(frame * SlotCount + slot));
            }
        }
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Capture_Stack_Arguments()
    {
        var log = new ReplayCallLog();

        var hook = new StackArgumentHook(Functions, log);

        for (var index = 0; index < CallCount; index++)
        {
            hook.OnEntry(GetCall(index), Replay);
        }

        return log.StackArguments.Count;
    }

    private static ulong GetStackPointer(int frame) => StackBase + (ulong)frame * FrameSize;

    private TraceHookCall GetCall(int index) => new()
    {
        FunctionAddress = Function,
        CallId = (ulong)index + 1,
        CallIndex = (uint)index,
        Thread = Thread,
        Arguments = Arguments,
        StackPointer = GetStackPointer(index % FrameCount),
        ReturnAddress = ReturnAddress,
        Position = new TracePosition((ulong)index + 1, 0)
    };
}
