using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class ValueClassifier(TraceResult result)
{
    private const ulong LowestAddress = 0x10000;

    private const ulong HeapMargin = 0x10_0000_0000;

    private const ulong ModuleStart = 0x7FF0_0000_0000;

    private const ulong HighestAddress = 0x7FFF_FFFF_FFFF;

    private const int PointerSize = sizeof(ulong);

    private const int MaximumElements = 32;

    private const int MinimumTextLength = 2;

    private const char LowestPrintable = ' ';

    private const char HighestPrintable = '~';

    private MemoryHistoryStore Store => result.MemoryHistory;

    private Dictionary<int, string?> BlockClasses { get; } = [];

    private (ulong Lowest, ulong Highest) HeapRange => field == default ? field = GetHeapRange() : field;

    public string? GetBlockClass(int block)
    {
        if (BlockClasses.TryGetValue(block, out var cached))
        {
            return cached;
        }

        var item = Store.Blocks[block];

        var className = item.IsStack
            ? null
            : result.GetVtableClass(block)
              ?? result.AddressMap.GetVtableClassName(item.Address, item.FromPosition, item.ToPosition)
              ?? result.AddressMap.GetClassName(item.Address, item.FromPosition, item.ToPosition);

        BlockClasses[block] = className;

        return className;
    }

    public ValueObservation Classify(ulong value, TracePosition position, int instanceBlock, int ownerBlock)
    {
        if (value == 0)
        {
            return new ValueObservation(ObservedValueType.Null);
        }

        if (value is < LowestAddress or > HighestAddress)
        {
            return new ValueObservation(ObservedValueType.Number, Number: value);
        }

        if (result.IsVtable(value))
        {
            var vtable = GetVtable(value);

            var className = vtable?.ClassName ?? result.VtableClasses.GetValueOrDefault(value);

            return new ValueObservation(ObservedValueType.VirtualTable, className, Interface: vtable?.Interface);
        }

        if (value >= ModuleStart)
        {
            return new ValueObservation(ObservedValueType.Code);
        }

        var block = Store.GetBlock(value, position);

        var offset = block >= 0 ? (int)(value - Store.Blocks[block].Address) : 0;

        if (block >= 0 && block == instanceBlock)
        {
            return new ValueObservation(ObservedValueType.Self, Offset: offset, Block: block);
        }

        if (block >= 0 && block == ownerBlock)
        {
            return new ValueObservation(ObservedValueType.Owner, Offset: offset, Block: block);
        }

        if (GetObject(value, position) is { } found)
        {
            var face = found.Offset > 0 ? GetInterface(value, position) : null;

            return new ValueObservation(ObservedValueType.Object, found.ClassName, found.Offset, Block: block, Interface: face);
        }

        if (block >= 0 && offset == 0 && GetElements(block, position) is { Count: > 0 } elements)
        {
            return new ValueObservation(ObservedValueType.List, Elements: elements, Block: block);
        }

        if (ReadText(value, position) is { } text)
        {
            return new ValueObservation(ObservedValueType.Text, Text: text);
        }

        if (block >= 0)
        {
            var item = Store.Blocks[block];

            var site = result.AddressMap.GetSite(item.Address, item.FromPosition, item.ToPosition);

            return new ValueObservation(ObservedValueType.Block, Offset: offset, Site: site, Block: block);
        }

        return value % PointerSize == 0 && value >= HeapRange.Lowest && value <= HeapRange.Highest
            ? new ValueObservation(ObservedValueType.Address, Number: value)
            : new ValueObservation(ObservedValueType.Number, Number: value);
    }

    private (ulong Lowest, ulong Highest) GetHeapRange()
    {
        var heap = Store.Blocks.Where(b => !b.IsStack).Select(b => b.Address).DefaultIfEmpty(0UL).ToList();

        var lowest = heap.Min();

        return (lowest > HeapMargin ? lowest - HeapMargin : 0, heap.Max() + HeapMargin);
    }

    public bool IsHeapAddress(ulong value) => value >= HeapRange.Lowest && value <= HeapRange.Highest;

    public bool IsAddress(ulong value) => IsHeapAddress(value) || value is >= ModuleStart and <= HighestAddress;

    public (string ClassName, string? Interface)? GetVtable(ulong value)
        => result.ModuleSymbols.Find(value) is { Offset: 0, Symbol: { } symbol } && VtableResolver.GetClassName(symbol) is { } className
            ? (className, result.ModuleSymbols.GetDecoratedName(value) is { } decorated ? VtableResolver.GetBaseName(decorated) : null)
            : null;

    private string? GetInterface(ulong value, TracePosition position)
        => new MemoryHistoryReader(Store, position).TryRead(value, out ulong vtable) && GetVtable(vtable) is { Interface: { } face }
            ? face
            : null;

    private (string ClassName, int Offset)? GetObject(ulong value, TracePosition position)
    {
        var block = Store.GetBlock(value, position);

        if (block >= 0 && GetBlockClass(block) is { } className)
        {
            return (className, (int)(value - Store.Blocks[block].Address));
        }

        return result.AddressMap.GetEntry(value, position) is { } entry && (entry.VtableClassName ?? entry.ClassName) is { } mapped
            ? (mapped, 0)
            : null;
    }

    private List<string>? GetElements(int block, TracePosition position)
    {
        var writeIndex = Store.GetWriteCount(block, position) - 1;

        if (writeIndex < 0)
        {
            return null;
        }

        var image = Store.GetImage(block, writeIndex);

        var elements = new List<string>();

        for (var offset = 0; offset + PointerSize <= image.Data.Length && offset / PointerSize < MaximumElements; offset += PointerSize)
        {
            if (image.Known.AsSpan(offset, PointerSize).ContainsAnyExcept(true))
            {
                continue;
            }

            var element = BitConverter.ToUInt64(image.Data, offset);

            if (element == 0)
            {
                continue;
            }

            if (GetObject(element, position) is not { Offset: 0 } found)
            {
                return null;
            }

            elements.Add(found.ClassName);
        }

        return elements;
    }

    private string? ReadText(ulong value, TracePosition position)
    {
        var text = WideTextReader.Read(new MemoryHistoryReader(Store, position), value);

        return text is { Length: >= MinimumTextLength } && text.All(c => c is >= LowestPrintable and <= HighestPrintable)
               && text.Any(char.IsLetterOrDigit)
            ? text
            : null;
    }
}
