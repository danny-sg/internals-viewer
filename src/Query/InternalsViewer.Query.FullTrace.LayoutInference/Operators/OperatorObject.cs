namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal sealed record OperatorObject(string ClassName, int Size, IReadOnlyList<OperatorSlot> Slots);
