using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Comparison;

internal sealed record MatchComparison(MatchedField Found,
                                       string Structure,
                                       int Offset,
                                       FieldStatus Status,
                                       MemoryField? Existing,
                                       string? DeclaredIn,
                                       string Note)
{
    public bool IsEmbedded => Structure != FieldInferrer.GetStructureName(Found.ClassName);
}
