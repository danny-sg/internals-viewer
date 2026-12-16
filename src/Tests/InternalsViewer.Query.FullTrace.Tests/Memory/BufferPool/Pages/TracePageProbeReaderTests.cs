using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.BufferPool.Pages;

[Trait("Category", "Unit")]
public class TracePageProbeReaderTests
{
    private const uint Thread = 7;

    private const uint OtherThread = 9;

    private const string SearchPage = "PageRef::SearchPage";

    private static readonly TraceSpan Seek = Span(1, 10, 60);

    private static readonly List<(uint Thread, TraceSpan Span, string Symbol)> Spans =
    [
        (Thread, Seek, "BTreeMgr::Seek"),
        (Thread, Span(2, 20, 30), SearchPage),
        (Thread, Span(2, 40, 50), SearchPage),
        (Thread, Span(2, 52, 55), SearchPage),
        (Thread, Span(2, 70, 80), SearchPage),
        (OtherThread, Span(2, 21, 29), SearchPage)
    ];

    private static readonly Dictionary<ulong, RowIdentifier?> Rows = new()
    {
        [0x1000] = new(1, 400, 1),
        [0x2000] = new(1, 400, 2),
        [0x3000] = null,
        [0x4000] = new(1, 400, 4),
        [0x5000] = new(1, 401, 5),
        [0x6000] = new(1, 401, 6),
        [0x7000] = new(1, 402, 7)
    };

    private static readonly TracePageReadList Reads = new([new TracePageRead(At(15), Thread, 0x1000, 2),
                                                           new TracePageRead(At(22), Thread, 0x2000, 2),
                                                           new TracePageRead(At(23), OtherThread, 0x7000, 2),
                                                           new TracePageRead(At(24), Thread, 0x2000, 2),
                                                           new TracePageRead(At(25), Thread, 0x3000, 2),
                                                           new TracePageRead(At(26), Thread, 0x4000, 2),
                                                           new TracePageRead(At(42), Thread, 0x5000, 2),
                                                           new TracePageRead(At(53), Thread, 0x3000, 2),
                                                           new TracePageRead(At(75), Thread, 0x6000, 2)]);

    [Fact]
    public void A_Probe_Is_Each_New_Record_A_Search_In_The_Call_Reads_On_Its_Thread_Then_Clears_When_The_Search_Returns()
    {
        var probes = GetReader([new(OtherThread, [Span(4, 5, 90)]), new(Thread, [Seek])])
            .GetProbes(Seek, GlobPattern.Parse(SearchPage), _ => false);

        List<(TracePosition, RowIdentifier?, int)> expected = [(At(22), new(1, 400, 2), 2),
                                                               (At(26), new(1, 400, 4), 2),
                                                               (At(30), null, 2),
                                                               (At(42), new(1, 401, 5), 2),
                                                               (At(50), null, 2)];

        Assert.Equal(expected, probes.Select(p => (p.Point.Position, p.Row, p.ReplayNodeIndex)));
    }

    [Fact]
    public void A_Call_On_No_Thread_Has_No_Probes()
    {
        var probes = GetReader([new(OtherThread, [Span(4, 5, 90)])]).GetProbes(Seek, GlobPattern.Parse(SearchPage), _ => false);

        Assert.Empty(probes);
    }

    [Fact]
    public void A_Search_Inside_A_Call_Another_Object_Claims_Is_Left_To_That_Object()
    {
        var claimed = Span(3, 35, 51);

        List<TraceThreadStack> GetStack(TracePosition position)
            => position == Seek.From.Position ? [new(Thread, [Seek])]
               : position == At(40) ? [new(Thread, [Seek, claimed, Span(2, 40, 50)])]
               : [];

        var reader = new TracePageProbeReader(GetStack,
                                              isProbe => Spans.Where(s => isProbe(s.Symbol)).Select(s => (s.Thread, s.Span)),
                                              Reads,
                                              r => Rows[r.Address],
                                              p => new TracePoint(p, 0));

        var probes = reader.GetProbes(Seek, GlobPattern.Parse(SearchPage), s => s == claimed);

        Assert.Equal([At(22), At(26), At(30)], probes.Select(p => p.Point.Position));
    }

    [Fact]
    public void A_Search_Made_On_The_Object_Itself_Gives_The_Records_That_Search_Reads()
    {
        var search = Span(2, 40, 50);

        var reader = new TracePageProbeReader(p => p == search.From.Position ? [new(Thread, [Seek, search])] : [],
                                              isProbe => Spans.Where(s => isProbe(s.Symbol)).Select(s => (s.Thread, s.Span)),
                                              Reads,
                                              r => Rows[r.Address],
                                              p => new TracePoint(p, 0));

        var probes = reader.GetProbes(search, GlobPattern.Parse(SearchPage), _ => false);

        List<(TracePosition, RowIdentifier?)> expected = [(At(42), new(1, 401, 5)), (At(50), null)];

        Assert.Equal(expected, probes.Select(p => (p.Point.Position, p.Row)));
    }

    [Fact]
    public void A_Search_Made_On_An_Object_That_Claims_It_Is_Left_To_That_Object()
    {
        var search = Span(2, 40, 50);

        List<TraceThreadStack> GetStack(TracePosition position)
            => position == Seek.From.Position ? [new(Thread, [Seek])]
               : position == search.From.Position ? [new(Thread, [Seek, search])]
               : [];

        var reader = new TracePageProbeReader(GetStack,
                                              isProbe => Spans.Where(s => isProbe(s.Symbol)).Select(s => (s.Thread, s.Span)),
                                              Reads,
                                              r => Rows[r.Address],
                                              p => new TracePoint(p, 0));

        var probes = reader.GetProbes(Seek, GlobPattern.Parse(SearchPage), s => s == search);

        Assert.Equal([At(22), At(26), At(30)], probes.Select(p => p.Point.Position));
    }

    private static TracePageProbeReader GetReader(List<TraceThreadStack> stacks)
        => new(p => p == Seek.From.Position ? stacks : [],
               isProbe => Spans.Where(s => isProbe(s.Symbol)).Select(s => (s.Thread, s.Span)),
               Reads,
               r => Rows[r.Address],
               p => new TracePoint(p, 0));

    private static TraceSpan Span(int node, ulong from, ulong to)
        => new(new TracePoint(At(from), 0), new TracePoint(At(to), 0), node, 0, default);
}
