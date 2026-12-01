namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

public sealed record MemoryFieldLocation(string Path, int Offset, MemoryField Field);
