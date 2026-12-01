using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.Plans.Operators;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.Timeline;

public static class HashTablePartLabel
{
    public static string GetGroupName(int slot, bool isWorktable)
    {
        if (isWorktable)
        {
            return "Worktable Group";
        }

        return slot % TraceHashTableLayout.GroupsPerSide == 0 ? "Partition Group" : "Rebuild Group";
    }

    public static string GetSideName(int slot) => slot / TraceHashTableLayout.GroupsPerSide == 0 ? InputLabel.Build : InputLabel.Probe;

    public static string GetText(TraceHashPart part) => part.Type switch
    {
        TraceHashPartType.Group => part.Type.GetDescription(),
        TraceHashPartType.Partition => $"Partition {part.Partition}",
        _ => $"Partition {part.Partition} {part.Type.GetDescription()}"
    };
}
