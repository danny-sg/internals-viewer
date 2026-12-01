namespace InternalsViewer.Query.FullTrace.Memory.Structures.Hash;

public sealed record TraceHashItem(ulong Address, List<TraceHashEntry> Entries);
