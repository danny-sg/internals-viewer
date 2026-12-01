using System.Globalization;
using System.Text;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Mcp.Documents;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.Events;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;

namespace InternalsViewer.Mcp.Formatting;

public static class Format
{
    public static string Milliseconds(long? microseconds)
        => microseconds is { } value ? (value / 1000d).ToString("F3", CultureInfo.InvariantCulture) : string.Empty;

    public static string Relative(long? timeUs, long cropStartUs)
        => timeUs is { } value ? ((value - cropStartUs) / 1000d).ToString("+0.000;-0.000", CultureInfo.InvariantCulture) : string.Empty;

    public static string Bytes(long? value) => value is { } bytes ? Bytes((double)bytes) : string.Empty;

    public static string Bytes(long value) => Bytes((double)value);

    public static string Bytes(ulong value) => Bytes((double)value);

    public static string Bytes(double value)
    {
        string[] units = ["B", "KB", "MB", "GB"];

        var unit = 0;

        while (Math.Abs(value) >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;

            unit++;
        }

        return unit == 0
            ? $"{value.ToString("F0", CultureInfo.InvariantCulture)} B"
            : $"{value.ToString("F1", CultureInfo.InvariantCulture)} {units[unit]}";
    }

    public static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    public static string Number(ulong value) => value.ToString("N0", CultureInfo.InvariantCulture);

    public static string Hex(ulong value) => $"0x{value:X}";

    public static string Position(TracePosition position) => position.ToString();

    public static string Position(TracePoint point) => point.Position.ToString();

    public static string Truncate(string? text, int width)
    {
        if (string.IsNullOrEmpty(text) || width <= 0)
        {
            return string.Empty;
        }

        return text.Length <= width ? text : text[..width];
    }

    public static string CompactPages(IEnumerable<PageAddress> pages)
    {
        var parts = new List<string>();

        (short File, int First, int Last)? run = null;

        foreach (var page in pages.Distinct().OrderBy(p => p.FileId).ThenBy(p => p.PageId))
        {
            if (run is { } current && current.File == page.FileId && current.Last == page.PageId - 1)
            {
                run = (current.File, current.First, page.PageId);

                continue;
            }

            if (run is { } finished)
            {
                parts.Add(Run(finished));
            }

            run = (page.FileId, page.PageId, page.PageId);
        }

        if (run is { } last)
        {
            parts.Add(Run(last));
        }

        return string.Join(", ", parts);

        static string Run((short File, int First, int Last) run)
            => run.First == run.Last ? $"{run.File}:{run.First}" : $"{run.File}:{run.First}-{run.Last} ({run.Last - run.First + 1})";
    }

    public static string EventType(EngineEvent engineEvent) => engineEvent.GetType().Name;

    public static string EventSummary(EngineEvent engineEvent)
    {
        var description = engineEvent.Description;

        var name = engineEvent.Name;

        if (description.Length > 0 && name.Length > 0 && description != name)
        {
            return description.Contains(name, StringComparison.Ordinal) ? description : $"{name}: {description}";
        }

        return description.Length > 0 ? description : name.Length > 0 ? name : EventType(engineEvent);
    }

    public static string EventLine(DocumentContext context, EngineEvent engineEvent, long cropStartUs)
        => $"[{context.Events.GetId(engineEvent)}] {Relative(engineEvent.TimeUs, cropStartUs)} " +
           $"{EventType(engineEvent)} {EventSummary(engineEvent)}";

    public static string NodeLine(DocumentContext context, CallTreeNode node)
    {
        var parts = new List<string> { $"[{context.Nodes.GetId(node)}] {context.GetFunctionName(node)}" };

        if (node.CallCount > 0)
        {
            parts.Add($"calls={Number(node.CallCount)}");
        }

        if (node.AllocatedBytes > 0)
        {
            parts.Add($"alloc={Bytes(node.AllocatedBytes)}/{Number(node.AllocationCount)}");
        }

        if (node.Locators is { } locators)
        {
            if (locators.PageCount > 0)
            {
                parts.Add($"pages={locators.PageCount}");
            }

            if (locators.RowCount > 0)
            {
                parts.Add($"rows={locators.RowCount}");
            }

            if (locators.ObjectCount > 0)
            {
                parts.Add($"objects={locators.ObjectCount}");
            }
        }

        return string.Join("  ", parts);
    }

    public static string CallPath(DocumentContext context, CallTreeNode node, int depth, bool includeSelf = false)
    {
        var ancestors = node.GetAncestors().Skip(includeSelf ? 0 : 1).ToList();

        var shown = ancestors.Take(depth).Select(context.GetFunctionName);

        var more = ancestors.Count > depth ? $" (+{ancestors.Count - depth} more)" : string.Empty;

        return string.Join(" < ", shown) + more;
    }

    public static string Register(int register) => register switch
    {
        0 => "RCX",
        1 => "RDX",
        2 => "R8",
        3 => "R9",
        16 => "RAX",
        >= 4 and <= 7 => $"Arg{register + 1}",
        _ => $"slot {register}"
    };

    public static string Locator(Locator locator) => $"{Register(locator.ArgumentSlot)} {LocatorValue(locator)}";

    public static string LocatorValue(Locator locator)
        => locator.ValueType switch
        {
            LocatorValueType.Page => $"page ({locator.Page.FileId}:{locator.Page.PageId})",
            LocatorValueType.Row => $"row ({locator.Page.FileId}:{locator.Page.PageId}:{locator.Slot})",
            LocatorValueType.ColumnStoreObject => $"columnstore {locator}",
            LocatorValueType.Text or LocatorValueType.WideText or LocatorValueType.Bindings => $"{locator.ValueType} {locator}",
            _ => $"{locator.ValueType} {Hex(locator.Value)}{(locator.Detail != 0 ? $" detail {Hex(locator.Detail)}" : string.Empty)}"
        };

    public static IEnumerable<string> Arguments(ArgumentLayout layout, TraceArgumentCall call)
    {
        var number = 0;

        foreach (var slot in layout.Slots.Where(TraceArgumentCall.IsCaptured))
        {
            var label = slot.Type == "this" ? "this"
                        : slot.Name == ArgumentLayout.ReturnBuffer ? "return buffer"
                        : $"arg {++number}";

            yield return ArgumentLine(label, slot.Type, slot.Name, call.GetValue(slot), call.GetLocator(slot.Index));
        }

        if (layout.ReturnType is { } returnType && returnType != "void" && TraceArgumentCall.IsReturnCaptured(returnType))
        {
            yield return ArgumentLine("return",
                                      returnType,
                                      string.Empty,
                                      call.Returned ? call.ReturnValue : null,
                                      call.GetLocator(ArgumentLayout.ReturnArgumentSlot));
        }
    }

    private static string ArgumentLine(string label, string type, string name, ulong? value, Locator? locator)
    {
        var text = value is null
            ? "not captured"
            : locator is { ValueType: not LocatorValueType.Referenced } found
                ? $"{Hex(value.Value)} {LocatorValue(found)}"
                : ArgumentValue.Decode(type, value.Value) is { } decoded && decoded != Hex(value.Value)
                    ? $"{Hex(value.Value)} ({decoded})"
                    : Hex(value.Value);

        var declared = name.Length > 0 ? $"{type} {name}" : type;

        return $"{label}: {declared} = {text}";
    }

    public static string More(int total, int shown, string hint)
        => total > shown ? $"(+{total - shown} more; {hint})" : string.Empty;

    public static string WithNote(string text, string? note) => note is null ? text : $"{text}{Environment.NewLine}{note}";

    public static string IndicatorResult(McpIndicatorResult result)
    {
        var isWalkthrough = result.Steps > 1;

        var isLast = result.Step >= result.Steps - 1;

        return result.Reason switch
        {
            McpIndicatorClose.Next when isWalkthrough => $"The user went through all {result.Steps} steps.",
            McpIndicatorClose.Next => "The user pressed Next. Go on to the next step.",
            McpIndicatorClose.Stopped when isWalkthrough && isLast =>
                $"The user reached the last of the {result.Steps} steps and closed it. The walkthrough is done.",
            McpIndicatorClose.Stopped when isWalkthrough =>
                $"The user closed the walkthrough at step {result.Step + 1} of {result.Steps}. Stop here unless they ask for more.",
            McpIndicatorClose.Stopped => "The user closed it. Stop the walkthrough here unless they ask for more.",
            McpIndicatorClose.Replaced => "A newer indicator replaced it.",
            McpIndicatorClose.Cleared => "It was cleared.",
            _ => "The view closed or the run changed, so it is gone."
        };
    }

    public static void AppendIfNotEmpty(this StringBuilder builder, string text)
    {
        if (text.Length > 0)
        {
            builder.AppendLine(text);
        }
    }
}
