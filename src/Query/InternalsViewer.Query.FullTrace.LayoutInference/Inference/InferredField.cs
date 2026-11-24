using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Inference;

internal sealed record InferredField(string ClassName,
                                     int Offset,
                                     ValueKind Kind,
                                     string? Target,
                                     string Name,
                                     InferenceConfidence Confidence,
                                     int InstanceCount,
                                     IReadOnlyList<string> Writers,
                                     string Evidence,
                                     string? Interface = null,
                                     string? DeclaredIn = null)
{
    public string LayoutKind => Kind switch
    {
        ValueKind.Object when Target is not null => $"*{Target}",
        ValueKind.Embedded when Target is not null => Target,
        ValueKind.List when Target is not null => $"**{Target}[]",
        ValueKind.Text => "Text",
        ValueKind.VirtualTable or ValueKind.Code => "Function",
        ValueKind.Number => "Number",
        _ => "Pointer"
    };
}
