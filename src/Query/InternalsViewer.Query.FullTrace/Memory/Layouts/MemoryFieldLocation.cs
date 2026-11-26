namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public sealed record MemoryFieldLocation(string Path, int Offset, MemoryField Field);
