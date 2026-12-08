using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

public sealed record TraceCompileProperty(string Name,
                                          string Value,
                                          bool IsData = false,
                                          bool IsHeld = false,
                                          bool IsValue = false,
                                          ulong? Address = null,
                                          bool IsId = false,
                                          int Index = -1,
                                          PageAddress? Page = null)
{
    public int MaximumLength { get; init; }

    public bool IsMember { get; init; }

    public TraceCompileWatch? Watch { get; init; }
}
