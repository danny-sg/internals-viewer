using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Calls;

[MemoryDiagnoser]
public class TraceCallStoreBenchmarks
{
    private const int CallCount = 4 * TraceCallStore.BlockCallCount;

    private const int ObjectCount = 64;

    private const int NodeCount = 32;

    private const ulong InstanceBase = 0x1F4_0000_0000;

    private ulong[] Template { get; set; } = [];

    private ulong[] Columns { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        Template = new ulong[CallCount * TraceCallColumnSet.ValueCount];

        Columns = new ulong[Template.Length];

        for (var call = 0; call < CallCount; call++)
        {
            var sequence = 1000 + (ulong)call * 3;

            Set(TraceCallColumnSet.FromSequenceIndex, call, sequence);

            Set(TraceCallColumnSet.FromStepsIndex, call, (ulong)(call % 7) * 12);

            Set(TraceCallColumnSet.FlagsIndex, call, 0);

            for (var argument = 0; argument < ArgumentLayout.RegisterCount; argument++)
            {
                Set(TraceCallColumnSet.IntegerOffset + argument,
                    call,
                    InstanceBase + (ulong)(call % ObjectCount) * 0x40 + (ulong)argument * sizeof(ulong));
            }

            Set(TraceCallColumnSet.ReturnValueIndex, call, (ulong)(call % 2));

            Set(TraceCallColumnSet.NodeIndex, call, (ulong)(call % NodeCount));

            Set(TraceCallColumnSet.ToSequenceIndex, call, sequence + 2);

            Set(TraceCallColumnSet.ToStepsIndex, call, (ulong)(call % 5) * 4);
        }
    }

    [Benchmark(OperationsPerInvoke = CallCount)]
    public int Compress_Call_Blocks()
    {
        Template.CopyTo(Columns, 0);

        return TraceCallStore.CompressBlocks(Columns, CallCount).Length;
    }

    private void Set(int column, int call, ulong value) => Template[column * CallCount + call] = value;
}
