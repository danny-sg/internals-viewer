using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Native;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay;

[MemoryDiagnoser]
public class ReplaySpansBenchmarks
{
    private const int SpanCount = 1 << 16;

    private const int BatchSize = 1 << 10;

    private const int ThreadCount = 4;

    private const int CallsPerSequence = 8;

    private const int NodeCount = 512;

    private const ulong InstructionsPerSequence = 4096;

    private CallSpan[] Spans { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        Spans = new CallSpan[SpanCount];

        for (var index = 0; index < SpanCount; index++)
        {
            var sequence = (ulong)(index / CallsPerSequence);

            var steps = (ulong)(index % CallsPerSequence) * 16;

            Spans[index] = new CallSpan(sequence,
                                        steps,
                                        sequence + 1,
                                        steps + 8,
                                        sequence * InstructionsPerSequence + steps,
                                        (sequence + 1) * InstructionsPerSequence + steps + 8,
                                        index % NodeCount,
                                        (uint)(index / BatchSize % ThreadCount) + 1,
                                        (uint)index,
                                        0);
        }
    }

    [Benchmark(OperationsPerInvoke = SpanCount)]
    public int Add_Call_Spans()
    {
        var spans = new ReplaySpans();

        for (var start = 0; start < SpanCount; start += BatchSize)
        {
            spans.Add(Spans.AsSpan(start, BatchSize));
        }

        return spans.Threads.Count;
    }
}
