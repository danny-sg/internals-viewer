using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Inference;

internal sealed record InferredField(string ClassName,
                                     int Offset,
                                     ObservedValueType ValueType,
                                     string? Target,
                                     string Name,
                                     InferenceConfidence Confidence,
                                     int InstanceCount,
                                     IReadOnlyList<string> Writers,
                                     string Evidence,
                                     string? Interface = null,
                                     string? DeclaredIn = null)
{
    public string LayoutFieldType => ValueType switch
    {
        ObservedValueType.Object when Target is not null => $"*{Target}",
        ObservedValueType.Embedded when Target is not null => Target,
        ObservedValueType.List when Target is not null => $"**{Target}[]",
        ObservedValueType.Text => "Text",
        ObservedValueType.VirtualTable or ObservedValueType.Code => "Function",
        ObservedValueType.Number => "Number",
        _ => "Pointer"
    };
}
