using System.Collections.Concurrent;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed class TraceTreeCallMap(Func<string, List<string>> getMethods,
                                     Func<string, List<string>> getParameters,
                                     Func<string, List<TraceTreeCall>> readCalls,
                                     Func<TracePosition, List<TraceTreeStackCall>> readStack,
                                     Func<TracePosition, TracePosition, Func<string, bool>, List<List<TraceTreeStackCall>>> readNested,
                                     Func<Func<string, bool>, List<TraceTreeStackCall>> readClassCalls)
{
    public static TraceTreeCallMap Empty { get; } = new(_ => [], _ => [], _ => [], _ => [], (_, _, _) => [], _ => []);

    private ConcurrentDictionary<string, List<string>> Methods { get; } = [];

    private ConcurrentDictionary<string, List<string>> Parameters { get; } = [];

    private ConcurrentDictionary<string, Dictionary<ulong, TraceTreeCall[]>> Calls { get; } = [];

    private ConcurrentDictionary<string, TraceTreeStackCall[]> ClassCalls { get; } = [];

    private StackCache? Stack { get; set; }

    public List<string> GetMethods(string className) => Methods.GetOrAdd(className, getMethods);

    public List<string> GetParameters(string function) => Parameters.GetOrAdd(function, getParameters);

    public TraceTreeCall[] GetCalls(ulong owner, string function)
        => Calls.GetOrAdd(function, ReadCalls).GetValueOrDefault(owner, []);

    public List<TraceTreeStackCall> GetStack(TracePosition at)
    {
        if (Stack is { } cached && cached.Position == at)
        {
            return cached.Calls;
        }

        var calls = readStack(at);

        Stack = new StackCache(at, calls);

        return calls;
    }

    public List<List<TraceTreeStackCall>> GetNestedCalls(TracePosition from, TracePosition to, Func<string, bool> isClass)
        => readNested(from, to, isClass);

    public TraceTreeStackCall[] GetClassCalls(string className, Func<string, bool> isClass)
        => ClassCalls.GetOrAdd(className, _ => [.. readClassCalls(isClass).OrderBy(c => c.Span.From.Position)]);

    private Dictionary<ulong, TraceTreeCall[]> ReadCalls(string function)
        => readCalls(function).GroupBy(c => c.Owner).ToDictionary(g => g.Key, g => g.OrderBy(c => c.From.Position).ToArray());

    private sealed record StackCache(TracePosition Position, List<TraceTreeStackCall> Calls);
}
