namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionParameter(string Name, int Length, bool IsOperand)
{
    public string Reader => Length switch
    {
        sizeof(byte) => "byte",
        sizeof(short) => "short",
        sizeof(int) => "int",
        _ => "long"
    };
}
