using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;

public sealed class AllocationTypeTable
{
    private const string AllocationTypesFileType = "AllocationTypes";

    private const string HeaderKey = "Function";

    private const string HeaderLine = "Function|Type";

    private const string LineBreak = "\r\n";

    private const char Separator = '|';

    private const int ColumnCount = 2;

    private AllocationTypeTable(Dictionary<string, string> types)
    {
        BuiltIn = types;
    }

    public static string FileName { get; } = DefinitionFile.GetFileName(AllocationTypesFileType);

    public static AllocationTypeTable Default => DefaultLazy.Value;

    private static Lazy<AllocationTypeTable> DefaultLazy { get; } = new(ReadResource);

    private Dictionary<string, string> BuiltIn { get; }

    private Dictionary<string, string> UserTypes { get; set; } = new(StringComparer.Ordinal);

    public string? Get(FrameFunction function) => Get(function.Symbol);

    public string? Get(string function)
        => UserTypes.TryGetValue(function, out var type) ? type : BuiltIn.GetValueOrDefault(function);

    public List<string> Load(string path)
    {
        var errors = new List<string>();

        if (!File.Exists(path))
        {
            return errors;
        }

        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in File.ReadLines(path))
        {
            if (TryRead(line, out var entry, out var error))
            {
                if (entry is { } found)
                {
                    types[found.Function] = found.Type;
                }
            }
            else
            {
                errors.Add($"{path}: {error}");
            }
        }

        UserTypes = types;

        return errors;
    }

    public void Save(string path, string function, string type)
    {
        var lines = File.Exists(path)
            ? File.ReadAllLines(path).ToList()
            : [DefinitionFile.GetVersionLine(DefinitionFile.AllVersions), HeaderLine];

        var index = lines.FindIndex(l => TryRead(l, out var entry, out _) && entry?.Function == function);

        var line = $"{function}{Separator}{type}";

        if (type.Length == 0)
        {
            if (index >= 0)
            {
                lines.RemoveAt(index);
            }
        }
        else if (index >= 0)
        {
            lines[index] = line;
        }
        else
        {
            lines.Add(line);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        File.WriteAllText(path, string.Join(LineBreak, lines) + LineBreak);

        var types = new Dictionary<string, string>(UserTypes, StringComparer.Ordinal);

        if (type.Length == 0)
        {
            types.Remove(function);
        }
        else
        {
            types[function] = type;
        }

        UserTypes = types;
    }

    public static string? GetError(string function, string type)
        => function.Length == 0
            ? "The function has no name"
            : type.Contains(Separator) || function.Contains(Separator)
                ? $"Names cannot contain {Separator}"
                : null;

    internal static AllocationTypeTable Read(TextReader reader)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        while (reader.ReadLine() is { } line)
        {
            if (!TryRead(line, out var entry, out var error))
            {
                throw new InvalidDataException($"{FileName} {error}");
            }

            if (entry is { } found)
            {
                types[found.Function] = found.Type;
            }
        }

        return new AllocationTypeTable(types);
    }

    internal static AllocationTypeTable Create(Dictionary<string, string> types) => new(types);

    private static bool TryRead(string line, out (string Function, string Type)? entry, out string? error)
    {
        entry = null;

        error = null;

        if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
        {
            return true;
        }

        var columns = line.Split(Separator);

        if (columns.Length != ColumnCount)
        {
            error = $"has a line that is not Function|Type: {line}";

            return false;
        }

        if (columns[0] != HeaderKey && columns[0].Length > 0 && columns[1].Length > 0)
        {
            entry = (columns[0], columns[1]);
        }

        return true;
    }

    private static AllocationTypeTable ReadResource() => DefinitionFile.Read(AllocationTypesFileType, Read);
}
