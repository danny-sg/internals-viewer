using System.Globalization;
using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Compilation;

internal sealed class TraceCompilationDefinition
{
    private const string SummaryFileType = "CompilationSummary";

    private const string TextKey = "Text";

    private const string TokenKey = "Token";

    private const string TokenTypeKey = "Token Type";

    private const string TokenOffsetKey = "Token Offset";

    private const string GrammarKey = "Grammar";

    private const string BindKey = "Bind";

    private const string BindWrapperKey = "Bind Wrapper";

    private const string TreeKey = "Tree";

    private const string ReturnPoint = "Return";

    private const string CallPoint = "Call";

    public static TraceCompilationDefinition Default => DefaultLazy.Value;

    public string TextFunction { get; private set; } = string.Empty;

    public int TextDepth { get; private set; }

    public string TokenFunction { get; private set; } = string.Empty;

    public string TokenTypeFunction { get; private set; } = string.Empty;

    public string TokenOffsetFunction { get; private set; } = string.Empty;

    public int TokenOffsetSlot { get; private set; }

    public int TokenOffsetLead { get; private set; }

    public string GrammarPrefix { get; private set; } = string.Empty;

    public string GrammarSeparator { get; private set; } = string.Empty;

    public HashSet<string> BindMethods { get; } = [with(StringComparer.Ordinal)];

    public HashSet<string> BindWrappers { get; } = [with(StringComparer.Ordinal)];

    public List<TreePoint> Trees { get; } = [];

    private static Lazy<TraceCompilationDefinition> DefaultLazy { get; } = new(ReadDefault);

    internal static TraceCompilationDefinition Read(TextReader reader)
    {
        var definition = new TraceCompilationDefinition();

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            switch (columns)
            {
                case [TextKey, var function, var depth]:
                    definition.TextFunction = function;
                    definition.TextDepth = ReadNumber(line, depth);
                    break;

                case [TokenKey, var function]:
                    definition.TokenFunction = function;
                    break;

                case [TokenTypeKey, var function]:
                    definition.TokenTypeFunction = function;
                    break;

                case [TokenOffsetKey, var function, var slot, var lead]:
                    definition.TokenOffsetFunction = function;
                    definition.TokenOffsetSlot = ReadNumber(line, slot);
                    definition.TokenOffsetLead = ReadNumber(line, lead);
                    break;

                case [GrammarKey, var prefix, var separator]:
                    definition.GrammarPrefix = prefix;
                    definition.GrammarSeparator = separator;
                    break;

                case [BindKey, var method]:
                    definition.BindMethods.Add(method);
                    break;

                case [BindWrapperKey, var className]:
                    definition.BindWrappers.Add(className);
                    break;

                case [TreeKey, var name, var function, var slot, (CallPoint or ReturnPoint) and var point]:
                    definition.Trees.Add(new TreePoint(name, function, ReadNumber(line, slot), point == ReturnPoint));
                    break;

                default:
                    throw Refuse(line);
            }
        }

        return definition;
    }

    private static int ReadNumber(string line, string text)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : throw Refuse(line);

    private static InvalidDataException Refuse(string line)
        => new($"{DefinitionFile.GetFileName(SummaryFileType)} has a line it cannot read: {line}");

    private static TraceCompilationDefinition ReadDefault() => DefinitionFile.Read(SummaryFileType, Read);

    internal sealed record TreePoint(string Name, string Function, int Slot, bool IsReturn);
}
