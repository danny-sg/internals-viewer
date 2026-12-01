using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models;

public sealed record ActionText(string Text, List<ActionLink> Actions)
{
    public string? Label { get; init; }

    public override string ToString() => Label is null ? Text : $"{Text}  {Label}";
}
