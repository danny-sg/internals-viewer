using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Calls;

namespace InternalsViewer.Query.FullTrace.Arguments;

/// <summary>
/// Maps HoBt accessor addresses to HoBt Ids over their lifetimes
/// </summary>
public sealed class HoBtAccessMap
{
    private const string ClassName = "HoBtAccess";

    private const string InitMethod = "Init";

    private const string DestructorMethod = "~HoBtAccess";

    private const int ObjectSlot = 0;

    private const int HoBtIdSlot = 2;

    private const int PackedShift = 16;

    private const int FullHoBtIdShift = 48;

    private HoBtAccessMap(Dictionary<ulong, Lifetime[]> lifetimes)
    {
        Lifetimes = lifetimes;
    }

    public static HoBtAccessMap Empty { get; } = new([]);

    public int Count => Lifetimes.Count;

    private Dictionary<ulong, Lifetime[]> Lifetimes { get; }

    public static HoBtAccessMap Build(TraceCallStore callStore, CallTree tree)
    {
        var destroyed = GetCalls(callStore, tree, DestructorMethod).ToLookup(c => c.GetSlot(ObjectSlot), c => c.FromPosition);

        var lifetimes = new Dictionary<ulong, Lifetime[]>();

        foreach (var calls in GetCalls(callStore, tree, InitMethod).GroupBy(c => c.GetSlot(ObjectSlot)))
        {
            var ends = destroyed[calls.Key].Order().ToArray();

            lifetimes[calls.Key] = [.. calls.Where(c => c.GetSlot(HoBtIdSlot) != 0)
                                            .GroupBy(c => c.FromPosition.Sequence)
                                            .Select(g => (Start: g.Min(c => c.FromPosition), Values: g.Select(c => c.GetSlot(HoBtIdSlot))))
                                            .OrderBy(g => g.Start)
                                            .Select(g => new Lifetime(g.Start,
                                                                      ends.FirstOrDefault(e => e >= g.Start, TracePosition.Unknown),
                                                                      GetHoBtId([.. g.Values.Distinct()])))];
        }

        return new HoBtAccessMap(lifetimes);
    }

    internal ulong? GetHoBtId(ulong address, TracePosition position)
    {
        if (!Lifetimes.TryGetValue(address, out var lifetimes))
        {
            return null;
        }

        for (var index = lifetimes.Length - 1; index >= 0; index--)
        {
            if (lifetimes[index].FromPosition <= position)
            {
                return position <= lifetimes[index].ToPosition ? lifetimes[index].HoBtId : null;
            }
        }

        return null;
    }

    internal ulong? GetHoBtId(ulong address)
        => Lifetimes.TryGetValue(address, out var lifetimes) && lifetimes.Length > 0 && lifetimes.All(l => l.HoBtId == lifetimes[0].HoBtId)
            ? lifetimes[0].HoBtId
            : null;

    private static ulong GetHoBtId(ulong[] values)
    {
        foreach (var value in values)
        {
            if (values.Contains(value >> PackedShift))
            {
                return value;
            }
        }

        return values[0] >> FullHoBtIdShift == 0 ? values[0] << PackedShift : values[0];
    }

    private static IEnumerable<TraceArgumentCall> GetCalls(TraceCallStore callStore, CallTree tree, string method)
    {
        var functions = tree.GetNodes()
                            .Where(n => n.Frame?.Function is { ClassName: ClassName } resolved && resolved.MethodName == method)
                            .Select(n => (n.Frame!.Address, n.Frame.InstanceAddress))
                            .Distinct();

        foreach (var (functionAddress, instanceAddress) in functions)
        {
            if (callStore.GetCallList(functionAddress, instanceAddress) is not { } calls)
            {
                continue;
            }

            foreach (var call in calls)
            {
                yield return call;
            }
        }
    }

    private readonly record struct Lifetime(TracePosition FromPosition, TracePosition ToPosition, ulong HoBtId);
}
