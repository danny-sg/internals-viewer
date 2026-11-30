namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public interface IMemoryNameLookup
{
    string? GetHoBtName(ulong hobtId);

    string? GetObjectName(int objectId);
}
