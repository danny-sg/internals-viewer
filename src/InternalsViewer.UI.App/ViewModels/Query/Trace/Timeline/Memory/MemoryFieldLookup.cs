using System.Collections.Generic;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Helpers.Trace;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

internal sealed class MemoryFieldLookup(EngineLayout layout, string? type)
{
    private Dictionary<int, MemoryFieldLocation?> Found { get; } = [];

    public MemoryFieldLocation? Find(int offset)
    {
        if (type is null)
        {
            return null;
        }

        if (!Found.TryGetValue(offset, out var location))
        {
            location = layout.FindField(type, offset);

            Found[offset] = location;
        }

        return location;
    }

    public string? GetLabel(int offset)
        => Find(offset) is { } location ? TextLabel.GetOffsetText(location.Path, offset - location.Offset) : null;
}
