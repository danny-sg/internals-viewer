using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.Watches;
using InternalsViewer.Query.FullTrace.Replay.Native;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Memory.History.Capture.Watches;

[MemoryDiagnoser]
public class WatchHitStoreBenchmarks
{
    private const int HitCount = 1 << 16;

    private const int RunLength = 64;

    private const int ThreadCount = 2;

    private const int SlotCount = 512;

    private const int HitsPerSequence = 4;

    private const uint ValueSize = sizeof(ulong);

    private const ulong BlockBase = 0x1F4_0000_0000;

    private const ulong CodeBase = 0x7FF6_1000_0000;

    private WatchHit[] Hits { get; set; } = [];

    private byte[] Bytes { get; set; } = [];

    [GlobalSetup]
    public void Setup()
    {
        Hits = new WatchHit[HitCount];

        Bytes = new byte[HitCount * ValueSize];

        new Random(1).NextBytes(Bytes);

        for (var index = 0; index < HitCount; index++)
        {
            Hits[index] = new WatchHit(1000 + (ulong)(index / HitsPerSequence),
                                       (ulong)(index % HitsPerSequence) * 3,
                                       BlockBase + (ulong)(index % SlotCount) * ValueSize,
                                       CodeBase + (ulong)(index % 16) * 0x10,
                                       (uint)(index / RunLength % ThreadCount) + 1,
                                       ValueSize,
                                       (uint)index * ValueSize,
                                       0);
        }
    }

    [Benchmark(OperationsPerInvoke = HitCount)]
    public int Add_Watch_Hits()
    {
        var store = new WatchHitStore();

        foreach (ref readonly var hit in Hits.AsSpan())
        {
            store.Add(hit, Bytes.AsSpan((int)hit.Offset, (int)hit.Size));
        }

        return store.Count;
    }
}
