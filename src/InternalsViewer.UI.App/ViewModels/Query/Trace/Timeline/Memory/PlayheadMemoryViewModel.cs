using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Hash;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Hash.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Pages;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Sorts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Messages;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Logging;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory.Enums;
using Microsoft.UI;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

public sealed partial class PlayheadMemoryViewModel : ObservableObject
{
    private const string NotYetChanged = "Not Yet Changed";

    private const int BatchTab = 0;

    private const int VectorsTab = 1;

    private const int PageTab = 2;

    private const int GeneratedTab = 3;

    private const int DetailsTab = 4;

    private const int WritesTab = 5;

    private const int ReadsTab = 6;

    private const int LoadInterval = 50;

    private const string ExpressionInstructionBadge = "Expression Instruction";

    private const string OpenMemoryCommand = "Open Memory";

    private const string OpenPageCommand = "Open Page";

    private const string PointerPrefix = "Pointer: ";

    private const string IndirectPrefix = "→ ";

    private const string SnapshotPrefix = " @";

    private static readonly Windows.UI.Color? ExpressionInstructionColour
        = ColourHelpers.FromHex(SymbolCategory.ExpressionEvaluation.GetCategoryMetadata()?.ForegroundColor);

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private byte[]? _data;

    [ObservableProperty]
    private ObservableCollection<Marker>? _markers;

    [ObservableProperty]
    private IReadOnlyList<HexLink>? _links;

    [ObservableProperty]
    private ObservableCollection<HexWatch>? _watches;

    [ObservableProperty]
    private string _objectName = string.Empty;

    [ObservableProperty]
    private string _emptyText = string.Empty;

    [ObservableProperty]
    private int _selectedTab = DetailsTab;

    [ObservableProperty]
    private LogRecordAnnotation? _selectedChangeSpan;

    [ObservableProperty]
    private Marker? _selectedMarker;

    [ObservableProperty]
    private bool _isHexVisible = true;

    [ObservableProperty]
    private bool _isCategoryVisible = true;

    [ObservableProperty]
    private int? _scrollToOffset;

    [ObservableProperty]
    private bool _isHashTableVisible;

    [ObservableProperty]
    private string _hashTableText = string.Empty;

    [ObservableProperty]
    private string _hashTablePartText = string.Empty;

    [ObservableProperty]
    private bool _isSortTableVisible;

    [ObservableProperty]
    private string _sortTableText = string.Empty;

    [ObservableProperty]
    private string _sortTablePartText = string.Empty;

    public PlayheadMemoryViewModel(MemoryHistoryViewModel history)
    {
        History = history;

        Writes = new MemoryWritesViewModel(this);

        Reads = new MemoryReadsViewModel(this);

        References = new MemoryReferencesViewModel(this);

        WorkfilePage = new MemoryPageViewModel(ShowMarkers);

        HexLoader = new PlayheadLoader<HexImage?>(TimeSpan.FromMilliseconds(LoadInterval), ApplyHex);
    }

    public event EventHandler<TracePoint>? PlayheadRequested;

    public event EventHandler<MemoryRequest>? MemoryRequested;

    public event EventHandler? Opened;

    public event EventHandler<MemoryFieldRequest>? FieldConfigureRequested;

    public MemoryHistoryViewModel History { get; }

    public MemoryDetailsViewModel Details { get; } = new();

    public MemoryWritesViewModel Writes { get; }

    public MemoryReadsViewModel Reads { get; }

    public MemoryWatchesViewModel WatchList { get; } = new();

    public MemoryReferencesViewModel References { get; }

    public MemoryBatchViewModel Batch { get; } = new();

    public MemoryPageViewModel WorkfilePage { get; }

    public MemoryGeneratedTabViewModel Generated { get; } = new();

    public int Block { get; private set; } = -1;

    public List<ObjectBadge> Badges { get; private set; } = [];

    public TracePosition Position => Playhead ?? OpenedAt;

    public string Title => IsSnapshot ? $"{BaseTitle}{SnapshotPrefix}{TracePositionText.GetHexText(Position)}" : BaseTitle;

    public bool IsSnapshot { get; private set; }

    public IPlayheadChart? Chart { get; set; }

    public ITraceNavigator? Navigator { get; set; }

    private TracePosition OpenedAt { get; set; } = TracePosition.Unknown;

    private string BaseTitle
        => Block >= 0 && History.IsPage(Block) ? $"{ObjectName} 0x{History.Store.Blocks[Block].Address:X16}" : ObjectName;

    private TracePosition? Playhead { get; set; }

    private int WriteCount { get; set; } = -1;

    private PlayheadLoader<HexImage?> HexLoader { get; }

    private List<MemoryChangeRun> Runs { get; set; } = [];

    private List<MemoryChangeRun> ReadRuns { get; set; } = [];

    private List<MemoryHistoryPointer> Pointers { get; set; } = [];

    private ObservableCollection<Marker>? WriterMarkers { get; set; }

    private ObservableCollection<Marker>? ReaderMarkers { get; set; }

    private ulong HashTableGroup { get; set; }

    private TraceHashPart? HashTablePart { get; set; }

    private RowRecordLayout? HashTableLayout { get; set; }

    private ulong SortTableIterator { get; set; }

    private TraceSortPart? SortTablePart { get; set; }

    private (ulong Address, int Length) RequestedAddress { get; set; }

    private IReadOnlyList<string>? RequestedIteratorTabs { get; set; }

    private bool IsDefaultTabPending { get; set; }

    public bool Open(int block, ulong address, TracePosition position)
    {
        if (block < 0 || block >= History.Store.Blocks.Count)
        {
            return false;
        }

        Block = block;

        OpenedAt = position;

        ObjectName = History.GetObjectName(block);

        Badges = History.GetObjectBadges(block);

        RequestedAddress = (address, 1);

        IsLoading = true;

        _ = LoadAsync(block, position);

        return true;
    }

    public void ShowIteratorTab(IReadOnlyList<string> tabs)
    {
        if (IsLoading)
        {
            RequestedIteratorTabs = tabs;

            return;
        }

        if (!Generated.IsAvailable)
        {
            return;
        }

        SelectedTab = GeneratedTab;

        Generated.RequestTab(tabs);
    }

    public void ShowAddress(ulong address, int length = 1) => ShowAddress(address, length, true);

    private void ShowAddress(ulong address, int length, bool isFieldSelected)
    {
        if (IsLoading)
        {
            RequestedAddress = (address, length);

            return;
        }

        if (!IsOpen)
        {
            return;
        }

        var block = History.Store.Blocks[Block];

        var offset = address - block.Address;

        SelectedChangeSpan = length > 1 && offset < (ulong)block.Size
            ? new LogRecordAnnotation { Offset = (int)offset, Length = length, Description = $"0x{address:X16}" }
            : null;

        if (length == 1 && Generated.Select(address, isFieldSelected))
        {
            SelectedTab = GeneratedTab;
        }
    }

    public void Close()
    {
        IsLoading = false;

        RequestedIteratorTabs = null;

        HexLoader.Cancel();

        WatchList.Attach(null);

        References.Clear();

        Batch.Clear();

        WorkfilePage.Clear();

        Generated.Clear();

        HashTableGroup = 0;

        HashTablePart = null;

        IsHashTableVisible = false;

        HashTableText = string.Empty;

        HashTablePartText = string.Empty;

        SortTableIterator = 0;

        SortTablePart = null;

        IsSortTableVisible = false;

        SortTableText = string.Empty;

        SortTablePartText = string.Empty;

        Writes.Clear();

        Reads.Clear();

        Details.Clear();

        Block = -1;

        Data = null;

        WriterMarkers = null;

        ReaderMarkers = null;

        Markers = null;

        Pointers = [];

        Links = null;

        if (Watches is { } watches)
        {
            watches.CollectionChanged -= OnWatchesChanged;
        }

        Watches = null;

        SelectedChangeSpan = null;

        SelectedMarker = null;

        EmptyText = string.Empty;

        IsOpen = false;
    }

    public void RequestPlayhead(TracePoint point)
    {
        if (IsSnapshot)
        {
            Freeze(point.Position);

            return;
        }

        PlayheadRequested?.Invoke(this, point);
    }

    public void Freeze() => Freeze(Position);

    public void Freeze(TracePosition position)
    {
        IsSnapshot = true;

        Playhead = null;

        OpenedAt = position;

        Refresh();

        RefreshBatch();

        RefreshGenerated();

        OnPropertyChanged(nameof(IsSnapshot));

        OnPropertyChanged(nameof(Title));
    }

    public void OpenSnapshot(TracePosition position)
    {
        if (Block >= 0)
        {
            MemoryRequested?.Invoke(this, new MemoryRequest(History.Store.Blocks[Block].Address, 1, position) { IsSnapshot = true });
        }
    }

    public TracePosition GetLiveBefore(TracePosition position)
        => position.Steps > 0
            ? new TracePosition(position.Sequence, position.Steps - 1)
            : Block >= 0 && History.Store.GetWrites(Block) is { Count: > 0 } writes ? writes[^1].Position : position;

    public TraceMemoryWrites? GetUpdates()
    {
        if (!IsOpen)
        {
            return null;
        }

        var block = History.Store.Blocks[Block];

        return new TraceMemoryWrites(History.Store, block.FirstWrite, block.WriteCount);
    }

    public void RequestMemory(ulong address, int length = 1, TracePosition? position = null)
    {
        if (IsSnapshot && position is null && Block >= 0 && History.GetBlock(address, Position) == Block)
        {
            ShowAddress(address, length);

            return;
        }

        MemoryRequested?.Invoke(this, new MemoryRequest(address, length, position));
    }

    public object? GetBufferPageCell(string text, ulong address, TracePosition position)
    {
        if (History.GetBufferPage(address, position) is not { } page)
        {
            return null;
        }

        var label = History.GetBufferPageLabel(page);

        return History.IsQueryDatabase(page)
            ? new ActionLinks([new ActionLink(text, () => Navigator?.OpenBufferPage(page))]) { Suffix = label }
            : $"{text}  {label}";
    }

    public object GetPointerCell(ulong pointer) => GetPointerCell(pointer, null);

    public string? GetBitmapText(ulong address, int bitCount) => History.GetBitmapText(address, bitCount, Position);

    public object GetOperandCell(ulong instruction, ulong index)
    {
        var text = $"{(int)(uint)index}";

        if (History.GetInstructionOperand(instruction, Position) is not { } operand)
        {
            return text;
        }

        return new ActionLinks([new ActionLink(text, () => RequestMemory(operand))])
        {
            Suffix = History.GetPointerTarget(operand, Position),
            ObjectBadges = GetTargetBadges(History.GetBlock(operand, Position))
        };
    }

    public object GetPointerCell(ulong pointer, string? target)
    {
        var text = $"0x{pointer:X16}";

        if (pointer == 0)
        {
            return text;
        }

        if (History.GetBlock(pointer, Position) < 0)
        {
            if (GetBufferPageCell(text, pointer, Position) is { } page)
            {
                return page;
            }

            if (GetFreedCell(text, pointer) is { } freed)
            {
                return freed;
            }

            if (History.GetUntrackedLabel(pointer, Position) is not { } label)
            {
                return text;
            }

            var isInstruction = History.IsExpressionInstruction(pointer);

            return new ActionLinks([])
            {
                Prefix = text,
                Suffix = label,
                Badges = isInstruction ? [ExpressionInstructionBadge] : [],
                BadgeColour = isInstruction ? ExpressionInstructionColour : null
            };
        }

        if (target is null && History.GetPointerArray(pointer, Position) is [{ Block: >= 0 and var innerBlock, Value: var inner }])
        {
            return new ActionLinks([new ActionLink(text, () => RequestMemory(pointer)),
                                    new ActionLink($"{IndirectPrefix}0x{inner:X16}", () => RequestMemory(inner))])
            {
                Suffix = History.GetPointerDetail(inner) ?? History.GetPointerTarget(inner, Position),
                IsChained = true,
                ObjectBadges = GetTargetBadges(innerBlock)
            };
        }

        if (target is null && History.GetPointerArray(pointer, Position) is { Count: > 1 } array)
        {
            return new ActionLinks([new ActionLink(text, () => RequestMemory(pointer))])
            {
                Targets = [.. array.Select(GetTargetLink)]
            };
        }

        return new ActionLinks([new ActionLink(text, () => RequestMemory(pointer))])
        {
            Suffix = target ?? History.GetPointerTarget(pointer, Position),
            ObjectBadges = GetTargetBadges(History.GetBlock(pointer, Position))
        };
    }

    private List<ObjectBadge> GetTargetBadges(int block) => block != Block ? GetBadges(block) : [];

    private List<ObjectBadge> GetBadges(int block) => IsCategoryVisible && block >= 0 ? History.GetObjectBadges(block) : [];

    private ActionLinks? GetFreedCell(string text, ulong pointer)
        => History.GetFreedBlock(pointer, Position) is { } freed
            ? new ActionLinks([new ActionLink(text, () => RequestMemory(pointer, 1, freed.Position))])
            {
                Suffix = History.GetFreedLabel(freed.Block, pointer),
                ObjectBadges = GetBadges(freed.Block)
            }
            : null;

    partial void OnIsCategoryVisibleChanged(bool value) => RefreshGenerated();

    partial void OnIsHexVisibleChanged(bool value) => Generated.IsOffsetVisible = value;

    public void OpenPointer(MemoryHistoryPointer pointer)
    {
        if (pointer.Page is { } page)
        {
            Navigator?.OpenBufferPage(page);
        }
        else
        {
            RequestMemory(pointer.Value);
        }
    }

    private ActionLink GetTargetLink(MemoryHistoryPointer pointer)
        => new(History.GetPointerName(pointer, Position), () => OpenPointer(pointer));

    public void OpenHashTable()
    {
        if (HashTableGroup != 0)
        {
            Navigator?.OpenHashTable(HashTableGroup, HashTablePart);
        }
    }

    public void OpenSortTable()
    {
        if (SortTableIterator != 0)
        {
            Navigator?.OpenSortTable(SortTableIterator, SortTablePart);
        }
    }

    public void GoToWrite(int index)
    {
        if (GetWritePoint(index) is { } point)
        {
            RequestPlayhead(point);
        }
    }

    public void ShowWriteCallStack(int index)
    {
        if (GetWritePoint(index) is { } point)
        {
            Navigator?.ShowCallStack(point);
        }
    }

    public void StepWrite(bool isForward) => Writes.Step(isForward, Playhead ?? OpenedAt);

    public void SelectWrite(int index)
    {
        if (!IsOpen || index < 0 || index >= History.Store.Blocks[Block].WriteCount)
        {
            return;
        }

        var write = History.Store.GetWrite(History.Store.Blocks[Block].FirstWrite + index);

        GoToWrite(index);

        SelectedChangeSpan = new LogRecordAnnotation
        {
            Offset = write.Offset,
            Length = write.Length,
            Description = History.GetWriterLabel(write.ReplayNodeIndex),
            OutlineColour = GetCategoryColour(write.ReplayNodeIndex)
        };
    }

    public void PinRange(int offset, int length)
    {
        if (Watches is not { } watches || length <= 0)
        {
            return;
        }

        foreach (var watch in watches)
        {
            if (watch.Offset == offset && watch.Length == length && watch.DataType is null)
            {
                return;
            }
        }

        watches.Add(new HexWatch(offset, length));
    }

    public void ShowWrites(string? function, ulong? address)
    {
        Writes.SetFilters(function, address);

        SelectedTab = WritesTab;
    }

    public void ShowReads(string? function, ulong? address)
    {
        Reads.SetFilters(function, address);

        SelectedTab = ReadsTab;
    }

    public void ClearSelection() => SelectedChangeSpan = null;

    public void GoToRead(int index)
    {
        if (GetReadIndex(index) is { } read)
        {
            RequestPlayhead(History.Store.GetReadPoint(read));
        }
    }

    public void ShowReadCallStack(int index)
    {
        if (GetReadIndex(index) is { } read)
        {
            Navigator?.ShowCallStack(History.Store.GetReadPoint(read));
        }
    }

    public void SelectRead(int index)
    {
        if (GetReadIndex(index) is not { } found)
        {
            return;
        }

        var read = History.Store.GetRead(found);

        GoToRead(index);

        SelectedChangeSpan = new LogRecordAnnotation
        {
            Offset = read.Offset,
            Length = read.Length,
            Description = History.GetWriterLabel(read.ReplayNodeIndex),
            OutlineColour = GetReadColour(read.ReplayNodeIndex)
        };
    }

    public void MarkRead(int? index)
        => MarkPosition(index is { } wanted && GetReadIndex(wanted) is { } found ? History.Store.GetReadPoint(found) : null);

    public Windows.UI.Color GetReadColour(int replayNodeIndex)
    {
        var colour = GetCategoryColour(replayNodeIndex);

        return Windows.UI.Color.FromArgb(colour.A,
                                         (byte)(colour.R + (255 - colour.R) / 2),
                                         (byte)(colour.G + (255 - colour.G) / 2),
                                         (byte)(colour.B + (255 - colour.B) / 2));
    }

    public void ConfigureField(int offset, int length)
    {
        if (!IsOpen || offset < 0 || length <= 0)
        {
            return;
        }

        var layout = History.Store.Layout;

        var address = History.Store.Blocks[Block].Address + (ulong)offset;

        if (Generated.FindObject(address) is { Type.Length: > 0 } item)
        {
            RequestField(item.Type, (int)(address - item.Address), length, item.Fields);

            return;
        }

        var type = History.GetLayoutType(Block) ?? History.GetCreatedTypeName(Block) ?? string.Empty;

        RequestField(type, offset, length, layout.GetFields(type));
    }

    public void ConfigureField(LayoutObject item, MemoryField field) => RequestField(item.Type, field.Offset, field.Length, [field]);

    public void ReloadLayout()
    {
        if (!IsOpen)
        {
            return;
        }

        Generated.Load(this);

        SelectedTab = GeneratedTab;

        RefreshGenerated();
    }

    public void ReloadNames()
    {
        if (!IsOpen)
        {
            return;
        }

        History.ClearNames();

        ObjectName = History.GetObjectName(Block);

        OnPropertyChanged(nameof(Title));

        Details.Load(this);

        Generated.Load(this);

        RefreshGenerated();
    }

    public void RefreshScope()
    {
        if (!IsOpen)
        {
            return;
        }

        Writes.Load();

        Reads.Load();
    }

    public void ShowAccessesAt(int offset)
    {
        if (!IsOpen || offset < 0 || offset >= History.Store.Blocks[Block].Size)
        {
            return;
        }

        SelectedChangeSpan = null;

        var isRead = SelectedTab == ReadsTab;

        var runs = isRead ? ReadRuns : Runs;

        if (runs.FindIndex(r => r.Start <= offset && offset <= r.End) is not (>= 0 and var index))
        {
            return;
        }

        var function = runs[index].State == MemoryChangeState.Pending ? null : History.GetWriterLabel(runs[index].ReplayNodeIndex);

        var address = History.Store.Blocks[Block].Address + (ulong)offset;

        if (isRead)
        {
            ShowReads(function, address);
        }
        else
        {
            ShowWrites(function, address);
        }
    }

    public void MarkPosition(TracePoint? point) => Chart?.MarkPositions(point is { } marked ? [marked] : null);

    public void MarkWrite(int? index)
    {
        var block = IsOpen ? History.Store.Blocks[Block] : null;

        MarkPosition(block is not null && index is { } wanted && wanted >= 0 && wanted < block.WriteCount
                         ? History.Store.GetPoint(block.FirstWrite + wanted)
                         : null);
    }

    public void MarkReader(string? label)
    {
        if (Chart is not { } chart)
        {
            return;
        }

        if (label is null || !IsOpen)
        {
            chart.MarkPositions(null);

            return;
        }

        var store = History.Store;

        var (first, count) = store.GetReadRange(Block);

        var points = new List<TracePoint>();

        for (var index = first; index < first + count; index++)
        {
            if (History.GetWriterLabel(store.GetRead(index).ReplayNodeIndex) == label)
            {
                points.Add(store.GetReadPoint(index));
            }
        }

        chart.MarkPositions([.. points]);
    }

    public void MarkWriter(string? label)
    {
        if (Chart is not { } chart)
        {
            return;
        }

        if (label is null || !IsOpen)
        {
            chart.MarkPositions(null);

            return;
        }

        var store = History.Store;

        var first = store.Blocks[Block].FirstWrite;

        var writes = store.GetWrites(Block);

        var points = new List<TracePoint>();

        for (var index = 0; index < writes.Count; index++)
        {
            if (History.GetWriterLabel(writes[index].ReplayNodeIndex) == label)
            {
                points.Add(store.GetPoint(first + index));
            }
        }

        chart.MarkPositions([.. points]);
    }

    public Windows.UI.Color GetCategoryColour(int replayNodeIndex) => History.GetCategoryColour(replayNodeIndex);

    private void RequestField(string type, int offset, int length, IReadOnlyList<MemoryField> fields)
    {
        var layout = History.Store.Layout;

        var existing = fields.FirstOrDefault(f => f.Offset == offset);

        var kind = existing is not null
            ? UserLayoutFile.GetKind(existing)
            : length == sizeof(ulong) ? UserLayoutFile.PointerKind : UserLayoutFile.NumberKind;

        IReadOnlyList<string> types = layout.GetClassNames(type) is { Count: > 0 } chain ? chain : [type];

        var name = existing?.Name ?? string.Empty;

        FieldConfigureRequested?.Invoke(this, new MemoryFieldRequest(layout, type, types, offset, length, name, kind, 1));
    }

    partial void OnSelectedTabChanged(int value)
    {
        if (value is not (WritesTab or ReadsTab))
        {
            SelectedChangeSpan = null;
        }

        SelectedMarker = null;

        if (value is BatchTab or VectorsTab)
        {
            RefreshBatch();
        }

        RefreshPage();

        RefreshGenerated();

        ApplyMarkers();
    }

    private void ShowMarkers(int? offset)
    {
        if (offset is { } scroll)
        {
            ScrollToOffset = scroll;
        }

        ApplyMarkers();
    }

    private void OnWatchesChanged(object? sender, NotifyCollectionChangedEventArgs e) => Writes.Load();

    private async Task LoadAsync(int block, TracePosition position)
    {
        try
        {
            var history = History;

            var match = await Task.Run(() => FindHashTable(history, block, position));

            if (!IsLoading || Block != block)
            {
                return;
            }

            IsLoading = false;

            Load(match);

            Opened?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            IsLoading = false;

            await WeakReferenceMessenger.Default.Send(new ExceptionMessage(exception) { Message = "Exception loading memory" });
        }
    }

    private void Load(HashTableMatch match)
    {
        WriteCount = -1;

        Links = null;

        References.Clear();

        Watches = History.GetWatches(Block);

        Watches.CollectionChanged += OnWatchesChanged;

        IsOpen = true;

        SelectedChangeSpan = null;

        SelectedMarker = null;

        Refresh();

        Details.Load(this);

        Writes.Load();

        Reads.Load();

        WatchList.Attach(Watches);

        Batch.Load(this);

        ApplyHashTable(match);

        FindSortTable();

        WorkfilePage.Load(History, Block, HashTableLayout);

        Generated.Load(this);

        ApplyMarkers();

        IsDefaultTabPending = true;

        SelectFirstTab();

        RefreshBatch();

        RefreshGenerated();

        ShowAddress(RequestedAddress.Address, RequestedAddress.Length, false);

        if (RequestedIteratorTabs is { } tabs)
        {
            RequestedIteratorTabs = null;

            ShowIteratorTab(tabs);
        }
    }

    private static HashTableMatch FindHashTable(MemoryHistoryViewModel history, int block, TracePosition openedAt)
    {
        var (group, found, table, position) = history.CallStore is { } calls
            ? FindHashTablePart(history, calls, block, openedAt)
            : (0, null, null, default);

        var layout = found is { Type: TraceHashPartType.WorkfilePage } && table is not null
            ? GetHashTableLayout(history, table, position)
            : null;

        return new HashTableMatch(group, found, layout);
    }

    private void ApplyHashTable(HashTableMatch match)
    {
        (HashTableGroup, HashTablePart, HashTableLayout) = (match.Group, match.Part, match.Layout);

        IsHashTableVisible = HashTableGroup != 0;

        HashTableText = IsHashTableVisible ? $"0x{HashTableGroup:X16}" : string.Empty;

        HashTablePartText = HashTablePart is { } part ? HashTablePartLabel.GetText(part) : string.Empty;
    }

    private void FindSortTable()
    {
        var store = History.Store;

        var block = store.Blocks[Block];

        var iterator = block.Iterator != 0 ? block.Iterator : block.Address;

        var found = (TraceSortPart?)null;

        if (store.GetBlock(iterator, OpenedAt) is >= 0 and var iteratorBlock
            && store.Blocks[iteratorBlock] is { } info
            && info.Address == iterator
            && History.AddressMap.GetLabel(info.Address, info.FromPosition, info.ToPosition) == TraceSortTableReader.IteratorClass)
        {
            var pages = TraceSortTableReader.GetPages(store, History.AddressMap, iterator);

            var writes = store.GetWrites(Block);

            List<TracePosition> positions = writes.Count > 0
                ? [OpenedAt, block.FromPosition, writes[^1].Position]
                : [OpenedAt, block.FromPosition];

            foreach (var position in positions)
            {
                var table = TraceSortTableReader.Read(store, pages, iterator, position);

                if (table?.FindPart(block.Address, block.Size) is { } part)
                {
                    found = part;

                    break;
                }
            }
        }

        (SortTableIterator, SortTablePart) = found is null ? (0UL, null) : (iterator, found);

        IsSortTableVisible = SortTableIterator != 0;

        SortTableText = IsSortTableVisible ? $"0x{SortTableIterator:X16}" : string.Empty;

        SortTablePartText = SortTablePart is { } shown ? shown.Type.GetDescription() : string.Empty;
    }

    private static RowRecordLayout? GetHashTableLayout(MemoryHistoryViewModel history, TraceHashTable table, TracePosition position)
    {
        if (table.Columns.Count == 0)
        {
            return null;
        }

        var groups = TraceHashTableReader.GetIteratorGroups(history.Store, history.AddressMap, table.Iterator, position);

        var slot = groups.Find(g => g.Group == table.Group).Slot;

        return history.GetWorkfileLayout(table.Iterator,
                                         [.. table.Columns.Select(c => c.Binding)],
                                         slot / TraceHashTableLayout.GroupsPerSide == 1);
    }

    private static (ulong Group, TraceHashPart? Part, TraceHashTable? Table, TracePosition Position) FindHashTablePart(
        MemoryHistoryViewModel history,
        TraceCallStore calls,
        int index,
        TracePosition openedAt)
    {
        var block = history.Store.Blocks[index];

        foreach (var group in TraceHashTableReader.GetGroups(calls))
        {
            var accesses = TraceHashTableReader.GetAccesses(calls, group);

            List<TracePosition> positions = accesses.Count > 0 ? [openedAt, accesses[^1].Position] : [openedAt];

            foreach (var position in positions)
            {
                if (TraceHashTableReader.Read(history.Store, group, position) is { } table
                    && table.FindPart(block.Address, block.Size) is { } part)
                {
                    return (group, part, table, position);
                }
            }
        }

        return (0, null, null, default);
    }

    private TracePoint? GetWritePoint(int index)
        => IsOpen && index >= 0 && index < History.Store.Blocks[Block].WriteCount
            ? History.Store.GetPoint(History.Store.Blocks[Block].FirstWrite + index)
            : null;

    private int? GetReadIndex(int index)
    {
        if (!IsOpen)
        {
            return null;
        }

        var (first, count) = History.Store.GetReadRange(Block);

        return index >= 0 && index < count ? first + index : null;
    }

    public void GoToChange(int offset, bool isForward)
    {
        if (!IsOpen)
        {
            return;
        }

        var store = History.Store;

        var writes = store.GetWrites(Block);

        var position = Playhead ?? OpenedAt;

        var index = isForward
            ? MemoryChangeNavigation.GetNextChange(writes, offset, position)
            : MemoryChangeNavigation.GetPreviousChange(writes, offset, position);

        GoToWrite(index);
    }

    public void SetPlayhead(TracePosition? position)
    {
        if (IsSnapshot || (position is not null && position == Playhead))
        {
            return;
        }

        Playhead = position;

        Refresh();

        RefreshBatch();

        RefreshGenerated();
    }

    private void Refresh()
    {
        if (!IsOpen)
        {
            return;
        }

        var store = History.Store;

        var position = Playhead ?? OpenedAt;

        var isLive = store.IsLive(Block, position);

        var count = isLive ? store.GetWriteCount(Block, position) : -1;

        if (count == WriteCount)
        {
            return;
        }

        WriteCount = count;

        if (!isLive)
        {
            HexLoader.Cancel();

            Data = null;

            WriterMarkers = null;

            ReaderMarkers = null;

            Markers = null;

            Runs = [];

            ReadRuns = [];

            Pointers = [];

            Links = null;

            References.SetPointers([]);

            WatchList.Refresh(null);

            WorkfilePage.SetData(null);

            RefreshPage();

            return;
        }

        var block = Block;

        var history = History;

        HexLoader.Request(() => ReadHex(history, block, count, position));
    }

    private static HexImage? ReadHex(MemoryHistoryViewModel history, int block, int count, TracePosition position)
    {
        var store = history.Store;

        var image = store.GetImage(block, count - 1);

        return new HexImage(image.Data,
                            MemoryChangeRuns.GetRuns(store.GetWrites(block), count, image.Data.Length),
                            MemoryChangeRuns.GetReadRuns(store.GetReads(block), position, image.Data.Length),
                            MemoryHistoryPointerReader.Find(store, history.BufferPool, block, image, count, position));
    }

    private List<HexLink> GetLinks(List<MemoryHistoryPointer> pointers)
    {
        var links = new List<HexLink>();

        foreach (var (offset, value, block, page) in pointers)
        {
            if (block >= 0)
            {
                var target = History.GetPointerTarget(value, Position) ?? $"0x{value:X16}";

                links.Add(new HexLink(offset,
                                      MemoryHistoryPointerReader.PointerSize,
                                      PointerPrefix + target,
                                      OpenMemoryCommand,
                                      () => RequestMemory(value)));
            }
            else if (page is { } reference && History.IsQueryDatabase(reference))
            {
                links.Add(new HexLink(offset,
                                      MemoryHistoryPointerReader.PointerSize,
                                      PointerPrefix + History.GetBufferPageLabel(reference),
                                      OpenPageCommand,
                                      () => Navigator?.OpenBufferPage(reference)));
            }
        }

        return links;
    }

    private void ApplyHex(HexImage? hex)
    {
        if (!IsOpen || hex is null)
        {
            return;
        }

        if (Data is not { } shown || !hex.Data.AsSpan().SequenceEqual(shown))
        {
            Data = hex.Data;

            WatchList.Refresh(Data);

            Generated.Refresh(hex.Pointers);

            SelectAvailableTab();

            WorkfilePage.SetData(Data);

            RefreshPage();
        }

        if (WriterMarkers is null || !hex.Runs.SequenceEqual(Runs))
        {
            Runs = hex.Runs;

            WriterMarkers = new ObservableCollection<Marker>(GetChangeMarkers(hex.Runs));
        }

        if (ReaderMarkers is null || !hex.ReadRuns.SequenceEqual(ReadRuns))
        {
            ReadRuns = hex.ReadRuns;

            ReaderMarkers = new ObservableCollection<Marker>(GetChangeMarkers(hex.ReadRuns));
        }

        if (Links is null || !hex.Pointers.SequenceEqual(Pointers))
        {
            Pointers = hex.Pointers;

            Links = GetLinks(hex.Pointers);

            References.SetPointers(hex.Pointers);
        }

        if (IsDefaultTabPending)
        {
            IsDefaultTabPending = false;

            SelectFirstTab();
        }

        ApplyMarkers();
    }

    private void ApplyMarkers()
    {
        var markers = SelectedTab switch
        {
            BatchTab when Batch.FieldMarkers is { } fields => fields,
            PageTab when WorkfilePage.IsAvailable => WorkfilePage.Markers,
            GeneratedTab when Generated.Markers is { } fields => fields,
            ReadsTab => ReaderMarkers,
            _ => WriterMarkers
        };

        if (!ReferenceEquals(Markers, markers))
        {
            Markers = markers;
        }
    }

    private bool IsTabAvailable(int tab) => tab switch
    {
        BatchTab => Batch.IsAvailable,
        VectorsTab => Batch.IsVectorsAvailable,
        PageTab => WorkfilePage.IsAvailable,
        GeneratedTab => Generated.IsAvailable,
        _ => true
    };

    private void SelectFirstTab()
    {
        if (!IsTabAvailable(SelectedTab) || SelectedTab == DetailsTab)
        {
            SelectedTab = GetFirstTab();
        }
    }

    private void SelectAvailableTab()
    {
        if (!IsTabAvailable(SelectedTab))
        {
            SelectedTab = GetFirstTab();
        }
    }

    private int GetFirstTab()
    {
        for (var tab = BatchTab; tab < DetailsTab; tab++)
        {
            if (IsTabAvailable(tab))
            {
                return tab;
            }
        }

        return DetailsTab;
    }

    private void RefreshPage()
    {
        if (IsOpen && SelectedTab == PageTab)
        {
            WorkfilePage.Refresh();
        }
    }

    private void RefreshBatch()
    {
        if (IsOpen && SelectedTab is BatchTab or VectorsTab)
        {
            Batch.Refresh(Position);
        }
    }

    private void RefreshGenerated()
    {
        if (IsOpen && SelectedTab == GeneratedTab)
        {
            Generated.Refresh(Pointers);

            SelectAvailableTab();

            ApplyMarkers();
        }
    }

    private IEnumerable<Marker> GetChangeMarkers(List<MemoryChangeRun> runs)
    {
        foreach (var run in runs)
        {
            var isPending = run.State == MemoryChangeState.Pending;

            var category = isPending ? null : (Windows.UI.Color?)GetCategoryColour(run.ReplayNodeIndex);

            yield return new Marker
            {
                Name = isPending ? NotYetChanged : History.GetWriterLabel(run.ReplayNodeIndex),
                StartPosition = run.Start,
                EndPosition = run.End,
                BackColour = category is { } colour ? ColourHelpers.Lighten(colour.ToColor()).ToWindowsColor() : Colors.WhiteSmoke,
                MapColour = category,
                ForeColour = Colors.Black
            };
        }
    }

    private sealed record HexImage(byte[] Data,
                                   List<MemoryChangeRun> Runs,
                                   List<MemoryChangeRun> ReadRuns,
                                   List<MemoryHistoryPointer> Pointers);

    private sealed record HashTableMatch(ulong Group, TraceHashPart? Part, RowRecordLayout? Layout);
}
