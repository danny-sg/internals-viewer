using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay.Hooks;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Hooks;

[MemoryDiagnoser]
public class PlanNodeHookBenchmarks
{
    private const int IteratorCount = 32;

    private const int CallCount = 1 << 14;

    private const int BlockAlignment = 0x40;

    private const uint Thread = 1;

    private const ulong GetRow = 0x7FF6_1000_1000;

    private const ulong PlanObjectTable = 0x7FF6_2000_0000;

    private const ulong ImageBase = 0x1F4_0000_0000;

    private const ulong Query = 0x1F4_1000_0000;

    private MemoryImageReplay Replay { get; set; } = null!;

    private ulong[] Arguments { get; set; } = [];

    private PlanNodeHook Hook { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        var layout = EngineLayout.Latest;

        var fieldEnd = new[]
                       {
                           layout.Iterator.PlanObjectField.Offset,
                           layout.PlanObject.NodeIdField.Offset,
                           layout.PlanObject.QueryField.Offset
                       }.Max() + sizeof(ulong);

        var blockSize = (fieldEnd + BlockAlignment - 1) / BlockAlignment * BlockAlignment;

        Replay = new MemoryImageReplay(ImageBase, IteratorCount * blockSize * 2);

        Arguments = new ulong[IteratorCount * ArgumentLayout.RegisterCount];

        for (var index = 0; index < IteratorCount; index++)
        {
            var iterator = ImageBase + (ulong)(index * blockSize * 2);

            var planObject = iterator + (ulong)blockSize;

            Replay.Write(iterator + (ulong)layout.Iterator.PlanObjectField.Offset, planObject)
                  .Write(planObject, PlanObjectTable)
                  .Write(planObject + (ulong)layout.PlanObject.NodeIdField.Offset, index)
                  .Write(planObject + (ulong)layout.PlanObject.QueryField.Offset, Query);

            Arguments[index * ArgumentLayout.RegisterCount] = iterator;
        }

        Hook = new PlanNodeHook(new AddressTable<PlanNodeFunctionType>(new Dictionary<ulong, PlanNodeFunctionType>
                                                                       {
                                                                           [GetRow] = PlanNodeFunctionType.Iterator
                                                                       }),
                                new AddressTable<PlanObjectClass>(new Dictionary<ulong, PlanObjectClass>
                                                                  {
                                                                      [PlanObjectTable] = PlanObjectClass.Row
                                                                  }));

        for (var index = 0; index < IteratorCount; index++)
        {
            Hook.OnEntry(GetCall(index), Replay);
        }

        if (Hook.GetPlanNodes().Count != IteratorCount)
        {
            throw new InvalidOperationException("The iterators were not resolved to plan nodes");
        }
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public void Enter_Known_Iterators()
    {
        for (var index = 0; index < CallCount; index++)
        {
            Hook.OnEntry(GetCall(index), Replay);
        }
    }

    private TraceHookCall GetCall(int index)
    {
        var iterator = index % IteratorCount;

        return new TraceHookCall
        {
            FunctionAddress = GetRow,
            InstanceAddress = Arguments[iterator * ArgumentLayout.RegisterCount],
            CallId = (ulong)index + 1,
            CallIndex = (uint)index,
            Thread = Thread,
            Arguments = Arguments.AsSpan(iterator * ArgumentLayout.RegisterCount, ArgumentLayout.RegisterCount),
            Position = new TracePosition((ulong)index + 1, 0)
        };
    }
}
