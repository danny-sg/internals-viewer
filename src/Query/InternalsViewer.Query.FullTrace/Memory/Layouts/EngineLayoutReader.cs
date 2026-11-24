using System.Globalization;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

internal static class EngineLayoutReader
{
    internal const string VersionKey = "Version";

    internal const string HeaderLine = "Type|Name|Offset|Length|Kind|Count|Writers";

    internal const string PointerKind = "Pointer";

    internal const string NumberKind = "Number";

    internal const string HexKind = "Hex";

    internal const string FunctionKind = "Function";

    internal const string TextKind = "Text";

    internal const string LiteralKind = "Literal";

    internal const string HexPrefix = "0x";

    internal const char Separator = '|';

    internal const char TargetPrefix = '*';

    internal const string ArrayPrefix = "**";

    internal const char ArrayStart = '[';

    internal const char ArrayEnd = ']';

    internal const int FieldColumnCount = 7;

    private const string LayoutKind = "Layout";

    private const string BaseKey = "Base";

    private const string SizeKey = "Size";

    private const string ValueKey = "Value";

    private const string HeaderKey = "Type";

    private const string Wildcard = "*";

    private const char WriterSeparator = ',';

    private const char RangeSeparator = '-';

    private const char VersionSeparator = '.';

    private const int KeyColumnCount = 3;

    private const int ValueColumnCount = 4;

    private const int VersionPartCount = 4;

    public static IReadOnlyList<EngineLayout> ReadAll()
    {
        var layouts = new List<EngineLayout>();

        foreach (var (name, reader) in DefinitionFile.OpenAll(LayoutKind))
        {
            using (reader)
            {
                layouts.Add(Read(name, reader));
            }
        }

        return [.. layouts.OrderBy(l => l.MinimumVersion)];
    }

    public static EngineLayout Read(string name, TextReader reader)
    {
        (Version Minimum, Version Maximum)? range = null;

        var structures = new Dictionary<string, MemoryStructure>();

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var columns = line.Split(Separator);

            switch (columns[0])
            {
                case VersionKey:
                    range = ReadRange(name, columns[1]);
                    break;

                case HeaderKey:
                    break;

                case BaseKey:
                    GetStructure(structures, ReadKey(name, columns, KeyColumnCount)).Base = columns[2];

                    GetStructure(structures, columns[2]);
                    break;

                case SizeKey:
                    GetStructure(structures, ReadKey(name, columns, KeyColumnCount)).Size = ReadNumber(columns[2]);
                    break;

                case ValueKey:
                    GetStructure(structures, ReadKey(name, columns, ValueColumnCount)).AddValue(columns[2], ReadNumber(columns[3]));
                    break;

                default:
                    var (field, count) = ReadField(name, columns);

                    GetStructure(structures, columns[0]).Add(field, count);

                    break;
            }
        }

        foreach (var structure in structures.Values)
        {
            if (structure.Fields.FirstOrDefault(f => f.Structure is { } embedded && !structures.ContainsKey(embedded)) is { } unknown)
            {
                throw new InvalidDataException($"{name} has an unknown kind {unknown.Structure} on {structure.Name} {unknown.Name}");
            }

            if (structure.Fields.FirstOrDefault(f => f.Target is { } target && !structures.ContainsKey(target)) is { } missing)
            {
                throw new InvalidDataException($"{name} has an unknown target {missing.Target} on {structure.Name} {missing.Name}");
            }

            if (structure.Fields.FirstOrDefault(f => f.IsObjectArray && structures[f.Target!].Size <= 0) is { } unsized)
            {
                throw new InvalidDataException($"{name} has no {SizeKey} line for {unsized.Target} on {structure.Name} {unsized.Name}");
            }
        }

        return range is { } versions
            ? new EngineLayout(name, versions.Minimum, versions.Maximum, structures)
            : throw new InvalidDataException($"{name} has no {VersionKey} line");
    }

    private static MemoryStructure GetStructure(Dictionary<string, MemoryStructure> structures, string type)
    {
        if (!structures.TryGetValue(type, out var structure))
        {
            structure = new MemoryStructure(type);

            structures[type] = structure;
        }

        return structure;
    }

    private static string ReadKey(string name, string[] columns, int columnCount)
        => columns.Length == columnCount
            ? columns[1]
            : throw new InvalidDataException($"{name} has a {columns[0]} line with {columns.Length} columns");

    internal static bool IsFieldLine(string[] columns) => columns[0] is not (VersionKey or HeaderKey or BaseKey or SizeKey or ValueKey);

    internal static string GetRangeText(EngineLayout layout)
        => $"{GetVersionText(layout.MinimumVersion)}{RangeSeparator}{GetVersionText(layout.MaximumVersion)}";

    internal static string GetKind(MemoryField field)
        => field.Target is { } target
            ? field.IsArray
                ? $"{ArrayPrefix}{target}{ArrayStart}{field.CountField}{ArrayEnd}"
                : field.IsObjectArray
                    ? $"{TargetPrefix}{target}{ArrayStart}{field.CountField}{ArrayEnd}"
                    : $"{TargetPrefix}{target}"
            : field.Format is { } format
                ? format.Text
                : field.Decoder is { } decoder
                ? decoder.ToString()
                : field.IsFunction
                    ? FunctionKind
                    : field.IsText
                        ? TextKind
                        : field.IsLiteral
                        ? LiteralKind
                        : field.IsHex
                        ? HexKind
                        : field.IsNumber
                            ? NumberKind
                            : field.Structure ?? PointerKind;

    private static (string Target, string? CountField, bool IsPointers)? ReadArray(string name, string kind)
    {
        var isPointers = kind.StartsWith(ArrayPrefix, StringComparison.Ordinal);

        if (!isPointers && (kind.Length < 2 || kind[0] != TargetPrefix || kind[^1] != ArrayEnd))
        {
            return null;
        }

        var prefix = isPointers ? ArrayPrefix.Length : 1;

        var start = kind.IndexOf(ArrayStart);

        if (start <= prefix || kind[^1] != ArrayEnd)
        {
            throw new InvalidDataException($"{name} has an array kind that is not **Type[Count Field] or *Type[Count Field]: {kind}");
        }

        var count = kind[(start + 1)..^1];

        return (kind[prefix..start], count.Length == 0 ? null : count, isPointers);
    }

    internal static (MemoryField Field, int Count) ReadField(string name, string[] columns)
    {
        if (columns.Length != FieldColumnCount)
        {
            throw new InvalidDataException($"{name} has a line with {columns.Length} columns: {string.Join(Separator, columns)}");
        }

        var kind = columns[4];

        MemoryFieldDecoder? decoder = Enum.TryParse<MemoryFieldDecoder>(kind, out var found) ? found : null;

        var array = ReadArray(name, kind);

        var format = MemoryFieldFormat.IsFormat(kind) ? MemoryFieldFormat.Parse(kind) : null;

        var target = array?.Target ?? (kind.Length > 1 && kind[0] == TargetPrefix ? kind[1..] : null);

        var field = new MemoryField(columns[1], ReadNumber(columns[2]), ReadNumber(columns[3]), kind == HexKind)
        {
            IsArray = array is { IsPointers: true },
            IsObjectArray = array is { IsPointers: false },
            CountField = array?.CountField,
            Writers = columns[6].Length == 0 ? [] : columns[6].Split(WriterSeparator),
            IsNumber = kind is NumberKind or HexKind || decoder is not null || format is not null,
            Format = format,
            Decoder = decoder,
            Target = target,
            IsFunction = kind == FunctionKind,
            IsText = kind == TextKind,
            IsLiteral = kind == LiteralKind,
            Structure = kind is PointerKind or FunctionKind or NumberKind or HexKind or TextKind or LiteralKind
                        || decoder is not null
                        || target is not null
                        || format is not null
                ? null
                : kind
        };

        return (field, columns[5].Length == 0 ? 1 : ReadNumber(columns[5]));
    }

    private static int ReadNumber(string text)
        => text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase)
            ? int.Parse(text[HexPrefix.Length..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : int.Parse(text, CultureInfo.InvariantCulture);

    private static (Version Minimum, Version Maximum) ReadRange(string name, string text)
    {
        var bounds = text.Split(RangeSeparator);

        return bounds.Length == 2
            ? (ReadVersion(bounds[0], 0), ReadVersion(bounds[1], int.MaxValue))
            : throw new InvalidDataException($"{name} has a version range that is not From-To: {text}");
    }

    private static string GetVersionText(Version version)
        => string.Join(VersionSeparator,
                       new[] { version.Major, version.Minor, version.Build, version.Revision }
                           .Select(p => p == int.MaxValue ? Wildcard : p.ToString(CultureInfo.InvariantCulture)));

    private static Version ReadVersion(string text, int wildcard)
    {
        var parts = text.Split(VersionSeparator);

        var numbers = new int[VersionPartCount];

        for (var index = 0; index < VersionPartCount; index++)
        {
            numbers[index] = index < parts.Length && parts[index] != Wildcard
                ? int.Parse(parts[index], CultureInfo.InvariantCulture)
                : wildcard;
        }

        return new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
    }
}
