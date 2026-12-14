using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeFieldChoice(string Name, bool IsShown, bool IsDefault)
{
    public Action? Toggle { get; init; }

    public Action<bool>? SetSessionVisible { get; init; }

    public List<QueryTreeFieldChoice> Choices { get; init; } = [];

    public bool IsGroupStart { get; init; }
}
