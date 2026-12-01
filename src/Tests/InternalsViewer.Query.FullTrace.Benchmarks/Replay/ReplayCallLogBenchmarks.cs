using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Replay;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay;

[MemoryDiagnoser]
public class ReplayCallLogBenchmarks
{
    private const int CallCount = 1 << 16;

    private const int FunctionCount = 64;

    private const int InstanceCount = 4;

    private const int UniqueLocatorCount = 4096;

    private const int StackSlotCount = 2;

    private const int ArgumentSlot = 1;

    private const ulong FunctionBase = 0x7FF6_1000_0000;

    private const ulong InstanceBase = 0x1F4_0000_0000;

    private const ulong PageBase = 0x1_0000_0100;

    private ulong[] Functions { get; set; } = [];

    private ulong[] Instances { get; set; } = [];

    private Locator[] Locators { get; set; } = [];

    private ulong[] StackValues { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        Functions = new ulong[CallCount];

        Instances = new ulong[CallCount];

        Locators = new Locator[CallCount];

        StackValues = new ulong[CallCount * StackSlotCount];

        for (var index = 0; index < CallCount; index++)
        {
            Functions[index] = FunctionBase + (ulong)(index % FunctionCount) * 0x100;

            Instances[index] = InstanceBase + (ulong)(index / FunctionCount % InstanceCount) * 0x1000;

            Locators[index] = new Locator(ArgumentSlot, LocatorValueType.Page, PageBase + (ulong)(index % UniqueLocatorCount));

            for (var slot = 0; slot < StackSlotCount; slot++)
            {
                StackValues[index * StackSlotCount + slot] = InstanceBase + (ulong)(index * StackSlotCount + slot);
            }
        }
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Add_Call_Ends()
    {
        var log = new ReplayCallLog();

        for (var index = 0; index < CallCount; index++)
        {
            log.AddCallEnd(Functions[index], Instances[index], (uint)index, (ulong)index + 1, 0, (ulong)index, 1);
        }

        return log.CallEnds.Count;
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Add_Locators()
    {
        var log = new ReplayCallLog();

        for (var index = 0; index < CallCount; index++)
        {
            log.AddLocator(Functions[index], Instances[index], index, Locators[index], false);
        }

        return log.LocatorPool.Count;
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Add_Stack_Arguments()
    {
        var log = new ReplayCallLog();

        for (var index = 0; index < CallCount; index++)
        {
            log.AddStackArguments(Functions[index],
                                  Instances[index],
                                  (uint)index,
                                  StackValues.AsSpan(index * StackSlotCount, StackSlotCount));
        }

        return log.StackArguments.Count;
    }
}
