namespace InternalsViewer.Query.FullTrace.LayoutInference.Inference;

internal sealed record InferredBase(string ClassName, string BaseName, IReadOnlyList<string> Ancestors, int InstanceCount);
