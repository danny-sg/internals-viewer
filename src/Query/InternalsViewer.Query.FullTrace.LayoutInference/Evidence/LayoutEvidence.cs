using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class LayoutEvidence(EngineLayout layout)
{
    public EngineLayout Layout { get; } = layout;

    public List<string> Traces { get; } = [];

    public SortedDictionary<string, ClassEvidence> Classes { get; } = new(StringComparer.Ordinal);

    public ClassEvidence GetClass(string className)
    {
        if (!Classes.TryGetValue(className, out var item))
        {
            item = new ClassEvidence(className);

            Classes[className] = item;
        }

        return item;
    }
}
