using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.Events.Parsing;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Symbols.Signatures;

[MemoryDiagnoser]
public class FunctionSignatureBenchmarks
{
    private const int SignatureCount = 1 << 14;

    private SymbolSample[] Functions { get; set; } = [];

    private StringInternPool Strings { get; } = new();

    private List<string> Parameters { get; } = [];

    [GlobalSetup]
    public void Setup() => Functions = SymbolSampleList.GetFunctions(SignatureCount);

    [Benchmark(OperationsPerInvoke = SignatureCount)]
    public int Parse_Signatures()
    {
        var count = 0;

        foreach (var function in Functions)
        {
            Parameters.Clear();

            if (FunctionSignature.TryParse(function.Signature, function.DecoratedName, Strings, Parameters, out _, out _, out _))
            {
                count += Parameters.Count;
            }
        }

        return count;
    }

    [Benchmark(OperationsPerInvoke = SignatureCount)]
    public int Hash_Parameters()
    {
        var hash = 0;

        foreach (var function in Functions)
        {
            hash ^= FunctionSignature.HashParameters(function.Signature);
        }

        return hash;
    }

    [Benchmark(OperationsPerInvoke = SignatureCount)]
    public int Get_Function_Types()
    {
        var count = 0;

        foreach (var function in Functions)
        {
            if (FunctionSignature.GetFunctionType(function.DecoratedName) is not null)
            {
                count++;
            }
        }

        return count;
    }
}
