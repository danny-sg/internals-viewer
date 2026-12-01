using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Symbols;

[MemoryDiagnoser]
public class SymbolTableBenchmarks
{
    private const int SymbolCount = 1 << 14;

    private SymbolTable Table { get; set; } = null!;

    [GlobalSetup]
    public void Setup() => Table = SymbolSampleList.Build(SymbolCount);

    [Benchmark(OperationsPerInvoke = SymbolCount)]
    public int Build_Symbol_Table() => SymbolSampleList.Build(SymbolCount).Count;

    [Benchmark(OperationsPerInvoke = SymbolCount)]
    public int Read_Symbol_Names()
    {
        var symbol = Table.Read();

        var length = 0;

        while (symbol.MoveNext())
        {
            length += symbol.Name.Length;
        }

        return length;
    }

    [Benchmark(OperationsPerInvoke = SymbolCount)]
    public int Read_Parsed_Signatures()
    {
        var symbol = Table.Read();

        var count = 0;

        while (symbol.MoveNext())
        {
            if (symbol.Parsed is { } signature)
            {
                count += signature.Parameters.Count;
            }
        }

        return count;
    }
}
