using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Benchmarks.Symbols;
using InternalsViewer.Query.FullTrace.Replay.Functions;
using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Functions;

[MemoryDiagnoser]
public class ReplayFunctionScanBenchmarks
{
    private const int SymbolCount = 1 << 14;

    private SymbolTable Table { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        Table = SymbolSampleList.Build(SymbolCount);

        var functions = ReplayFunctionScan.Scan(Table, SymbolSampleList.Module);

        if (functions.InstanceMethods.Length == 0
            || functions.LocatorReads.Length == 0
            || functions.AllocationFunctions.Length == 0
            || functions.AddressMapFunctions.Length == 0
            || functions.PlanNodeFunctions.Count == 0
            || functions.BufferPoolFunctions.Count == 0
            || functions.Vtables.Count == 0)
        {
            throw new InvalidOperationException("The sample symbols did not reach every function lookup");
        }
    }

    [Benchmark(OperationsPerInvoke = SymbolCount)]
    public int Scan_Functions() => ReplayFunctionScan.Scan(Table, SymbolSampleList.Module).AddressMapFunctions.Length;
}
