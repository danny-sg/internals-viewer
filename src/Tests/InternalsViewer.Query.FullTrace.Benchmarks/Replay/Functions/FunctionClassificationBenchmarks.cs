using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Benchmarks.Symbols;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Replay.Functions;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Functions;

[MemoryDiagnoser]
public class FunctionClassificationBenchmarks
{
    private const int NameCount = 1 << 14;

    private string[] Names { get; set; } = [];

    [GlobalSetup]
    public void Setup() => Names = SymbolSampleList.GetFunctionNames(NameCount);

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Is_Instance_Method()
    {
        var count = 0;

        foreach (var name in Names)
        {
            if (InstanceMethodLookup.IsInstanceMethod(name))
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Is_Instance_Class()
    {
        var count = 0;

        foreach (var name in Names)
        {
            if (IteratorSymbolLookup.IsInstanceClass(name))
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Get_Plan_Node_Function_Type()
    {
        var count = 0;

        foreach (var name in Names)
        {
            if (PlanNodeFunctionLookup.GetFunctionType(name) is not null)
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Get_Buffer_Pool_Function_Type()
    {
        var count = 0;

        foreach (var name in Names)
        {
            if (BufferPoolFunctionLookup.GetFunctionType(name) is not null)
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Classify_Allocation_Function()
    {
        var count = 0;

        for (var index = 0; index < Names.Length; index++)
        {
            if (AllocationFunction.Classify(SymbolSampleList.GetRva(index), Names[index]) is not null)
            {
                count++;
            }
        }

        return count;
    }
}
