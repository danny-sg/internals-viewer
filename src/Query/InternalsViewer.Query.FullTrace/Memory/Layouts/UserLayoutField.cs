namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public sealed record UserLayoutField(string Type, string Name, int Offset, int Length, string Kind, int Count = 1);
