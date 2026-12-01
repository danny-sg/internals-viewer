namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public sealed record UserLayoutField(string Type, string Name, int Offset, int Length, string FieldType, int Count = 1);
