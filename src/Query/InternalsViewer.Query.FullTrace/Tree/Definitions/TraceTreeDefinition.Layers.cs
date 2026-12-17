using System.Globalization;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

internal sealed partial class TraceTreeDefinition
{
    private const int SingleKeyColumnCount = 1;

    private const int FieldKeyColumnCount = 3;

    private static List<DefinitionLine> LocalLines { get; set; } = [];

    private static List<DefinitionLine> UserLines { get; set; } = [];

    internal static void SetLocal(List<DefinitionLine> lines) => SetLayers(lines, UserLines);

    internal static void SetUserLines(List<DefinitionLine> lines) => SetLayers(LocalLines, lines);

    internal static TraceTreeDefinition Read(List<DefinitionLine> local, List<DefinitionLine> user)
    {
        using var main = DefinitionFile.Open(TreeFileType);

        using var reader = new DefinitionReader(main.Path, [.. LocalTreeFile.Merge(main.Lines, local), .. user]);

        return DefinitionFile.Read(() => Read(reader), reader);
    }

    internal static List<DefinitionLine> ReadMainLines()
    {
        using var main = DefinitionFile.Open(TreeFileType);

        return main.Lines;
    }

    internal static TraceTreeDefinition ReadLocal(List<DefinitionLine> local) => Read(local, UserLines);

    internal static string GetKey(string line) => GetKey(line.Split(DefinitionFile.Separator));

    internal static string GetKey(string[] columns)
    {
        var count = columns[0] switch
        {
            StagesKey or LinkDepthKey or BindingKey => SingleKeyColumnCount,
            FieldKey or RoleKey or LocalKey or CallKey or ParameterKey or KeyValueKey => FieldKeyColumnCount,
            ShowKey or RootKey or UsedKey or HideKey or ValueKey or ReferenceKey or JumpKey or MatchKey or NoResultKey or FillKey
                or FillWriterKey or InsideFillKey or NoFillKey or NameKey or ArgumentsKey or SectionKey or PathKey
                or WriterRoleKey => columns.Length,
            _ => KeyColumnCount
        };

        return string.Join(DefinitionFile.Separator, columns.Take(count));
    }

    internal static string GetFieldLine(string className, string field, IEnumerable<string> rules)
        => string.Join(DefinitionFile.Separator, FieldKey, className, field, string.Join(PartSeparator, rules));

    internal static string GetFieldKey(string className, string field)
        => string.Join(DefinitionFile.Separator, FieldKey, className, field);

    internal static string[] SplitRules(string rules)
        => rules.Split(PartSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    internal static string GetPositionRule(TraceTreeNodePosition position) => $"{PositionKey}{RuleValueSeparator}{position}";

    internal static TraceTreeNodePosition? GetPosition(string rule)
        => rule.Split(RuleValueSeparator, StringSplitOptions.TrimEntries) is [PositionKey, var side]
           && TryReadFlag(side, out TraceTreeNodePosition position)
            ? position
            : null;

    internal static string GetOrdinalRule(int ordinal) => $"{OrdinalKey}{RuleValueSeparator}{ordinal}";

    internal static int? ReadOrdinal(string rule)
        => rule.Split(RuleValueSeparator, StringSplitOptions.TrimEntries) is [OrdinalKey, var number]
           && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal)
            ? ordinal
            : null;

    internal static TraceTreeFieldDisplayType? ReadDisplayType(string rule)
        => rule.Split(RuleValueSeparator, StringSplitOptions.TrimEntries) switch
        {
            [ValueKey, _] => TraceTreeFieldDisplayType.Value,
            [var word] when TryReadFlag(word, out TraceTreeFieldDisplayType displayType) => displayType,
            _ => null
        };

    internal static TraceTreeFieldDirection? ReadFieldDirection(string rule)
        => TryReadFlag(rule.Trim(), out TraceTreeFieldDirection direction) ? direction : null;

    private static void SetLayers(List<DefinitionLine> local, List<DefinitionLine> user)
    {
        var definition = local.Count == 0 && user.Count == 0 ? null : Read(local, user);

        LocalLines = local;

        UserLines = user;

        SetUser(definition);
    }
}
