using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Symbols.Signatures;

[MemoryDiagnoser]
public class TypeNameTextBenchmarks
{
    private const int TypeCount = 1 << 14;

    private string[] Types { get; set; } = [];

    private string[] NormalisedTypes { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        Types = SymbolSampleList.GetParameterTypes(TypeCount);

        NormalisedTypes = [.. Types.Select(TypeNameText.Normalise)];
    }

    [Benchmark(OperationsPerInvoke = TypeCount)]
    public int Normalise_Type_Names()
    {
        Span<char> buffer = stackalloc char[TypeNameText.MaximumStackType];

        var length = 0;

        foreach (var type in Types)
        {
            length += TypeNameText.Normalise(type, buffer).Length;
        }

        return length;
    }

    [Benchmark(OperationsPerInvoke = TypeCount)]
    public int Get_Primitive_Types()
    {
        var count = 0;

        foreach (var type in NormalisedTypes)
        {
            if (TypeNameText.GetPrimitive(type) is not null)
            {
                count++;
            }
        }

        return count;
    }
}
