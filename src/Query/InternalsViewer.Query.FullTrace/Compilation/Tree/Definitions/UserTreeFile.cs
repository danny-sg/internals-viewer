using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

public static class UserTreeFile
{
    private const string LineBreak = "\r\n";

    public static bool HasEmbeds => Lines.Any(TraceCompileDefinition.IsEmbedLine);

    private static HashSet<string> Lines { get; set; } = [];

    public static string GetPath(string folder) => Path.Combine(folder, TraceCompileDefinition.FileName);

    public static string GetEmbedLine(string className, string field) => TraceCompileDefinition.GetEmbedLine(className, field);

    public static bool Contains(string line) => Lines.Contains(line);

    public static List<string> Load(string folder)
    {
        var path = GetPath(folder);

        if (!File.Exists(path))
        {
            Apply([], []);

            return [];
        }

        var text = File.ReadAllText(path);

        try
        {
            Apply(DefinitionReader.GetLines(path, text), GetRuleLines(text));

            return [];
        }
        catch (DefinitionFileException exception)
        {
            Apply([], []);

            return [exception.Message];
        }
    }

    public static List<string> Add(string folder, string line)
    {
        var lines = ReadLines(folder);

        if (!lines.Exists(l => l.Trim() == line))
        {
            lines.Add(line);
        }

        return Save(folder, lines);
    }

    public static List<string> Remove(string folder, string line)
    {
        var lines = ReadLines(folder);

        lines.RemoveAll(l => l.Trim() == line);

        return Save(folder, lines);
    }

    public static List<string> RemoveEmbeds(string folder)
    {
        var lines = ReadLines(folder);

        lines.RemoveAll(l => TraceCompileDefinition.IsEmbedLine(l.Trim()));

        return Save(folder, lines);
    }

    private static List<string> ReadLines(string folder)
    {
        var path = GetPath(folder);

        return File.Exists(path) ? [.. File.ReadAllLines(path)] : [DefinitionFile.GetVersionLine(DefinitionFile.AllVersions)];
    }

    private static List<string> Save(string folder, List<string> lines)
    {
        Directory.CreateDirectory(folder);

        File.WriteAllText(GetPath(folder), string.Join(LineBreak, lines) + LineBreak);

        return Load(folder);
    }

    private static void Apply(List<DefinitionLine> definitionLines, HashSet<string> lines)
    {
        TraceCompileDefinition.SetUserLines(definitionLines);

        Lines = lines;
    }

    private static HashSet<string> GetRuleLines(string text)
        => [.. text.ReplaceLineEndings(LineBreak)
                   .Split(LineBreak)
                   .Select(l => l.Trim())
                   .Where(l => !DefinitionFile.IsSkipped(l) && !DefinitionFile.IsVersion(l))];
}
