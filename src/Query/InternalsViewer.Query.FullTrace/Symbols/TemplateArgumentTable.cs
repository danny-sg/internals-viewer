using System.Text;
using InternalsViewer.Query.FullTrace.Helpers;

namespace InternalsViewer.Query.FullTrace.Symbols;

public sealed class TemplateArgumentTable
{
    private const string TemplatesFileType = "TemplateArguments";

    private const string Header = "Template|Arguments";

    private const int ColumnCount = 2;

    private const char ArgumentSeparator = ',';

    private const char TemplateStart = '<';

    private const char TemplateEnd = '>';

    private static readonly Lazy<TemplateArgumentTable> DefaultLazy = new(LoadDefault);

    private TemplateArgumentTable(Dictionary<string, TemplateArgumentRole[]> templates)
    {
        Templates = templates;
    }

    public static TemplateArgumentTable Default => DefaultLazy.Value;

    private Dictionary<string, TemplateArgumentRole[]> Templates { get; }

    public IReadOnlyList<TemplateArgumentRole>? GetRoles(string template) => Templates.GetValueOrDefault(template);

    public string Apply(string name)
    {
        var index = name.IndexOf(TemplateStart);

        if (index < 0 || Templates.Count == 0)
        {
            return name;
        }

        StringBuilder? builder = null;

        var copied = 0;

        while (index >= 0)
        {
            var end = FindEnd(name, index);

            var start = index;

            while (start > 0 && IsIdentifier(name[start - 1]))
            {
                start--;
            }

            if (end > index
                && Templates.TryGetValue(name[start..index], out var roles)
                && GetArguments(name[(index + 1)..end], roles) is { } arguments)
            {
                builder ??= new StringBuilder(name.Length);

                builder.Append(name, copied, index + 1 - copied).Append(arguments);

                copied = end;

                index = name.IndexOf(TemplateStart, end);
            }
            else
            {
                index = name.IndexOf(TemplateStart, index + 1);
            }
        }

        return builder is null ? name : builder.Append(name, copied, name.Length - copied).ToString();
    }

    public static TemplateArgumentTable Load(TextReader reader)
    {
        var templates = new Dictionary<string, TemplateArgumentRole[]>(StringComparer.Ordinal);

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line) || line == Header)
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            if (columns.Length != ColumnCount)
            {
                throw Refuse(line);
            }

            var roles = columns[1].Split(ArgumentSeparator, StringSplitOptions.TrimEntries).Select(TemplateArgumentRole.Parse).ToList();

            if (roles.Contains(null))
            {
                throw Refuse(line);
            }

            templates[columns[0]] = [.. roles.OfType<TemplateArgumentRole>()];
        }

        return new TemplateArgumentTable(templates);
    }

    private static string? GetArguments(string text, TemplateArgumentRole[] roles)
    {
        var arguments = text.Split(ArgumentSeparator);

        if (arguments.Length != roles.Length || text.Contains(TemplateStart))
        {
            return null;
        }

        for (var index = 0; index < arguments.Length; index++)
        {
            arguments[index] = roles[index].GetText(arguments[index]);
        }

        return string.Join(ArgumentSeparator, arguments);
    }

    private static int FindEnd(string name, int start)
    {
        var depth = 0;

        for (var index = start; index < name.Length; index++)
        {
            if (name[index] == TemplateStart)
            {
                depth++;
            }
            else if (name[index] == TemplateEnd && --depth == 0)
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsIdentifier(char character) => char.IsLetterOrDigit(character) || character == '_';

    private static InvalidDataException Refuse(string line)
        => new($"{DefinitionFile.GetFileName(TemplatesFileType)} has a line it cannot read: {line}");

    private static TemplateArgumentTable LoadDefault()
    {
        using var reader = DefinitionFile.Open(TemplatesFileType);

        return Load(reader);
    }
}
