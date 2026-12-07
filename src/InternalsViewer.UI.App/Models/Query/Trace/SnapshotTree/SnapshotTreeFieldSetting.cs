using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

public sealed class SnapshotTreeFieldSetting
{
    public List<string> Shown { get; set; } = [];

    public List<string> Hidden { get; set; } = [];
}
