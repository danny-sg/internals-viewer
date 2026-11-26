namespace InternalsViewer.UI.App.Models;

public readonly record struct TextChange(int Start, int Length)
{
    public int End => Start + Length;

    public static TextChange GetHexBytes(int prefix, int size, int offset, int length)
        => new(prefix + (size - offset - length) * 2, length * 2);
}
