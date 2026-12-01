using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Benchmarks.Symbols;
using InternalsViewer.Query.FullTrace.Locators;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Locators;

[MemoryDiagnoser]
public class LocatorTypeBenchmarks
{
    private const int TypeCount = 1 << 14;

    private string[] Types { get; set; } = [];

    [GlobalSetup]
    public void Setup() => Types = SymbolSampleList.GetParameterTypes(TypeCount);

    [Benchmark(OperationsPerInvoke = TypeCount)]
    public int Get_Locator_Types()
    {
        var count = 0;

        foreach (var type in Types)
        {
            if (LocatorType.GetLocatorType(type) is not null)
            {
                count++;
            }
        }

        return count;
    }
}
