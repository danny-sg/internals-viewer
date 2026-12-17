using System.Collections.Generic;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

public sealed record SnapshotTreeConfigurationTarget(string Title,
                                                     string? Field,
                                                     List<string> FieldClasses,
                                                     List<string> NodeClasses)
{
    public List<string> Placement { get; init; } = [];

    public TraceTreeFieldDisplayType? DisplayType { get; init; }

    public List<TraceTreeFieldDisplayType> DisplayTypes { get; init; } = [];
}
