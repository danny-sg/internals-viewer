using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Iterators;

public static class IteratorLayout
{
    private const int PointerSize = sizeof(ulong);

    private const int MaximumInputs = 64;

    private const string IteratorClass = "CQScanNew";

    private const string RowsetClass = "CQScanRowsetNew";

    private const string PlanObjectClass = "CXte";

    public static bool IsRowset(EngineLayout layout, string? className) => layout.IsClass(className, RowsetClass);

    public static string GetLayoutType(EngineLayout layout, string? className, IteratorTargetType type)
    {
        var root = type == IteratorTargetType.PlanObject ? PlanObjectClass : IteratorClass;

        return type != IteratorTargetType.ProfilingIterator && layout.IsClass(className, root) ? className! : root;
    }

    public static List<MemoryField> GetDerivedFields(EngineLayout layout, string? className)
    {
        if (!layout.IsClass(className, IteratorClass))
        {
            return [];
        }

        var shared = layout.GetFields(IteratorClass);

        return [.. layout.GetFields(className).Where(f => !shared.Contains(f))];
    }

    public static List<ulong> GetInputs(ITraceMemoryReader memory, ulong iterator, IReadOnlyDictionary<ulong, IteratorTarget> targets)
    {
        var found = new List<ulong>();

        if (!memory.TryRead(iterator + (ulong)memory.Layout.Iterator.InputsField.Offset, out ulong inputs) || inputs == 0)
        {
            return found;
        }

        for (var index = 0; index < MaximumInputs; index++)
        {
            if (!memory.TryRead(inputs + (ulong)(index * PointerSize), out ulong input) || !targets.ContainsKey(input))
            {
                break;
            }

            found.Add(input);
        }

        return found;
    }

    public static ulong GetExecutionContext(ITraceMemoryReader memory, ulong iterator)
        => memory.TryRead(iterator + (ulong)memory.Layout.Iterator.ExecutionContextField.Offset, out ulong context) ? context : 0;

    public static ulong GetPlanObject(ITraceMemoryReader memory, ulong iterator)
        => memory.TryRead(iterator + (ulong)memory.Layout.Iterator.PlanObjectField.Offset, out ulong planObject) ? planObject : 0;
}
