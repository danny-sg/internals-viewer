using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs.Enums;
using InternalsViewer.Query.Results;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Helpers.Trace;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Logging;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using Microsoft.UI;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory.MemoryFieldTableBuilder;
using Colour = System.Drawing.Color;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

public sealed partial class MemoryGeneratedTabViewModel : ObservableObject
{
    private const string RowBufferHeader = "Row Buffer";

    private const string DepthHeader = "Depth";

    private const string EvaluationStackHeader = "Evaluation Stack";

    private const string VtableField = "Vtable";

    private const string MemoryObjectField = "Memory Object";

    private const string InterfacePrefix = "Interface: ";

    private const string NextField = "Next";

    private const string ItemField = "Item";

    private const string ArraySuffix = "[]";

    private const int MaximumBytesShown = 16;

    private const string SelfName = "this";

    private const string SelfSuffix = " (Self)";

    private const char ElementStart = '[';

    private const char ElementEnd = ']';

    private const char Quote = '"';

    private static readonly Colour InfrastructureColour = Colour.FromArgb(0x70, 0x70, 0x70);

    private const int PointerSize = sizeof(ulong);

    [ObservableProperty]
    private bool _isAvailable;

    [ObservableProperty]
    private string _header = string.Empty;

    [ObservableProperty]
    private List<MemoryObjectTab> _tabs = [];

    public ObservableCollection<Marker>? Markers { get; private set; }

    public bool IsOffsetVisible
    {
        get;
        set
        {
            field = value;

            ApplyOffsetVisibility(Tabs);
        }
    } = true;

    private PlayheadMemoryViewModel? Owner { get; set; }

    private MemoryTab? Definition { get; set; }

    private ScanBindingReference? Scan { get; set; }

    private IteratorTarget? Target { get; set; }

    private string? ClassName { get; set; }

    private MemoryIteratorTabBuilder IteratorTabs { get; } = new();

    private string Shape { get; set; } = string.Empty;

    private List<MemoryField> RowBufferFields { get; set; } = [];

    private ulong Address { get; set; }

    private int Size { get; set; }

    private LayoutObject? Root { get; set; }

    private List<LayoutObject> Objects { get; set; } = [];

    private List<EmbeddedObject> Embedded { get; set; } = [];

    private bool IsCategoryShown { get; set; } = true;

    private List<List<Colour>> Colours { get; set; } = [];

    private ulong? RequestedAddress { get; set; }

    private bool IsFieldRequested { get; set; }

    public void Load(PlayheadMemoryViewModel owner)
    {
        Clear();

        var history = owner.History;

        var block = history.Store.Blocks[owner.Block];

        var type = history.GetLayoutType(owner.Block);

        var definition = MemoryTabTable.Default.Find(history.Store.Layout, type)
                         ?? (type is not null && history.IsDeclaredArray(owner.Block)
                             ? new MemoryTab(type + ArraySuffix, type, MemoryTabLayout.Row)
                             : null)
                         ?? (type is not null && history.Store.Layout.HasFields(type)
                             ? new MemoryTab(type, type, MemoryTabLayout.Column)
                             : null);

        var scan = definition is null ? history.FindScan(owner.Block, owner.Position) : null;

        var target = history.GetIteratorTarget(owner.Block);

        Owner = owner;

        Definition = definition is null ? null : definition with { Type = type!, Header = target?.Label ?? definition.Header };

        Scan = scan?.RowBuffer == block.Address ? scan : null;

        Target = target;

        ClassName = history.AddressMap.GetClassName(block.Address, block.FromPosition, block.ToPosition);

        Address = block.Address;

        Size = block.Size;

        Header = target?.TypeName ?? definition?.Header ?? (Scan is null ? history.GetTypeName(owner.Block) : RowBufferHeader);

        IsAvailable = true;
    }

    public void Clear()
    {
        Owner = null;

        Definition = null;

        Scan = null;

        RowBufferFields = [];

        Target = null;

        ClassName = null;

        IteratorTabs.Clear();

        Shape = string.Empty;

        Address = 0;

        Size = 0;

        Root = null;

        Objects = [];

        Embedded = [];

        Colours = [];

        RequestedAddress = null;

        IsFieldRequested = false;

        Markers = null;

        IsAvailable = false;

        Header = string.Empty;

        Tabs = [];
    }

    public void Refresh(List<MemoryHistoryPointer> pointers)
    {
        if (Owner is not { } owner || owner.History.At(owner.Position) is not { } memory)
        {
            return;
        }

        RowBufferFields = GetRowBufferFields(memory);

        var addresses = GetPointerAddresses(owner, pointers);

        var embedded = owner.History.GetEmbeddedObjects(owner.Block, owner.Position);

        Embedded = embedded;

        var names = GetPointerNames(owner);

        var root = Definition is { } definition
            ? LayoutObjectReader.Read(memory, definition, Address, Size, addresses, embedded, names)
            : LayoutObjectReader.Read(memory, Header, RowBufferFields, Address, Size, addresses, embedded, names);

        IsAvailable = Definition is not null || Scan is not null || root.Fields.Count > 0;

        var objects = Flatten(root).ToList();

        ApplyVtableNames(objects, names);

        var shape = string.Join(";", objects.Select(o => $"{o.Name}:{o.Rows.Count}:{GetFieldShape(o.Fields)}"));

        if (shape != Shape)
        {
            Shape = shape;

            var shared = GetElementColours(objects);

            Colours = [.. objects.Select(o => GetColours(o.Fields, shared))];

            Markers = new ObservableCollection<Marker>(GetMarkers(objects, Colours, Address));
        }

        Root = root;

        Objects = objects;

        var tabs = objects.Select((o, i) => CreateObjectTab(owner, memory, o, i)).ToList();

        if (objects.Find(o => IsExecutor(owner, o)) is { } executor)
        {
            tabs.Add(CreateStackTab(owner, executor.Address, memory));
        }

        if (Target is { } target)
        {
            tabs.AddRange(IteratorTabs.CreateTabs(owner, target, ClassName, root, memory));
        }

        var isCategoryChanged = owner.IsCategoryVisible != IsCategoryShown;

        IsCategoryShown = owner.IsCategoryVisible;

        if (GetStructure(tabs) == GetStructure(Tabs))
        {
            Update(Tabs, tabs, isCategoryChanged);
        }
        else
        {
            Tabs = tabs;
        }

        SelectRequested();
    }

    public LayoutObject? FindObject(ulong address) => Root?.Find(address)?.Object;

    public bool Select(ulong address, bool isFieldSelected)
    {
        if (!IsAvailable || address < Address || address >= Address + (ulong)Size)
        {
            return false;
        }

        RequestedAddress = address;

        IsFieldRequested = isFieldSelected;

        SelectRequested();

        return true;
    }

    private static IEnumerable<LayoutObject> Flatten(LayoutObject item) => item.Children.SelectMany(Flatten).Prepend(item);

    partial void OnTabsChanged(List<MemoryObjectTab> value) => ApplyOffsetVisibility(value);

    private void ApplyOffsetVisibility(List<MemoryObjectTab> tabs)
    {
        foreach (var tab in tabs)
        {
            tab.IsOffsetVisible = IsOffsetVisible;

            ApplyOffsetVisibility(tab.Tabs);
        }
    }

    private static IEnumerable<Marker> GetMarkers(List<LayoutObject> objects, List<List<Colour>> colours, ulong address)
    {
        var marked = new HashSet<(int Start, int Length)>();

        for (var index = 0; index < objects.Count; index++)
        {
            var item = objects[index];

            var start = (int)(item.Address - address);

            var elements = item.Layout == MemoryTabLayout.Row ? item.Rows.Count : 1;

            for (var element = 0; element < elements; element++)
            {
                for (var field = 0; field < item.Fields.Count; field++)
                {
                    var position = start + element * item.Stride + item.Fields[field].Offset;

                    if (item.Fields[field] is { Structure: null, Length: > 0 } found && marked.Add((position, found.Length)))
                    {
                        var marker = CreateMarker(found.Name, position, found.Length, colours[index][field]);

                        if (IsInfrastructure(found))
                        {
                            marker.ForeColour = Colors.White;
                        }

                        yield return marker;
                    }
                }
            }
        }
    }

    private List<ulong> GetPointerAddresses(PlayheadMemoryViewModel owner, List<MemoryHistoryPointer> pointers)
        => [.. pointers.Select(p => Address + (ulong)p.Offset), .. GetUntrackedPointers(owner)];

    private IEnumerable<ulong> GetUntrackedPointers(PlayheadMemoryViewModel owner)
        => GetSlots(owner).Where(s => owner.History.GetUntrackedLabel(s.Value, owner.Position) is not null).Select(s => s.Slot);

    private Dictionary<ulong, string> GetPointerNames(PlayheadMemoryViewModel owner)
    {
        var names = new Dictionary<ulong, string>();

        if (owner.History.GetListNode(owner.Block) is { } node)
        {
            names[Address + (ulong)node.NextOffset] = NextField;

            if (node.ItemOffset is { } item)
            {
                names[Address + (ulong)item] = ItemField;
            }
        }

        foreach (var (slot, value) in GetSlots(owner))
        {
            if (owner.History.IsVtable(value))
            {
                names[slot] = owner.History.GetVtableBase(value) is { } interfaceName ? $"{InterfacePrefix}{interfaceName}" : VtableField;
            }
            else if (owner.History.IsMemoryObject(value, owner.Position))
            {
                names[slot] = MemoryObjectField;
            }
        }

        if (owner.History.GetArrayElementType(owner.Block) is { } element)
        {
            foreach (var (slot, _) in GetSlots(owner))
            {
                names.TryAdd(slot, $"{element}[{(slot - Address) / PointerSize}]");
            }
        }

        return names;
    }

    private static void ApplyVtableNames(List<LayoutObject> objects, Dictionary<ulong, string> names)
    {
        foreach (var item in objects.Where(o => o.Layout == MemoryTabLayout.Column))
        {
            for (var index = 0; index < item.Fields.Count; index++)
            {
                var field = item.Fields[index];

                if (field is { Structure: null, Length: PointerSize }
                    && names.TryGetValue(item.Address + (ulong)field.Offset, out var name)
                    && IsVtableName(name)
                    && field.Name != name)
                {
                    item.Fields[index] = field with { Name = name };
                }
            }
        }
    }

    private static bool IsVtableName(string name) => name == VtableField || name.StartsWith(InterfacePrefix, StringComparison.Ordinal);

    private static List<Colour> GetColours(List<MemoryField> fields, Dictionary<string, Colour> shared)
    {
        var colours = CreateColours(fields.Count);

        for (var index = 0; index < fields.Count; index++)
        {
            if (IsInfrastructure(fields[index]))
            {
                colours[index] = InfrastructureColour;
            }
            else if (shared.TryGetValue(GetElementFieldName(fields[index].Name), out var colour))
            {
                colours[index] = colour;
            }
        }

        return colours;
    }

    private static Dictionary<string, Colour> GetElementColours(List<LayoutObject> objects)
    {
        var shared = new Dictionary<string, Colour>();

        foreach (var item in objects.Where(o => o is { Layout: MemoryTabLayout.Column, Stride: > 0 }))
        {
            var names = item.Fields.Where(f => !IsInfrastructure(f)).Select(f => GetElementFieldName(f.Name)).Distinct().ToList();

            var colours = CreateColours(names.Count);

            for (var index = 0; index < names.Count; index++)
            {
                shared.TryAdd(names[index], colours[index]);
            }
        }

        return shared;
    }

    private static string GetElementFieldName(string name)
        => name.EndsWith(ElementEnd) && name.LastIndexOf(ElementStart) is > 0 and var start ? name[..start] : name;

    private LogRecordAnnotation? GetElementOutline(LayoutObject item, MemoryField field, int start)
    {
        if (item is { Layout: MemoryTabLayout.Column, Stride: > 0 })
        {
            var element = field.Offset / item.Stride;

            return CreateOutline(start + element * item.Stride, item.Stride, $"{item.Type}{ElementStart}{element}{ElementEnd}");
        }

        return Objects.Exists(o => o is { Layout: MemoryTabLayout.Column, Stride: > 0 } && o.Type == item.Type && o.Children.Contains(item))
            ? CreateOutline(start, item.Size, item.Name)
            : null;
    }

    private static LogRecordAnnotation CreateOutline(int offset, int length, string description) => new()
    {
        Offset = offset,
        Length = length,
        Description = description,
        OutlineColour = Colors.Red
    };

    private static QueryResultSet PutInfrastructureLast(QueryResultSet table, List<MemoryField> fields) => new()
    {
        Columns = table.Columns,
        Rows = [.. table.Rows.OrderBy(r => IsInfrastructure(fields[(int)r.Id]))],
        Source = table.Source
    };

    private static bool IsInfrastructure(MemoryField field) => field.Name == MemoryObjectField || IsVtableName(field.Name);

    private static string GetFieldShape(List<MemoryField> fields) => string.Join(",", fields.Select(f => $"{f.Offset}{f.Name}"));

    private IEnumerable<(ulong Slot, ulong Value)> GetSlots(PlayheadMemoryViewModel owner)
    {
        if (owner.Data is not { } data)
        {
            yield break;
        }

        for (var offset = (int)((PointerSize - Address % PointerSize) % PointerSize);
             offset + PointerSize <= data.Length;
             offset += PointerSize)
        {
            yield return (Address + (ulong)offset, BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset)));
        }
    }

    private string? GetOwnFieldName(int offset)
        => Definition is { } definition
            ? Owner?.History.Store.Layout.GetFieldPath(definition.Type, offset)
            : RowBufferFields.Find(f => f.Offset == offset)?.Name;

    private object GetPointerCell(TraceState memory, ulong? slot, ulong pointer)
    {
        if (Owner is not { } owner)
        {
            return string.Empty;
        }

        if (GetSelfLabel(memory, slot, pointer) is { } self)
        {
            return owner.GetPointerCell(pointer, self);
        }

        return owner.History.GetPointerDetail(pointer) is { } detail
            ? owner.GetPointerCell(pointer, detail)
            : owner.GetPointerCell(pointer);
    }

    private object GetTextCell(TraceState memory, ulong pointer)
    {
        if (Owner is not { } owner)
        {
            return string.Empty;
        }

        var text = WideTextReader.Read(memory, pointer);

        return text is null ? owner.GetPointerCell(pointer) : owner.GetPointerCell(pointer, $"{Quote}{text}{Quote}");
    }

    private string? GetSelfLabel(TraceState memory, ulong? slot, ulong pointer)
    {
        if (pointer < Address || pointer >= Address + (ulong)Size)
        {
            return null;
        }

        var offset = (int)(pointer - Address);

        var label = offset == 0 ? SelfName : TextLabel.GetFieldText(SelfName, GetSelfFieldName(memory, pointer, offset), offset);

        return slot == pointer ? label + SelfSuffix : label;
    }

    private string? GetSelfFieldName(TraceState memory, ulong pointer, int offset)
        => memory.GetInterfaceName(pointer)
           ?? Embedded.Find(e => e.Address == pointer)?.Type
           ?? GetOwnFieldName(offset);

    private string GetBytes(ulong address, int length)
    {
        if (Owner?.Data is not { } data || address < Address || (int)(address - Address) + length > data.Length)
        {
            return string.Empty;
        }

        var bytes = data.AsSpan((int)(address - Address), length);

        return bytes.ContainsAnyExcept((byte)0) ? $"0x{Convert.ToHexString(bytes[..Math.Min(length, MaximumBytesShown)])}" : string.Empty;
    }

    private string? GetLockResourceCell(PlayheadMemoryViewModel owner, MemoryField field, ulong slot)
    {
        if (field.Decoder != MemoryFieldDecoder.LockResource
            || owner.Data is not { } data
            || slot < Address
            || (int)(slot - Address) + field.Length > data.Length)
        {
            return null;
        }

        return LockResourceText.GetText(owner.History.Store.Layout,
                                        data.AsSpan((int)(slot - Address), field.Length),
                                        owner.History.Schema);
    }

    private List<MemoryField> GetRowBufferFields(TraceState memory)
        => Scan is { } scan ? AccessorBindingLayout.GetRowBufferFields(AccessorBindingLayout.ReadScanColumns(memory, scan.Iterator)) : [];

    private static object? GetBitmapCell(PlayheadMemoryViewModel owner, LayoutObject item, MemoryField field, ulong? value)
        => field.Decoder == MemoryFieldDecoder.Bitmap
           && value is > 0 and var bitmap
           && field.CountField is { } countName
           && item.Fields.FindIndex(f => f.Name == countName) is >= 0 and var countIndex
           && item.Rows[0][countIndex] is { } count
            ? owner.GetBitmapText(bitmap, (int)count)
            : null;

    private static object? GetOperandCell(PlayheadMemoryViewModel owner, MemoryField field, ulong slot, ulong? value)
        => field.Decoder == MemoryFieldDecoder.Operand && value is { } operand
            ? owner.GetOperandCell(slot - (ulong)field.Offset, operand)
            : null;

    private MemoryObjectTab CreateObjectTab(PlayheadMemoryViewModel owner, TraceState memory, LayoutObject item, int index)
    {
        var table = item.Layout == MemoryTabLayout.Row
            ? CreateRowTable(owner.History.Store.Layout,
                             (slot, pointer) => GetPointerCell(memory, slot, pointer),
                             item,
                             Colours[index],
                             GetBytes,
                             owner.History.GetFunctionLabel,
                             (field, slot, value) => GetOperandCell(owner, field, slot, value),
                             p => GetTextCell(memory, p),
                             owner.History.Schema)
            : PutInfrastructureLast(CreateFieldTable(owner.History.Store.Layout,
                                                     (slot, pointer) => GetPointerCell(memory, slot, pointer),
                                                     item.Address,
                                                     item.Fields,
                                                     item.Rows[0],
                                                     Colours[index],
                                                     GetBytes,
                                                     owner.History.GetFunctionLabel,
                                                     p => GetTextCell(memory, p),
                                                     (field, slot, value) => GetBitmapCell(owner, item, field, value)
                                                                             ?? GetLockResourceCell(owner, field, slot),
                                                     owner.History.Schema),
                                    item.Fields);

        if (IsInstructionArray(owner, item))
        {
            table = InsertDepthColumn(owner.History.Store.Layout.CodeInstruction, item, table);
        }

        var key = string.Join(";", item.Rows.Select(r => string.Join(",", r)));

        return CreateTab(item.Name, table, key, r => SelectField(index, r), (r, column) => ConfigureField(item, r, column));
    }

    private static bool IsInstructionArray(PlayheadMemoryViewModel owner, LayoutObject item)
    {
        var layout = owner.History.Store.Layout;

        return item.Layout == MemoryTabLayout.Row && layout.IsClass(item.Type, layout.CodeInstruction.Name);
    }

    private static bool IsExecutor(PlayheadMemoryViewModel owner, LayoutObject item)
    {
        var layout = owner.History.Store.Layout;

        return item.Layout == MemoryTabLayout.Column && layout.IsClass(item.Type, layout.Executor.Name);
    }

    private static QueryResultSet InsertDepthColumn(EngineLayout.CodeInstructionLayout code, LayoutObject item, QueryResultSet table)
    {
        var depths = ExpressionStackMap.Map(code, item);

        var count = item.Fields.FindIndex(f => f.Offset == code.StackChangeField.Offset);

        return InsertColumn(table,
                            count < 0 ? table.Columns.Count : count + 2,
                            DepthHeader,
                            [.. depths.Select(d => d.IsKnown ? $"{d.After}" : string.Empty)]);
    }

    private MemoryObjectTab CreateStackTab(PlayheadMemoryViewModel owner, ulong executor, TraceState memory)
    {
        var layout = owner.History.Store.Layout;

        var entry = layout.RowBuffer;

        var stack = owner.History.GetEvaluationStack(executor, owner.Position);

        var slots = LayoutObjectReader.ReadArray(memory,
                                                 EvaluationStackHeader,
                                                 [.. entry.EntryFields],
                                                 stack?.Address ?? 0,
                                                 stack?.SlotCount ?? 0,
                                                 entry.EntryField.Length);

        var table = CreateRowTable(layout,
                                   (slot, pointer) => GetPointerCell(memory, slot, pointer),
                                   slots,
                                   CreateColours(slots.Fields.Count),
                                   GetBytes,
                                   owner.History.GetFunctionLabel,
                                   null,
                                   p => GetTextCell(memory, p),
                                   owner.History.Schema);

        var key = string.Join(";", slots.Rows.Select(r => string.Join(",", r)));

        return CreateTab(EvaluationStackHeader, table, key);
    }

    private void ConfigureField(LayoutObject item, ResultRow<long> row, int column)
    {
        var field = item.Layout == MemoryTabLayout.Row ? column - 1 : (int)row.Id;

        if (Owner is { } owner && field >= 0 && field < item.Fields.Count)
        {
            owner.ConfigureField(item, item.Fields[field]);
        }
    }

    private void SelectRequested()
    {
        if (RequestedAddress is not { } address || Root?.Find(address) is not { } found)
        {
            return;
        }

        var index = Objects.IndexOf(found.Object);

        if (index < 0 || index >= Tabs.Count)
        {
            return;
        }

        RequestedAddress = null;

        var tab = Tabs[index];

        tab.IsSelected = true;

        if (IsFieldRequested)
        {
            tab.SelectedRow = tab.Table?.Rows.FirstOrDefault(r => r.Id == found.Row);
        }
    }

    private void SelectField(int index, ResultRow<long>? row)
    {
        if (Owner is not { } owner || row is not { Id: var id } || index >= Objects.Count)
        {
            return;
        }

        var item = Objects[index];

        var start = (int)(item.Address - Address);

        if (item.Layout == MemoryTabLayout.Row)
        {
            owner.SelectedMarker = null;

            owner.SelectedChangeSpan = new LogRecordAnnotation
            {
                Offset = start + (int)id * item.Stride,
                Length = item.Stride,
                Description = $"{item.Name} {id}",
                OutlineColour = Colors.Red
            };

            return;
        }

        var field = item.Fields[(int)id];

        var position = start + field.Offset;

        owner.SelectedChangeSpan = GetElementOutline(item, field, start);

        owner.SelectedMarker = Markers?.FirstOrDefault(m => m.StartPosition == position && m.Name == field.Name)
                               ?? Markers?.FirstOrDefault(m => m.StartPosition == position && m.Length == field.Length);
    }
}
