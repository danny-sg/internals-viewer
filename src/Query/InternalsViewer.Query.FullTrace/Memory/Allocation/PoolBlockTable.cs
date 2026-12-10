using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Allocation;

public sealed class PoolBlockTable
{
    private const string PoolBlocksFileType = "PoolBlocks";

    private const string HeaderKey = "Function";

    private const char Separator = '|';

    private const int ColumnCount = 3;

    private PoolBlockTable(Dictionary<string, PoolFunction> functions)
    {
        Functions = functions;

        FunctionLookup = functions.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public static PoolBlockTable Default => DefaultLazy.Value;

    private static Lazy<PoolBlockTable> DefaultLazy { get; } = new(ReadResource);

    private Dictionary<string, PoolFunction> Functions { get; }

    private Dictionary<string, PoolFunction>.AlternateLookup<ReadOnlySpan<char>> FunctionLookup { get; }

    public string? GetBlockType(string function) => Functions.TryGetValue(function, out var pool) ? pool.BlockType : null;

    internal PoolFunction? GetFunction(ReadOnlySpan<char> symbol) => FunctionLookup.TryGetValue(symbol, out var pool) ? pool : null;

    internal List<string> GetMissingFunctions(IEnumerable<PoolFunction> found)
        => [.. Functions.Keys.Except(found.Select(f => f.Name))];

    internal static PoolBlockTable Read(TextReader reader)
    {
        var functions = new Dictionary<string, PoolFunction>(StringComparer.Ordinal);

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(Separator);

            if (columns.Length != ColumnCount || columns[0].Length == 0 || columns[1].Length == 0)
            {
                throw new InvalidDataException($"A line is not Function|Type|Address: {line}");
            }

            if (columns[0] == HeaderKey)
            {
                continue;
            }

            if (!TryReadSource(columns[2], out var source))
            {
                throw new InvalidDataException($"A line has an Address that is not Return, Transaction Lock or Lock Release: {line}");
            }

            functions[columns[0]] = new PoolFunction(columns[0], columns[1], source);
        }

        return new PoolBlockTable(functions);
    }

    internal static PoolBlockTable Create(Dictionary<string, string> types)
        => new(types.ToDictionary(t => t.Key, t => new PoolFunction(t.Key, t.Value), StringComparer.Ordinal));

    private static PoolBlockTable ReadResource() => DefinitionFile.Read(PoolBlocksFileType, Read);

    private static bool TryReadSource(string text, out PoolAddressSource source)
    {
        var name = text.Replace(" ", string.Empty);

        return Enum.TryParse(name, out source) && Enum.GetName(source) == name;
    }
}
