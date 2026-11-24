using System.Globalization;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public static class UserLayoutFile
{
    public const string PointerKind = EngineLayoutReader.PointerKind;

    public const string NumberKind = EngineLayoutReader.NumberKind;

    private const string LineBreak = "\r\n";

    private const int TypeColumn = 0;

    private const int OffsetColumn = 2;

    public static IReadOnlyList<string> Kinds { get; } =
    [
        EngineLayoutReader.PointerKind,
        EngineLayoutReader.NumberKind,
        EngineLayoutReader.HexKind,
        EngineLayoutReader.FunctionKind,
        EngineLayoutReader.LiteralKind,
        .. Enum.GetNames<MemoryFieldDecoder>()
    ];

    public static string GetPath(string folder, EngineLayout layout) => Path.Combine(folder, layout.Name + DefinitionFile.Extension);

    public static string GetKind(MemoryField field) => EngineLayoutReader.GetKind(field);

    public static string GetTargetKind(string structure) => $"{EngineLayoutReader.TargetPrefix}{structure}";

    public static List<string> Load(string folder) => Load(folder, EngineLayout.All);

    public static void Save(string folder, EngineLayout layout, UserLayoutField field)
    {
        var path = GetPath(folder, layout);

        var lines = File.Exists(path)
            ? File.ReadAllLines(path).ToList()
            : [$"{EngineLayoutReader.VersionKey}{EngineLayoutReader.Separator}{EngineLayoutReader.GetRangeText(layout)}",
               EngineLayoutReader.HeaderLine];

        var line = GetLine(field);

        var index = lines.FindIndex(l => IsSameField(l, field));

        if (index >= 0)
        {
            lines[index] = line;
        }
        else
        {
            lines.Add(line);
        }

        Directory.CreateDirectory(folder);

        File.WriteAllText(path, string.Join(LineBreak, lines) + LineBreak);

        Apply(layout, path, line);
    }

    public static string? GetError(EngineLayout layout, UserLayoutField field)
    {
        if (field.Type.Trim().Length == 0)
        {
            return "Enter the type the field belongs to";
        }

        if (field.Name.Trim().Length == 0)
        {
            return "Enter a name for the field";
        }

        if ($"{field.Type}{field.Name}{field.Kind}".Contains(EngineLayoutReader.Separator))
        {
            return $"Names cannot contain {EngineLayoutReader.Separator}";
        }

        if (field.Offset < 0)
        {
            return "The offset cannot be negative";
        }

        if (field.Length <= 0)
        {
            return "The length must be at least one byte";
        }

        if (field.Count <= 0)
        {
            return "The count must be at least one";
        }

        return IsKnownKind(layout, field.Kind) ? null : $"{field.Kind} is not a known kind or structure";
    }

    internal static List<string> Load(string folder, IEnumerable<EngineLayout> layouts)
    {
        var errors = new List<string>();

        foreach (var layout in layouts)
        {
            var path = GetPath(folder, layout);

            if (!File.Exists(path))
            {
                continue;
            }

            foreach (var line in File.ReadLines(path))
            {
                try
                {
                    Apply(layout, path, line);
                }
                catch (Exception exception) when (exception is InvalidDataException or FormatException or OverflowException)
                {
                    errors.Add($"{path}: {exception.Message}");
                }
            }
        }

        return errors;
    }

    private static void Apply(EngineLayout layout, string path, string line)
    {
        if (DefinitionFile.IsSkipped(line))
        {
            return;
        }

        var columns = line.Split(EngineLayoutReader.Separator);

        if (!EngineLayoutReader.IsFieldLine(columns))
        {
            return;
        }

        var (field, count) = EngineLayoutReader.ReadField(path, columns);

        layout.SetUserField(columns[TypeColumn], field, count);
    }

    private static string GetLine(UserLayoutField field)
        => string.Join(EngineLayoutReader.Separator,
                       field.Type.Trim(),
                       field.Name.Trim(),
                       $"{EngineLayoutReader.HexPrefix}{field.Offset:X2}",
                       field.Length.ToString(CultureInfo.InvariantCulture),
                       field.Kind.Trim(),
                       field.Count == 1 ? string.Empty : field.Count.ToString(CultureInfo.InvariantCulture),
                       string.Empty);

    private static bool IsSameField(string line, UserLayoutField field)
    {
        var columns = line.Split(EngineLayoutReader.Separator);

        return columns.Length == EngineLayoutReader.FieldColumnCount
               && EngineLayoutReader.IsFieldLine(columns)
               && columns[TypeColumn] == field.Type.Trim()
               && TryReadOffset(columns[OffsetColumn]) == field.Offset;
    }

    private static int? TryReadOffset(string text)
    {
        var isHex = text.StartsWith(EngineLayoutReader.HexPrefix, StringComparison.OrdinalIgnoreCase);

        return int.TryParse(isHex ? text[EngineLayoutReader.HexPrefix.Length..] : text,
                            isHex ? NumberStyles.HexNumber : NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out var offset)
            ? offset
            : null;
    }

    private static bool IsFormat(string kind)
    {
        if (!MemoryFieldFormat.IsFormat(kind))
        {
            return false;
        }

        try
        {
            MemoryFieldFormat.Parse(kind);

            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool IsKnownKind(EngineLayout layout, string kind)
    {
        var structures = layout.GetStructureNames();

        return Kinds.Contains(kind)
               || IsFormat(kind)
               || (kind.Length > 1 && kind[0] == EngineLayoutReader.TargetPrefix && structures.Contains(kind[1..]))
               || structures.Contains(kind);
    }
}
