using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Tree.Templates.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Templates;

public static class TraceTreeTemplateFile
{
    private const string TemplateFileType = "TreeTemplates";

    private const string TemplateKey = "Template";

    private const string LineBreak = "\r\n";

    public static string FileName { get; } = DefinitionFile.GetFileName(TemplateFileType);

    private static Dictionary<string, TraceTreeTemplateRuleType> RuleTypes { get; }
        = Enum.GetValues<TraceTreeTemplateRuleType>().ToDictionary(t => t.GetDescription());

    public static string GetPath(string folder) => Path.Combine(folder, FileName);

    public static List<TraceTreeTemplate> ReadShipped() => Read(FileName, DefinitionFile.ReadText(FileName));

    public static List<TraceTreeTemplate> ReadUser(string folder)
    {
        var path = GetPath(folder);

        return File.Exists(path) ? Read(path, File.ReadAllText(path), isUser: true) : [];
    }

    public static List<TraceTreeTemplate> Read(string path, string text, bool isUser = false)
    {
        var templates = new List<TraceTreeTemplate>();

        foreach (var line in DefinitionReader.GetLines(path, text))
        {
            if (DefinitionFile.IsSkipped(line.Text) || DefinitionFile.IsVersion(line.Text))
            {
                continue;
            }

            var columns = line.Text.Split(DefinitionFile.Separator);

            if (columns is [TemplateKey, { Length: > 0 } name])
            {
                templates.Add(new TraceTreeTemplate(name, []) { IsUser = isUser });

                continue;
            }

            if (templates.Count == 0 || ReadRule(columns) is not { } rule)
            {
                throw line.GetException(new InvalidDataException($"{Path.GetFileName(path)} has a line it cannot read: {line.Text}"));
            }

            templates[^1].Rules.Add(rule);
        }

        return templates;
    }

    public static TraceTreeTemplateRule? ReadRule(string line) => ReadRule(line.Split(DefinitionFile.Separator));

    public static void Save(string folder, TraceTreeTemplate template)
    {
        var templates = ReadUser(folder);

        templates.RemoveAll(t => string.Equals(t.Name, template.Name, StringComparison.OrdinalIgnoreCase));

        templates.Add(template);

        Directory.CreateDirectory(folder);

        File.WriteAllText(GetPath(folder), GetText(templates));
    }

    internal static string GetText(List<TraceTreeTemplate> templates)
    {
        List<string> lines = [DefinitionFile.GetVersionLine(DefinitionFile.AllVersions)];

        foreach (var template in templates)
        {
            lines.Add(string.Empty);

            lines.Add($"{TemplateKey}{DefinitionFile.Separator}{template.Name}");

            lines.AddRange(template.Rules.Select(r => r.Line));
        }

        return string.Join(LineBreak, lines) + LineBreak;
    }

    private static TraceTreeTemplateRule? ReadRule(string[] columns)
    {
        if (!RuleTypes.TryGetValue(columns[0], out var ruleType))
        {
            return null;
        }

        var hasField = ruleType is TraceTreeTemplateRuleType.Show or TraceTreeTemplateRuleType.Hide;

        return columns.Length == (hasField ? 3 : 2) && columns[1].Length > 0 && (!hasField || columns[2].Length > 0)
            ? new TraceTreeTemplateRule(ruleType, GlobPattern.Parse(columns[1]), hasField ? columns[2] : string.Empty)
            : null;
    }
}
