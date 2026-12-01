using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Symbols.Categories;

[MemoryDiagnoser]
public class CategoryRuleTableBenchmarks
{
    private const int NameCount = 1 << 14;

    private CategoryRuleTable Rules { get; set; } = null!;

    private string[] Names { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        Rules = CategoryRuleTable.Default;

        Names = SymbolSampleList.GetFunctionNames(NameCount);
    }

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Classify_Symbols()
    {
        var count = 0;

        foreach (var name in Names)
        {
            SymbolHelper.Split(name, out var className, out var methodName);

            if (Rules.Classify(SymbolSampleList.Module, className, methodName) != SymbolCategory.Unknown)
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = NameCount)]
    public int Classify_Operators()
    {
        var count = 0;

        foreach (var name in Names)
        {
            SymbolHelper.Split(name, out var className, out var methodName);

            if (Rules.ClassifyOperator(SymbolSampleList.Module, className, methodName).OperatorName is not null)
            {
                count++;
            }
        }

        return count;
    }
}
