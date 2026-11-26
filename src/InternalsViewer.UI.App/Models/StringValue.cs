namespace InternalsViewer.UI.App.Models;

public sealed record StringValue(string Text, bool IsTruncated)
{
    public const string TypeGap = "  ";

    public string? Type { get; init; }

    public override string ToString()
    {
        var text = IsTruncated ? $"{Text} (Truncated)" : Text;

        return Type is null ? text : $"{Type}{TypeGap}{text}";
    }
}
