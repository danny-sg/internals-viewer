namespace InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

public readonly record struct ExpressionStackDepth(int Before, int After)
{
    public static ExpressionStackDepth Unknown { get; } = new(-1, -1);

    public bool IsKnown => After >= 0;

    public int SlotCount => Math.Max(Before, After);
}
