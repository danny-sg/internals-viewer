using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Internals.Converters.Decoder;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.Results;
using InternalsViewer.Query.Results.Enums;
using InternalsViewer.UI.App.Controls.HexView;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Helpers.Trace;
using InternalsViewer.UI.App.Models;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

public sealed partial class MemoryWritesViewModel(PlayheadMemoryViewModel owner) : ObservableObject
{
    public const int PositionColumn = 0;

    public const int FunctionColumn = 1;

    public const int CallColumn = 2;

    public const int AddressColumn = 3;

    public const int OffsetColumn = 4;

    public const int LengthColumn = 5;

    public const int ValueColumn = 6;

    private const int PositionWidth = 110;

    private const int FunctionWidth = 260;

    private const int CallWidth = 70;

    private const int AddressWidth = 200;

    private const int AddressLabelWidth = 160;

    private const int LengthWidth = 70;

    private const int ValueWidth = 220;

    private const int ValueBytesShown = 16;

    private const int PointerSize = sizeof(ulong);

    private const string HexPrefix = "0x";

    private const string ValueGap = "  ";

    [ObservableProperty]
    private string _functionFilter = string.Empty;

    [ObservableProperty]
    private string _addressFilter = string.Empty;

    [ObservableProperty]
    private QueryResultSet? _table;

    [ObservableProperty]
    private ResultRow<long>? _selectedRow;

    private PlayheadMemoryViewModel Owner { get; } = owner;

    private int SortColumn { get; set; } = PositionColumn;

    private ResultSortDirection SortDirection { get; set; } = ResultSortDirection.Ascending;

    private List<MemoryHistoryWrite> VisibleWrites { get; set; } = [];

    private List<int> VisibleIndexes { get; set; } = [];

    public void Load() => Rebuild();

    public void Step(bool isForward, TracePosition position)
    {
        if (!Owner.IsOpen || Table is not { } table)
        {
            return;
        }

        var step = isForward
            ? MemoryChangeNavigation.GetNextWrite(VisibleWrites, position)
            : MemoryChangeNavigation.GetPreviousWrite(VisibleWrites, position);

        if (step < 0)
        {
            return;
        }

        var index = VisibleIndexes[step];

        SelectedRow = table.Rows.FirstOrDefault(r => r.Id == index);
    }

    public void Select(int index)
    {
        if (Table?.Rows.FirstOrDefault(r => r.Id == index) is { } row)
        {
            SelectedRow = row;
        }
    }

    public void Sort(int ordinal, ResultSortDirection? direction)
    {
        SortColumn = direction is null ? PositionColumn : ordinal;

        SortDirection = direction ?? ResultSortDirection.Ascending;

        Rebuild();
    }

    public void FilterToFunction(int index)
    {
        if (GetWrite(index) is { } write)
        {
            FunctionFilter = Owner.History.GetWriterLabel(write.ReplayNodeIndex);
        }
    }

    public void FilterToAddress(int index)
    {
        if (GetWrite(index) is { } write)
        {
            AddressFilter = $"{HexPrefix}{Owner.History.Store.Blocks[Owner.Block].Address + (ulong)write.Offset:X16}";
        }
    }

    public void OpenSnapshot(int index)
    {
        if (GetWrite(index) is { } write)
        {
            Owner.OpenSnapshot(write.Position);
        }
    }

    public void Clear()
    {
        SelectedRow = null;

        Table = null;

        VisibleWrites = [];

        VisibleIndexes = [];
    }

    public void ClearFilters()
    {
        FunctionFilter = string.Empty;

        AddressFilter = string.Empty;
    }

    public void SetFilters(string? function, ulong? address)
    {
        FunctionFilter = function ?? string.Empty;

        AddressFilter = address is { } wanted ? $"{HexPrefix}{wanted:X16}" : string.Empty;
    }

    partial void OnFunctionFilterChanged(string value) => Rebuild();

    partial void OnAddressFilterChanged(string value) => Rebuild();

    partial void OnSelectedRowChanged(ResultRow<long>? value)
    {
        if (value is { Id: var index })
        {
            Owner.SelectWrite((int)index);
        }
        else
        {
            Owner.ClearSelection();
        }
    }

    private void Rebuild()
    {
        SelectedRow = null;

        if (!Owner.IsOpen)
        {
            VisibleWrites = [];

            VisibleIndexes = [];

            Table = new QueryResultSet { Columns = GetColumns(isLabelled: false), Rows = [] };

            return;
        }

        var store = Owner.History.Store;

        var block = store.Blocks[Owner.Block];

        var writes = store.GetWrites(Owner.Block);

        var function = FunctionFilter.Trim();

        var address = ParseAddress(AddressFilter);

        var fields = new MemoryFieldLookup(store.Layout, Owner.History.GetLayoutType(Owner.Block));

        var isLabelled = false;

        var entries = new List<(int Index, ulong Start, string Value, ResultRow<long> Row)>();

        var image = new byte[block.Size];

        var known = new bool[block.Size];

        var from = Owner.History.WindowStart;

        var to = Owner.History.WindowEnd;

        for (var index = 0; index < writes.Count; index++)
        {
            var write = writes[index];

            store.Apply(write, image, known);

            if (write.Position < from || write.Position > to)
            {
                continue;
            }

            var label = Owner.History.GetWriterLabel(write.ReplayNodeIndex);

            if (function.Length > 0 && !label.Contains(function, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var start = block.Address + (ulong)write.Offset;

            if (address is { } wanted && (wanted < start || wanted >= start + write.Length))
            {
                continue;
            }

            var writeIndex = index;

            var value = GetValueText(write, image.AsSpan(write.Offset, write.Length));

            var field = fields.Find(write.Offset);

            var valueCell = GetValueCell(write, image, known, field) ?? value;

            var fieldLabel = fields.GetLabel(write.Offset);

            isLabelled |= fieldLabel is not null;

            var row = new ResultRow<long>(
            [
                new ActionLinks([new ActionLink(TracePositionText.GetHexText(write.Position), () => Owner.GoToWrite(writeIndex))]),
                new SwatchText(label, Owner.GetCategoryColour(write.ReplayNodeIndex).ToColor()),
                Owner.History.GetWriter(write.ReplayNodeIndex) is { } writer ? new CallValue(writer, write.CallIndex) : null,
                new ActionText($"{HexPrefix}{start:X16}",
                               [new ActionLink("Pin",
                                               () => Owner.PinRange(write.Offset, write.Length)) { Glyph = HexTipPin.GetGlyph(false) }])
                {
                    Label = fieldLabel
                },
                $"{HexPrefix}{write.Offset:X}",
                (int)write.Length,
                valueCell
            ])
            {
                Id = index
            };

            entries.Add((index, start, value, row));
        }

        VisibleWrites = [.. entries.Select(e => writes[e.Index])];

        VisibleIndexes = [.. entries.Select(e => e.Index)];

        IEnumerable<(int Index, ulong Start, string Value, ResultRow<long> Row)> ordered = SortColumn switch
        {
            AddressColumn or OffsetColumn => entries.OrderBy(e => e.Start).ThenBy(e => e.Index),
            ValueColumn => entries.OrderBy(e => e.Value, StringComparer.Ordinal).ThenBy(e => e.Index),
            _ => entries.OrderBy(e => e.Index)
        };

        if (SortDirection == ResultSortDirection.Descending)
        {
            ordered = ordered.Reverse();
        }

        Table = new QueryResultSet { Columns = GetColumns(isLabelled), Rows = [.. ordered.Select(e => e.Row)] };
    }

    private List<ResultColumn> GetColumns(bool isLabelled) =>
    [
        SortableColumn(PositionColumn, "Position", PositionWidth),
        new(FunctionColumn, "Function", typeof(string), false) { Width = FunctionWidth },
        new(CallColumn, "Call", typeof(long), false) { Width = CallWidth, Alignment = ResultAlignment.Right },
        SortableColumn(AddressColumn, "Address", isLabelled ? AddressWidth + AddressLabelWidth : AddressWidth),
        SortableColumn(OffsetColumn, "Offset", MemoryFieldTableBuilder.OffsetWidth) with { Alignment = ResultAlignment.Right },
        new(LengthColumn, "Length", typeof(int), false) { Width = LengthWidth, Alignment = ResultAlignment.Right },
        SortableColumn(ValueColumn, "Value", ValueWidth) with { IsStar = true }
    ];

    private ResultColumn SortableColumn(int ordinal, string name, int width)
        => new(ordinal, name, typeof(string), false)
        {
            Width = width,
            IsSortable = true,
            SortDirection = SortColumn == ordinal ? SortDirection : null
        };

    private MemoryHistoryWrite? GetWrite(int index)
    {
        if (!Owner.IsOpen)
        {
            return null;
        }

        var writes = Owner.History.Store.GetWrites(Owner.Block);

        return index >= 0 && index < writes.Count ? writes[index] : null;
    }

    private static ulong? ParseAddress(string text)
    {
        var trimmed = text.Trim();

        if (trimmed.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[HexPrefix.Length..];
        }

        return ulong.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address) ? address : null;
    }

    private static ulong? GetFieldValue(MemoryHistoryWrite write, byte[] image, bool[] known, MemoryFieldLocation location)
    {
        var length = location.Field.Length;

        if (length is <= 0 or > PointerSize
            || write.Offset + write.Length > location.Offset + length
            || location.Offset + length > image.Length
            || known.AsSpan(location.Offset, length).Contains(false))
        {
            return null;
        }

        Span<byte> bytes = stackalloc byte[PointerSize];

        bytes.Clear();

        image.AsSpan(location.Offset, length).CopyTo(bytes);

        return BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }

    private static bool IsPointer(MemoryField field)
        => field is
        {
            IsPointer: true,
            Structure: null,
            Format: null,
            Decoder: null,
            IsFunction: false,
            IsLiteral: false,
            IsText: false,
            IsBytes: false
        };

    private static string GetHexText(ulong value, int length)
        => $"{HexPrefix}{value.ToString($"X{length * 2}", CultureInfo.InvariantCulture)}";

    private object? GetValueCell(MemoryHistoryWrite write, byte[] image, bool[] known, MemoryFieldLocation? location)
    {
        if (GetTypedWatch(write) is not null)
        {
            return null;
        }

        if (location is not null && GetFieldValue(write, image, known, location) is { } value)
        {
            return GetFieldCell(write, location, value);
        }

        return GetSlotCell(write, image, known);
    }

    private object GetFieldCell(MemoryHistoryWrite write, MemoryFieldLocation location, ulong value)
    {
        var field = location.Field;

        TextChange? change = write.Length < field.Length
            ? TextChange.GetHexBytes(HexPrefix.Length, field.Length, write.Offset - location.Offset, write.Length)
            : null;

        if (IsPointer(field))
        {
            return GetPointerCell(value, write.Position, change);
        }

        var hex = GetHexText(value, field.Length);

        var cell = MemoryFieldTableBuilder.GetValueCell(Owner.History.Store.Layout,
                                                        (_, pointer) => GetPointerCell(pointer, write.Position, null),
                                                        field,
                                                        null,
                                                        value,
                                                        getFunction: Owner.History.GetFunctionLabel,
                                                        names: Owner.History.Labels);

        if (change is not { } changed)
        {
            return cell is string { Length: 0 } ? hex : cell;
        }

        return cell is string { Length: > 0 } text && text != hex
            ? new ChangedText($"{text}{ValueGap}{hex}", changed with { Start = changed.Start + text.Length + ValueGap.Length })
            : new ChangedText(hex, changed);
    }

    private object? GetSlotCell(MemoryHistoryWrite write, byte[] image, bool[] known)
    {
        var start = write.Offset & ~(PointerSize - 1);

        if (write.Offset + write.Length > start + PointerSize
            || start + PointerSize > image.Length
            || known.AsSpan(start, PointerSize).Contains(false))
        {
            return null;
        }

        var pointer = BinaryPrimitives.ReadUInt64LittleEndian(image.AsSpan(start));

        var position = write.Position;

        if (pointer == 0 || (Owner.History.GetBlock(pointer, position) < 0 && Owner.History.GetBufferPage(pointer, position) is null))
        {
            return null;
        }

        TextChange? change = write.Length < PointerSize
            ? TextChange.GetHexBytes(HexPrefix.Length, PointerSize, write.Offset - start, write.Length)
            : null;

        return GetPointerCell(pointer, position, change);
    }

    private object GetPointerCell(ulong pointer, TracePosition position, TextChange? change)
    {
        var text = $"{HexPrefix}{pointer:X16}";

        var cell = pointer == 0
            ? null
            : Owner.History.GetBlock(pointer, position) >= 0
                ? new ActionLinks([new ActionLink(text, () => Owner.RequestMemory(pointer, position: position))])
                {
                    Suffix = Owner.History.GetPointerTarget(pointer, position)
                }
                : Owner.GetBufferPageCell(text, pointer, position);

        return (cell, change) switch
        {
            (ActionLinks { Links: [var link] } links, { } changed) => links with { Links = [link with { Change = changed }] },
            (string shown, { } changed) => new ChangedText(shown, changed),
            (null, { } changed) => new ChangedText(text, changed),
            (null, null) => text,
            _ => cell
        };
    }

    private string GetValueText(MemoryHistoryWrite write, ReadOnlySpan<byte> bytes)
    {
        if (GetTypedWatch(write) is { DataType: { } type }
            && DataDecoder.Decode([.. bytes]).Find(r => r.DataType == type) is { } decoded)
        {
            return decoded.Value;
        }

        return bytes.Length > ValueBytesShown ? $"{bytes.Length:N0} Bytes" : $"{HexPrefix}{Convert.ToHexString(bytes)}";
    }

    private HexWatch? GetTypedWatch(MemoryHistoryWrite write)
    {
        foreach (var watch in Owner.Watches ?? [])
        {
            if (watch.DataType is not null && watch.Offset == write.Offset && watch.Length == write.Length)
            {
                return watch;
            }
        }

        return null;
    }
}
