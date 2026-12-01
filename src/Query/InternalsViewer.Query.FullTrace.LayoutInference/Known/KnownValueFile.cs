using System.Text;
using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Known;

internal static class KnownValueFile
{
    private const string Extension = ".known.psv";

    private const string NewLine = "\r\n";

    private const string Header = "# Values a probe put in its trace, which the layout inference tool looks for in engine objects" + NewLine
                                  + "# Name|Value|Class Pattern|Source" + NewLine;

    private const int ColumnCount = 4;

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static string GetPath(string tracePath) => Path.ChangeExtension(tracePath, null) + Extension;

    public static List<KnownValue> Read(string tracePath)
    {
        var path = GetPath(tracePath);

        if (!File.Exists(path))
        {
            return [];
        }

        var values = new List<KnownValue>();

        foreach (var line in File.ReadLines(path))
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            var classPattern = columns.Length == ColumnCount && columns[2].Length > 0 ? columns[2] : null;

            if (columns.Length != ColumnCount || KnownValue.Parse(columns[0], columns[1], classPattern, columns[3]) is not { } value)
            {
                throw new InvalidDataException($"Unreadable known value in {path}: {line}");
            }

            values.Add(value);
        }

        return values;
    }

    public static string Write(string tracePath, IEnumerable<KnownValue> values)
    {
        var path = GetPath(tracePath);

        var text = new StringBuilder(Header);

        foreach (var value in values)
        {
            text.Append($"{value.Name}|{value.Value}|{value.ClassPattern}|{value.Source}{NewLine}");
        }

        File.WriteAllText(path, text.ToString(), TextEncoding);

        return path;
    }
}
