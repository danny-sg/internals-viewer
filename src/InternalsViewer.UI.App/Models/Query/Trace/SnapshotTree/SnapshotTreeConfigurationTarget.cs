using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

public sealed record SnapshotTreeConfigurationTarget(string Title,
                                                     string? Field,
                                                     List<string> FieldClasses,
                                                     List<string> NodeClasses)
{
    public List<string> Placement { get; init; } = [];
}
