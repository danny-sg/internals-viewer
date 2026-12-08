using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

public sealed class SnapshotTreeTab(List<long> roots, bool isContainer, string name)
{
    public List<long> Roots { get; } = roots;

    public bool IsContainer { get; } = isContainer;

    public string Name { get; } = name;
}
