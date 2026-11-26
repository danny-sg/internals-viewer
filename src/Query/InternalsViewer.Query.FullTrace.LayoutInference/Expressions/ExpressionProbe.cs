namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionProbe(string Name, string Family, string Values, string Variant, string SqlText)
{
    public string Source => Values.Length == 0 ? Family : $"{Family} ({Values})";
}
