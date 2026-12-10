using System.Collections.Concurrent;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

internal sealed class TracePageProbeReader(Func<TracePosition, IReadOnlyList<TraceThreadStack>> getStack,
                                           Func<Func<string, bool>, IEnumerable<(uint ThreadId, TraceSpan Span)>> getSpans,
                                           TracePageReadList reads,
                                           Func<TracePageRead, RowIdentifier?> getRow,
                                           Func<TracePosition, TracePoint> getPoint)
{
    private ConcurrentDictionary<string, Dictionary<uint, TraceSpan[]>> Probes { get; } = [];

    public List<TracePageProbe> GetProbes(TraceSpan owner, GlobPattern probe, Func<TraceSpan, bool> isClaimed)
    {
        if (GetThread(owner) is not { } thread
            || !Probes.GetOrAdd(probe.Text, _ => ReadProbes(probe)).TryGetValue(thread, out var spans))
        {
            return [];
        }

        var probes = new List<TracePageProbe>();

        var covered = owner.From.Position;

        var first = SortedSearch.FirstAtOrAfter(spans, owner.From.Position, static s => s.From.Position);

        for (var index = first; index < spans.Length && spans[index].From.Position < owner.To.Position; index++)
        {
            var span = spans[index];

            if (IsSame(span, owner) || span.From.Position < covered || span.To.Position > owner.To.Position)
            {
                continue;
            }

            covered = span.To.Position;

            if (!IsClaimed(thread, owner, span, isClaimed))
            {
                AddProbes(thread, span, probes);
            }
        }

        return probes;
    }

    private void AddProbes(uint thread, TraceSpan span, List<TracePageProbe> probes)
    {
        RowIdentifier? current = null;

        foreach (var read in reads.GetReads(thread, span.From.Position, span.To.Position))
        {
            if (getRow(read) is { } row && row != current)
            {
                probes.Add(new TracePageProbe(getPoint(read.Position), row, span.ReplayNodeIndex, span.CallIndex));

                current = row;
            }
        }

        if (current is not null)
        {
            probes.Add(new TracePageProbe(span.To, null, span.ReplayNodeIndex, span.CallIndex));
        }
    }

    private bool IsClaimed(uint thread, TraceSpan owner, TraceSpan span, Func<TraceSpan, bool> isClaimed)
    {
        foreach (var stack in getStack(span.From.Position))
        {
            if (stack.ThreadId != thread)
            {
                continue;
            }

            foreach (var call in stack.Calls)
            {
                if (!IsSame(call, owner) && !IsSame(call, span) && IsInside(call, owner) && IsInside(span, call) && isClaimed(call))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private uint? GetThread(TraceSpan owner)
    {
        foreach (var stack in getStack(owner.From.Position))
        {
            foreach (var call in stack.Calls)
            {
                if (IsSame(call, owner))
                {
                    return stack.ThreadId;
                }
            }
        }

        return null;
    }

    private Dictionary<uint, TraceSpan[]> ReadProbes(GlobPattern probe)
        => getSpans(s => probe.Matches(s)).GroupBy(s => s.ThreadId)
                                          .ToDictionary(g => g.Key, g => g.Select(s => s.Span).OrderBy(s => s.From.Position).ToArray());

    private static bool IsSame(TraceSpan call, TraceSpan owner)
        => call.ReplayNodeIndex == owner.ReplayNodeIndex && call.From.Position == owner.From.Position;

    private static bool IsInside(TraceSpan inner, TraceSpan outer)
        => outer.From.Position <= inner.From.Position && inner.To.Position <= outer.To.Position;
}
