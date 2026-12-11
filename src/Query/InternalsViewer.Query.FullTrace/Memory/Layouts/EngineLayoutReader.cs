using System.Globalization;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

internal static class EngineLayoutReader
{
    internal const string VersionKey = "Version";

    internal const string HeaderLine = "Type|Name|Offset|Length|Field Type|Count|Writers";

    internal const string PointerFieldType = "Pointer";

    internal const string PointerArrayFieldType = "Pointer[]";

    internal const string NumberFieldType = "Number";

    internal const string HexFieldType = "Hex";

    internal const string FunctionFieldType = "Function";

    internal const string TextFieldType = "Text";

    internal const string LiteralFieldType = "Literal";

    internal const string HexPrefix = "0x";

    internal const char Separator = '|';

    internal const char TargetPrefix = '*';

    internal const string ArrayPrefix = "**";

    internal const char ArrayStart = '[';

    internal const char ArrayEnd = ']';

    internal const char ListStart = '(';

    internal const char ListEnd = ')';

    internal const string RepeatedCount = "[]";

    internal const int FieldColumnCount = 7;

    private const string LayoutFileType = "Layout";

    private const string BaseKey = "Base";

    private const string SizeKey = "Size";

    internal const string ValueKey = "Value";

    internal const string WhenKey = "When";

    private const string HeaderKey = "Type";

    private const string Wildcard = "*";

    private const char WriterSeparator = ',';

    private const char RangeSeparator = '-';

    private const char VersionSeparator = '.';

    private const int KeyColumnCount = 3;

    private const int ValueColumnCount = 4;

    private const int WhenColumnCount = 4;

    private const int VersionPartCount = 4;

    public static IReadOnlyList<EngineLayout> ReadAll()
    {
        var layouts = new List<EngineLayout>();

        foreach (var (name, file) in DefinitionFile.OpenAll(LayoutFileType))
        {
            using (file)
            {
                using var reader = PreviewLayoutFile.Apply(name, file);

                layouts.Add(DefinitionFile.Read(() => Read(name, reader), reader));
            }
        }

        return [.. layouts.OrderBy(l => l.MinimumVersion)];
    }

    public static EngineLayout Read(string name, TextReader reader)
    {
        (Version Minimum, Version Maximum)? range = null;

        var structures = new Dictionary<string, MemoryStructure>();

        var conditions = new List<(string ClassName, string Field, string Condition)>();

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

                case WhenKey:
                    conditions.Add((ReadKey(name, columns, WhenColumnCount), columns[2], columns[3]));
                    break;

                default:
                    var (field, count) = ReadField(name, columns);

                    GetStructure(structures, columns[0]).Add(field, count);

                    break;
            }
        }

        foreach (var (className, field, condition) in conditions)
        {
            if (!structures.TryGetValue(className, out var structure) || !structure.SetCondition(field, condition))
            {
                throw new InvalidDataException($"{name} has a {WhenKey} line for a field or condition {className} does not declare");
            }
        }

        foreach (var structure in structures.Values)
        {
            if (structure.Fields.FirstOrDefault(f => f.Structure is { } embedded && !structures.ContainsKey(embedded)) is { } unknown)
            {
                throw new InvalidDataException($"{name} has an unknown field type {unknown.Structure} on {structure.Name} {unknown.Name}");
            }

            if (structure.Fields.FirstOrDefault(f => f.Target is { } target && !structures.ContainsKey(target)) is { } missing)
            {
                throw new InvalidDataException($"{name} has an unknown target {missing.Target} on {structure.Name} {missing.Name}");
            }

            if (structure.Fields.FirstOrDefault(f => f.IsObjectArray && structures[f.Target!].Size <= 0) is { } unsized)
            {
                throw new InvalidDataException($"{name} has no {SizeKey} line for {unsized.Target} on {structure.Name} {unsized.Name}");
            }

            if (structure.Fields.FirstOrDefault(f => f.NextField is { } next && !HasField(structures, f.Target!, next)) is { } unlinked)
            {
                throw new InvalidDataException($"{name} has a list of {unlinked.Target} on {structure.Name} {unlinked.Name} whose next "
                                               + $"field {unlinked.NextField} {unlinked.Target} does not declare");
            }
        }

        return range is { } versions
            ? new EngineLayout(name, versions.Minimum, versions.Maximum, structures)
            : throw new InvalidDataException($"{name} has no {VersionKey} line");
    }

    private static bool HasField(Dictionary<string, MemoryStructure> structures, string type, string fieldName)
    {
        for (var current = type; current is not null && structures.TryGetValue(current, out var structure); current = structure.Base)
        {
            if (structure.Fields.Any(f => f.Name == fieldName))
            {
                return true;
            }
        }

        return false;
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

    internal static bool IsFieldLine(string[] columns)
        => columns[0] is not (VersionKey or HeaderKey or BaseKey or SizeKey or ValueKey or WhenKey);

    internal static string GetRangeText(EngineLayout layout)
        => $"{GetVersionText(layout.MinimumVersion)}{RangeSeparator}{GetVersionText(layout.MaximumVersion)}";

    internal static string GetFieldType(MemoryField field)
        => field.Target is { } target
            ? field.IsArray
                ? $"{ArrayPrefix}{target}{ArrayStart}{field.CountField}{ArrayEnd}"
                : field.IsObjectArray
                    ? $"{TargetPrefix}{target}{ArrayStart}{field.CountField}{ArrayEnd}"
                    : field.NextField is { } next
                        ? $"{TargetPrefix}{target}{ListStart}{next}{ListEnd}"
                        : $"{TargetPrefix}{target}"
            : field.Format is { } format
                ? format.Text
                : field.Decoder is MemoryFieldDecoder.Bitmap
                ? $"{MemoryFieldDecoder.Bitmap}{ArrayStart}{field.CountField}{ArrayEnd}"
                : field.Decoder is { } decoder
                ? decoder.ToString()
                : field.IsPointerArray
                ? PointerArrayFieldType
                : field.IsFunction
                    ? FunctionFieldType
                    : field.IsText
                        ? TextFieldType
                        : field.IsLiteral
                        ? LiteralFieldType
                        : field.IsHex
                        ? HexFieldType
                        : field.IsNumber
                            ? NumberFieldType
                            : field.Structure ?? PointerFieldType;

    private static (string Target, string NextField)? ReadList(string fieldType)
    {
        var start = fieldType.IndexOf(ListStart);

        return fieldType.Length > 1 && fieldType[0] == TargetPrefix && start > 1 && fieldType[^1] == ListEnd && start < fieldType.Length - 2
            ? (fieldType[1..start], fieldType[(start + 1)..^1])
            : null;
    }

    private static (string Target, string? CountField, bool IsPointers)? ReadArray(string name, string fieldType)
    {
        var isPointers = fieldType.StartsWith(ArrayPrefix, StringComparison.Ordinal);

        if (!isPointers && (fieldType.Length < 2 || fieldType[0] != TargetPrefix || fieldType[^1] != ArrayEnd))
        {
            return null;
        }

        var prefix = isPointers ? ArrayPrefix.Length : 1;

        var start = fieldType.IndexOf(ArrayStart);

        if (start <= prefix || fieldType[^1] != ArrayEnd)
        {
            throw new InvalidDataException($"{name} has an array field type that is not **Type[Count Field] or "
                                           + $"*Type[Count Field]: {fieldType}");
        }

        var count = fieldType[(start + 1)..^1];

        return (fieldType[prefix..start], count.Length == 0 ? null : count, isPointers);
    }

    internal static (MemoryField Field, int Count) ReadField(string name, string[] columns)
    {
        if (columns.Length != FieldColumnCount)
        {
            throw new InvalidDataException($"{name} has a line with {columns.Length} columns: {string.Join(Separator, columns)}");
        }

        var fieldType = columns[4];

        var bitmapCount = ReadBitmapCount(fieldType);

        MemoryFieldDecoder? decoder = bitmapCount is not null
            ? MemoryFieldDecoder.Bitmap
            : Enum.TryParse<MemoryFieldDecoder>(fieldType, out var found) && found != MemoryFieldDecoder.Bitmap
                ? found
                : null;

        var array = ReadArray(name, fieldType);

        var list = ReadList(fieldType);

        var format = MemoryFieldFormat.IsFormat(fieldType) ? MemoryFieldFormat.Parse(fieldType) : null;

        var target = array?.Target ?? list?.Target ?? (fieldType.Length > 1 && fieldType[0] == TargetPrefix ? fieldType[1..] : null);

        var field = new MemoryField(columns[1], ReadNumber(columns[2]), ReadNumber(columns[3]), fieldType == HexFieldType)
        {
            IsArray = array is { IsPointers: true },
            IsObjectArray = array is { IsPointers: false },
            NextField = list?.NextField,
            IsPointerArray = fieldType == PointerArrayFieldType,
            CountField = array?.CountField ?? bitmapCount,
            Writers = columns[6].Length == 0 ? [] : columns[6].Split(WriterSeparator),
            IsNumber = fieldType is NumberFieldType or HexFieldType || decoder is not null || format is not null,
            Format = format,
            Decoder = decoder,
            Target = target,
            IsFunction = fieldType == FunctionFieldType,
            IsText = fieldType == TextFieldType,
            IsLiteral = fieldType == LiteralFieldType,
            IsRepeated = columns[5] == RepeatedCount,
            Structure = fieldType is PointerFieldType or PointerArrayFieldType or FunctionFieldType or NumberFieldType or HexFieldType
                                  or TextFieldType or LiteralFieldType
                        || decoder is not null
                        || target is not null
                        || format is not null
                ? null
                : fieldType
        };

        return (field, columns[5].Length == 0 || field.IsRepeated ? 1 : ReadNumber(columns[5]));
    }

    private static string? ReadBitmapCount(string fieldType)
    {
        var prefix = $"{MemoryFieldDecoder.Bitmap}{ArrayStart}";

        return fieldType.StartsWith(prefix, StringComparison.Ordinal) && fieldType.Length > prefix.Length + 1 && fieldType[^1] == ArrayEnd
            ? fieldType[prefix.Length..^1]
            : null;
    }

    internal static int ReadNumber(string text)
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
