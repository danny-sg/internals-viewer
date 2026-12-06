using System.Collections.Concurrent;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;

public sealed class AllocationNameMap
{
    private const string FactorySuffix = "Factory";

    private const string NewPrefix = "New";

    private const string ScopeSeparator = "::";

    private const char ClassPrefix = 'C';

    private const char TemplateStart = '<';

    private static readonly string[] Verbs = ["Create", "Initialize", "Init"];

    private static readonly string[] ManagerSuffixes = ["Manager", "Mgr"];

    internal AllocationNameMap(Func<int, FrameFunction?> getRequester,
                               Dictionary<string, string> names,
                               AllocationTypeTable types,
                               PoolBlockTable? pools = null)
    {
        GetRequester = getRequester;

        Names = names;

        Types = types;

        Pools = pools ?? PoolBlockTable.Default;
    }

    private Func<int, FrameFunction?> GetRequester { get; }

    private Dictionary<string, string> Names { get; }

    private AllocationTypeTable Types { get; }

    private PoolBlockTable Pools { get; }

    public string? GetName(int replayNodeIndex)
        => GetRequester(replayNodeIndex) is { } function
            ? Types.Get(function) ?? Pools.GetBlockType(function.Symbol) ?? Names.GetValueOrDefault(GetKey(function))
            : null;

    public static AllocationNameMap Build(MemoryHistoryStore store,
                                          TraceCallStore calls,
                                          Func<MemoryHistoryBlock, string?> getSite,
                                          AllocationTypeTable? types = null)
    {
        var requesters = new ConcurrentDictionary<int, FrameFunction?>();

        var allocations = store.Blocks.Where(b => !b.IsStack).Select(b => (GetRequester(b.ReplayNodeIndex), getSite(b)));

        return new AllocationNameMap(GetRequester, GetNames(allocations), types ?? AllocationTypeTable.Default);

        FrameFunction? GetRequester(int index) => requesters.GetOrAdd(index, i => FindRequester(calls, i));
    }

    internal static Dictionary<string, string> GetNames(IEnumerable<(FrameFunction? Requester, string? Site)> allocations)
    {
        var sites = new Dictionary<string, (FrameFunction Function, string? Site)>(StringComparer.Ordinal);

        foreach (var (requester, site) in allocations)
        {
            if (requester is null || GetVerbLength(requester.MethodName) == 0)
            {
                continue;
            }

            var key = GetKey(requester);

            sites[key] = sites.TryGetValue(key, out var previous) && previous.Site != site ? (requester, null) : (requester, site);
        }

        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, (function, site)) in sites)
        {
            if (site is not null && GetName(function) is { } name)
            {
                names[key] = name;
            }
        }

        return names;
    }

    internal static string? GetName(FrameFunction function)
    {
        if (GetTypeArgument(function.MethodName) is { } type)
        {
            return type;
        }

        var remainder = function.MethodName[GetVerbLength(function.MethodName)..];

        if (remainder.IndexOf(TemplateStart) is >= 0 and var template)
        {
            remainder = remainder[..template];
        }

        if (IsWordStart(remainder, NewPrefix))
        {
            remainder = remainder[NewPrefix.Length..];
        }

        var owner = GetOwner(function.ClassName);

        if (owner is null || owner.EndsWith(FactorySuffix, StringComparison.Ordinal))
        {
            return remainder.Length > 0 ? remainder : null;
        }

        if (remainder.Length == 0)
        {
            return owner;
        }

        return remainder.Contains(owner, StringComparison.Ordinal) ? remainder : owner + remainder;
    }

    private static string? GetOwner(string? className)
    {
        if (className is not { Length: > 0 })
        {
            return null;
        }

        var owner = className[(className.LastIndexOf(ScopeSeparator, StringComparison.Ordinal) + 1)..].TrimStart(':');

        if (owner.IndexOf(TemplateStart) is >= 0 and var template)
        {
            owner = owner[..template];
        }

        if (owner.Length > 1 && owner[0] == ClassPrefix && char.IsUpper(owner[1]))
        {
            owner = owner[1..];
        }

        foreach (var suffix in ManagerSuffixes)
        {
            if (owner.Length > suffix.Length && owner.EndsWith(suffix, StringComparison.Ordinal))
            {
                return owner[..^suffix.Length];
            }
        }

        return owner;
    }

    private static string? GetTypeArgument(string method)
    {
        var open = method.IndexOf(TemplateStart);

        if (open < 0)
        {
            return null;
        }

        var arguments = TypeNameText.SplitArguments(method[(open + 1)..TypeNameText.GetClose(method, open)]);

        return arguments is [var argument] && IsTypeName(argument) ? argument : null;
    }

    private static bool IsTypeName(string text)
        => text.Length > 0 && (char.IsLetter(text[0]) || text[0] == '_') && text.All(c => char.IsLetterOrDigit(c) || c == '_');

    private static int GetVerbLength(string method)
        => Verbs.FirstOrDefault(v => IsWordStart(method, v) || method == v)?.Length ?? 0;

    private static bool IsWordStart(string text, string word)
        => text.Length > word.Length
           && text.StartsWith(word, StringComparison.Ordinal)
           && (char.IsUpper(text[word.Length]) || text[word.Length] == TemplateStart);

    private static string GetKey(FrameFunction function) => $"{function.ClassName}{ScopeSeparator}{function.MethodName}";

    private static FrameFunction? FindRequester(TraceCallStore calls, int replayNodeIndex)
        => calls.GetNode(replayNodeIndex)?.GetAncestors()
                .FirstOrDefault(n => !AllocationFunction.IsAllocatorFrame(n.Frame))?.Frame?.Function;
}
