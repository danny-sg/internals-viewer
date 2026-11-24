using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Comparison;

internal sealed record BaseComparison(string ClassName, string BaseName, string? LayoutBase, FieldStatus Status, int InstanceCount);
