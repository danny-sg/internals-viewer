namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed class ExpressionProgram(string owner, IReadOnlyList<ExpressionInstruction> instructions)
{
    private const char LineEnd = '\n';

    public string Owner { get; } = owner;

    public IReadOnlyList<ExpressionInstruction> Instructions { get; } = instructions;

    public string Signature => field ??= $"{Owner}{LineEnd}{string.Join(LineEnd, Instructions.Select(i => i.Signature))}";

    public string HandlerText => field ??= string.Join(LineEnd, Instructions.Select(i => i.HandlerText));
}
