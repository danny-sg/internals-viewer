using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Memory.Allocation;

public sealed class PoolBlockTable
{
    private const string PoolBlocksFileType = "PoolBlocks";

    private const string HeaderKey = "Function";

    private const char Separator = '|';

    private const int ColumnCount = 2;

    private PoolBlockTable(Dictionary<string, string> types)
    {
        Types = types;

        TypeLookup = types.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public static PoolBlockTable Default => DefaultLazy.Value;

    private static Lazy<PoolBlockTable> DefaultLazy { get; } = new(ReadResource);

    private Dictionary<string, string> Types { get; }

    private Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> TypeLookup { get; }

    public string? GetBlockType(string function) => Types.GetValueOrDefault(function);

    internal PoolFunction? GetFunction(ReadOnlySpan<char> symbol)
        => TypeLookup.TryGetValue(symbol, out var name, out var type) ? new PoolFunction(name, type) : null;

    internal List<string> GetMissingFunctions(IEnumerable<PoolFunction> found)
        => [.. Types.Keys.Except(found.Select(f => f.Name))];

    internal static PoolBlockTable Read(TextReader reader)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(Separator);

            if (columns.Length != ColumnCount || columns[0].Length == 0 || columns[1].Length == 0)
            {
                throw new InvalidDataException($"A line is not Function|Type: {line}");
            }

            if (columns[0] != HeaderKey)
            {
                types[columns[0]] = columns[1];
            }
        }

        return new PoolBlockTable(types);
    }

    internal static PoolBlockTable Create(Dictionary<string, string> types)
        => new(new Dictionary<string, string>(types, StringComparer.Ordinal));

    private static PoolBlockTable ReadResource() => DefinitionFile.Read(PoolBlocksFileType, Read);
}
