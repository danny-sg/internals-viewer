using System.Globalization;
using System.Text;
using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal static class OperatorFile
{
    private const string Extension = ".operators.psv";

    private const string NewLine = "\r\n";

    private const string Header = "# The operator objects read from this trace. Delete the file to read the trace again" + NewLine;

    private const string FormatKey = "Format";

    private const string FormatVersion = "1";

    private const string LayoutKey = "Layout";

    private const string OperatorKey = "Operators";

    private const string ObjectKey = "Object";

    private const char SlotSeparator = ',';

    private const char PartSeparator = ':';

    private const int ObjectColumnCount = 4;

    private const int SlotPartCount = 3;

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static OperatorCapture? Read(string probePath, string tracePath, string patterns)
    {
        var path = GetPath(probePath);

        if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < File.GetLastWriteTimeUtc(tracePath))
        {
            return null;
        }

        string? format = null;

        string? layout = null;

        string? operators = null;

        var objects = new List<OperatorObject>();

        foreach (var line in File.ReadLines(path))
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            switch (columns[0])
            {
                case FormatKey when columns.Length == 2:
                    format = columns[1];
                    break;

                case LayoutKey when columns.Length == 2:
                    layout = columns[1];
                    break;

                case OperatorKey when columns.Length == 2:
                    operators = columns[1];
                    break;

                case ObjectKey when columns.Length == ObjectColumnCount && ReadObject(columns) is { } item:
                    objects.Add(item);
                    break;

                default:
                    return null;
            }
        }

        return format == FormatVersion && layout is not null && operators == patterns
            ? new OperatorCapture(layout, operators, objects)
            : null;
    }

    public static void Write(string tracePath, OperatorCapture capture)
    {
        var text = new StringBuilder(Header);

        text.Append($"{FormatKey}|{FormatVersion}{NewLine}");

        text.Append($"{LayoutKey}|{capture.Layout}{NewLine}");

        text.Append($"{OperatorKey}|{capture.Patterns}{NewLine}");

        foreach (var item in capture.Objects)
        {
            var slots = item.Slots.Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Offset}:{s.Length}:{s.Value}"));

            var size = item.Size.ToString(CultureInfo.InvariantCulture);

            text.Append($"{ObjectKey}|{item.ClassName}|{size}|{string.Join(SlotSeparator, slots)}{NewLine}");
        }

        File.WriteAllText(GetPath(tracePath), text.ToString(), TextEncoding);
    }

    private static string GetPath(string tracePath) => Path.ChangeExtension(tracePath, null) + Extension;

    private static OperatorObject? ReadObject(string[] columns)
    {
        if (!int.TryParse(columns[2], CultureInfo.InvariantCulture, out var size))
        {
            return null;
        }

        var slots = new List<OperatorSlot>();

        foreach (var text in columns[3].Split(SlotSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = text.Split(PartSeparator);

            if (parts.Length != SlotPartCount
                || !int.TryParse(parts[0], CultureInfo.InvariantCulture, out var offset)
                || !int.TryParse(parts[1], CultureInfo.InvariantCulture, out var length)
                || !long.TryParse(parts[2], CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            slots.Add(new OperatorSlot(offset, length, value));
        }

        return new OperatorObject(columns[1], size, slots);
    }
}
