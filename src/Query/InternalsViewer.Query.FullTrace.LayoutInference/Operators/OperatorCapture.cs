namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal sealed record OperatorCapture(string Layout, string Patterns, IReadOnlyList<OperatorObject> Objects);
