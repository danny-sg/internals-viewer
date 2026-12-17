using System.Collections.Generic;
using Windows.UI;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeCurrentCall(string Name, Color? Colour)
{
    public List<string> Chains { get; init; } = [];

    public string? Return { get; init; }
}
