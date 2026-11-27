namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal sealed record OperatorClassFinding(string Source, string ClassName, IReadOnlyList<string> Variants);
