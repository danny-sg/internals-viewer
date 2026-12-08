namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal readonly record struct FieldAccess(int Offset, int Length, bool IsExact, string Function)
{
    public bool Covers(int offset, int length)
        => IsExact
            ? Offset < offset + length && offset < Offset + Length
            : IsWithin(Offset, offset, length) || IsWithin(Offset + Length - 1, offset, length);

    public bool Spans(int offset, int length) => Offset <= offset && offset + length <= Offset + Length;

    private static bool IsWithin(int position, int offset, int length) => position >= offset && position < offset + length;
}
