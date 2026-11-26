namespace InternalsViewer.UI.App.Models;

public sealed record ChangedText(string Text, TextChange Change)
{
    public override string ToString() => Text;
}
