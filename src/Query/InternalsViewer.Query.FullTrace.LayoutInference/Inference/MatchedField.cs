using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Inference;

internal sealed record MatchedField(string ClassName,
                                    int Offset,
                                    int Size,
                                    KnownValueType ValueType,
                                    string Name,
                                    InferenceConfidence Confidence,
                                    int InstanceCount,
                                    IReadOnlyList<string> Values,
                                    IReadOnlyList<string> Sources,
                                    IReadOnlyList<string> Writers,
                                    string Evidence,
                                    string? DeclaredIn,
                                    string? Format = null)
{
    private const string PageFormat = "{4:ushort}:{0:uint}";

    private const string DoubleFormat = "{0:double}";

    public string LayoutFieldType => Format ?? ValueType switch
    {
        KnownValueType.Page => PageFormat,
        KnownValueType.Double => DoubleFormat,
        KnownValueType.Text => "Text",
        _ => "Number"
    };
}
