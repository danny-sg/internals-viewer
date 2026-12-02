using InternalsViewer.Query.FullTrace.Replay.Native;

namespace InternalsViewer.Query.FullTrace.Calls.Tree;

/// <summary>
/// Builds a call tree from a list of time travel call nodes and modules
/// </summary>
/// <remarks>
/// Additionally returns a map from the original native call node index to the corresponding call stack node in the tree
/// </remarks>
internal static class CallTreeBuilder
{
    public static (CallTree Tree, TraceNodeMap Nodes) Build(IReadOnlyList<CallNode> calls, IReadOnlyList<TraceModule> modules)
    {
        var replayed = new CallTree();

        var ordered = modules.OrderBy(m => m.StartAddress).ToArray();

        ulong[] starts = [.. ordered.Select(m => m.StartAddress)];

        var nodes = new CallTreeNode[calls.Count];

        for (var i = 0; i < calls.Count; i++)
        {
            var call = calls[i];

            var parent = call.ParentIndex < 0 ? replayed.Root : nodes[call.ParentIndex];

            nodes[i] = replayed.AddCall(parent, CreateFrame(ordered, starts, call), (long)call.CallCount);
        }

        var projected = new Dictionary<CallTreeNode, CallTreeNode>(nodes.Length, ReferenceEqualityComparer.Instance);

        var callTree = replayed.Project(onProjected: (original, node) => projected[original] = node);

        return (callTree, TraceNodeMap.Build(calls, [.. nodes.Select(n => projected.GetValueOrDefault(n))]));
    }

    private static CallTreeFrame CreateFrame(TraceModule[] modules, ulong[] starts, CallNode call)
    {
        var module = FindModule(modules, starts, call.FunctionAddress);

        if (module is null)
        {
            return new CallTreeFrame
            {
                Module = new FrameModule($"Unknown@0x{call.FunctionAddress:X}"),
                Address = call.FunctionAddress,
                InstanceAddress = call.InstanceAddress
            };
        }

        return module.GetFrame(call.FunctionAddress, call.InstanceAddress);
    }

    /// <summary>
    /// Find a module from an address in a list of modules + start addresses
    /// </summary>
    private static TraceModule? FindModule(TraceModule[] modules, ulong[] starts, ulong address)
    {
        var index = Array.BinarySearch(starts, address);

        index = index >= 0 ? index : ~index - 1;

        return index >= 0 && address < modules[index].StartAddress + modules[index].Size ? modules[index] : null;
    }
}
