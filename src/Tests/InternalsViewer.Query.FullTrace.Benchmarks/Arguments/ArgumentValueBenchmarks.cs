using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.Events.Parsing;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Benchmarks.Symbols;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Arguments;

[MemoryDiagnoser]
public class ArgumentValueBenchmarks
{
    private const int TypeCount = 1 << 14;

    private string[] Types { get; set; } = [];

    private StringInternPool Strings { get; } = new();

    [GlobalSetup]
    public void Setup() => Types = SymbolSampleList.GetParameterTypes(TypeCount);

    [Benchmark(OperationsPerInvoke = TypeCount)]
    public int Get_Pointee_Classes()
    {
        var count = 0;

        foreach (var type in Types)
        {
            if (ArgumentValue.GetPointeeClass(type, Strings) is not null)
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = TypeCount)]
    public int Find_Class_Pointers()
    {
        var count = 0;

        foreach (var type in Types)
        {
            if (ArgumentValue.IsClassPointer(type))
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = TypeCount)]
    public int Find_Readable_Types()
    {
        var count = 0;

        foreach (var type in Types)
        {
            if (ArgumentValue.IsReadable(type))
            {
                count++;
            }
        }

        return count;
    }
}
