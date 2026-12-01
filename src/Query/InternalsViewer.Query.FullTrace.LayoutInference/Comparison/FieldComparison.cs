using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Comparison;

internal sealed record FieldComparison(string ClassName,
                                       int Offset,
                                       FieldStatus Status,
                                       MemoryField? Existing,
                                       string? DeclaredIn,
                                       InferredField? Inferred,
                                       string Note);
