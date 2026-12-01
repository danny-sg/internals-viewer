using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeFieldSetting
{
    public List<string> Shown { get; set; } = [];

    public List<string> Hidden { get; set; } = [];
}
