using System.Text;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.FullTrace.Helpers;

namespace InternalsViewer.Query.FullTrace.Symbols;

public sealed class TemplateArgumentTable
{
    private const string TemplatesKind = "TemplateArguments";

    private const string Header = "Template|Arguments";

    private const string TypeRole = "Type";

    private const string KeepRole = "-";

    private const int ColumnCount = 2;

    private const char ArgumentSeparator = ',';

    private const char TemplateStart = '<';

    private const char TemplateEnd = '>';

    private static readonly Lazy<TemplateArgumentTable> DefaultLazy = new(LoadDefault);

    private TemplateArgumentTable(Dictionary<string, bool[]> templates)
    {
        Templates = templates;
    }

    public static TemplateArgumentTable Default => DefaultLazy.Value;

    private Dictionary<string, bool[]> Templates { get; }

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
                && Templates.TryGetValue(name[start..index], out var types)
                && GetArguments(name[(index + 1)..end], types) is { } arguments)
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
        var templates = new Dictionary<string, bool[]>(StringComparer.Ordinal);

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

            var roles = columns[1].Split(ArgumentSeparator, StringSplitOptions.TrimEntries);

            if (roles.Any(r => r is not (TypeRole or KeepRole)))
            {
                throw Refuse(line);
            }

            templates[columns[0]] = [.. roles.Select(r => r == TypeRole)];
        }

        return new TemplateArgumentTable(templates);
    }

    private static string? GetArguments(string text, bool[] types)
    {
        var arguments = text.Split(ArgumentSeparator);

        if (arguments.Length != types.Length || text.Contains(TemplateStart))
        {
            return null;
        }

        for (var index = 0; index < arguments.Length; index++)
        {
            if (types[index]
                && byte.TryParse(arguments[index], out var type)
                && SqlTypeHelpers.TryGetSqlType(type, out var sqlType))
            {
                arguments[index] = $"{sqlType}";
            }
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
        => new($"{DefinitionFile.GetFileName(TemplatesKind)} has a line it cannot read: {line}");

    private static TemplateArgumentTable LoadDefault()
    {
        using var reader = DefinitionFile.Open(TemplatesKind);

        return Load(reader);
    }
}
