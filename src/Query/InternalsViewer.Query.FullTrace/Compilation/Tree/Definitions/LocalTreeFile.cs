using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

public static class LocalTreeFile
{
    public const string RemoveKey = "Remove";

    private const string LineBreak = "\r\n";

    public static string FileName { get; }
        = DefinitionFile.GetLocalFileName(TraceCompileDefinition.FileName[..^DefinitionFile.Extension.Length]);

    public static List<string> Lines { get; private set; } = [];

    public static string GetPath(string folder) => Path.Combine(folder, FileName);

    public static List<string> Load(string folder)
    {
        var path = GetPath(folder);

        if (!File.Exists(path))
        {
            Lines = [];

            TraceCompileDefinition.SetLocal([]);

            return [];
        }

        var lines = DefinitionReader.GetLines(path, File.ReadAllText(path));

        Lines = [.. lines.Select(l => l.Text).Where(t => t.Length > 0)];

        try
        {
            TraceCompileDefinition.SetLocal(lines);

            return [];
        }
        catch (DefinitionFileException exception)
        {
            TraceCompileDefinition.SetLocal([]);

            return [exception.Message];
        }
    }

    public static List<string> Save(string folder, List<string> lines)
    {
        Directory.CreateDirectory(folder);

        File.WriteAllText(GetPath(folder), string.Join(LineBreak, lines) + LineBreak);

        return Load(folder);
    }

    public static List<string> Clear(string folder) => Save(folder, [DefinitionFile.GetVersionLine(DefinitionFile.AllVersions)]);

    public static string? GetError(List<string> lines)
    {
        try
        {
            TraceCompileDefinition.ReadLocal(DefinitionReader.GetLines(FileName, string.Join(LineBreak, lines)));

            return null;
        }
        catch (DefinitionFileException exception)
        {
            return exception.Message;
        }
    }

    public static string Merge(string definition, string local)
        => string.Join(LineBreak,
                       Merge(DefinitionReader.GetLines(string.Empty, definition), DefinitionReader.GetLines(FileName, local))
                           .Select(l => l.Text));

    public static bool IsRule(string line) => !DefinitionFile.IsSkipped(line) && !DefinitionFile.IsVersion(line);

    internal static List<DefinitionLine> Merge(List<DefinitionLine> definition, List<DefinitionLine> local)
    {
        var lines = new List<DefinitionLine>(definition);

        foreach (var line in local.Where(l => IsRule(l.Text)))
        {
            Merge(lines, line);
        }

        return lines;
    }

    internal static bool IsRemove(string line) => line.StartsWith($"{RemoveKey}{DefinitionFile.Separator}", StringComparison.Ordinal);

    internal static string GetTarget(string line) => IsRemove(line) ? line[(RemoveKey.Length + 1)..] : line;

    internal static string GetRemoveLine(string key) => $"{RemoveKey}{DefinitionFile.Separator}{key}";

    private static void Merge(List<DefinitionLine> lines, DefinitionLine line)
    {
        var target = GetTarget(line.Text);

        if (target.Length == 0)
        {
            throw line.GetException(new InvalidDataException("The line names no definition line"));
        }

        var key = TraceCompileDefinition.GetKey(target);

        var index = lines.FindIndex(l => IsRule(l.Text) && TraceCompileDefinition.GetKey(l.Text) == key);

        if (IsRemove(line.Text))
        {
            if (index < 0)
            {
                throw line.GetException(new InvalidDataException($"{key} is not in the definition file"));
            }

            lines.RemoveAll(l => IsRule(l.Text) && TraceCompileDefinition.GetKey(l.Text) == key);

            return;
        }

        if (index >= 0)
        {
            lines[index] = line;

            return;
        }

        lines.Insert(GetInsertIndex(lines, target.Split(DefinitionFile.Separator)), line);
    }

    private static int GetInsertIndex(List<DefinitionLine> lines, string[] columns)
    {
        var owner = string.Join(DefinitionFile.Separator, columns.Take(2));

        var same = lines.FindLastIndex(l => IsRule(l.Text) && GetOwner(l.Text) == owner);

        if (same < 0)
        {
            same = lines.FindLastIndex(l => IsRule(l.Text) && l.Text.Split(DefinitionFile.Separator)[0] == columns[0]);
        }

        if (same < 0)
        {
            same = lines.FindLastIndex(l => IsRule(l.Text));
        }

        return same + 1;
    }

    private static string GetOwner(string line) => string.Join(DefinitionFile.Separator, line.Split(DefinitionFile.Separator).Take(2));
}
