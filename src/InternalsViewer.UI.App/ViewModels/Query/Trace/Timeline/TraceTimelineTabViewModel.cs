using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.Query.Recording;
using InternalsViewer.UI.App.Controls.Query.Trace.Calls;
using InternalsViewer.UI.App.Controls.Docking;
using InternalsViewer.UI.App.Controls.HexView;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.ViewModels.Docking;
using InternalsViewer.UI.App.ViewModels.Query.Trace.CompilationTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;
using InternalsViewer.UI.App.Views.Query.Trace.CompilationTree;
using InternalsViewer.UI.App.Views.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.Views.Query.Trace.Timeline.Memory;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Plugins.Documents;
using InternalsViewer.UI.Plugins.FullTrace;
using InternalsViewer.UI.Plugins.FullTrace.Menus;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;

public sealed partial class TraceTimelineTabViewModel : ObservableObject, ITraceNavigator, ITracePluginHost, IDisposable
{
    private const double ChartStar = 2;

    private const double PanelStar = 1;

    private const double CommandSpacing = 2;

    private const string CompilationTreeKey = "CompilationTree";

    private const string ExecutionTreeKey = "ExecutionTree";

    private const string TabKeySeparator = ".";

    private const string StepBackGlyph = "";

    private const string StepForwardGlyph = "";

    private const string SnapshotGlyph = "\uE722";

    [ObservableProperty]
    private bool _isCallStackVisible;

    public TraceTimelineTabViewModel(QueryViewModel query)
    {
        Query = query;

        PlayheadStack = new PlayheadCallStackViewModel(query);

        CallStackDocument = new DocumentViewModel("Call Stack",
                                                  PlayheadStack,
                                                  static () => new CallStackControl(),
                                                  keepAlive: true,
                                                  key: "CallStack",
                                                  persist: false,
                                                  commandsFactory: CreateCallStackCommands);

        Query.Layout.Dock.DocumentClosed += OnQueryDocumentClosed;

        Query.Layout.Dock.DocumentActivated += OnQueryDocumentActivated;

        Query.Layout.Dock.SelectionChanged += OnQueryDockChanged;

        Query.Layout.Dock.LayoutChanged += OnQueryDockLayoutChanged;
    }

    public event EventHandler<TracePoint>? PlayheadRequested;

    public event EventHandler<bool>? PlayRequested;

    public event EventHandler<int?>? MemoryHighlightRequested;

    public PlayheadCallStackViewModel PlayheadStack { get; }

    public IPlayheadChart? Chart
    {
        get;
        set
        {
            field = value;

            PlayheadStack.Chart = value;

            value?.ShowMemoryUpdates((ShownMemory?.Content as PlayheadMemoryViewModel)?.GetUpdates(), ShownMemory?.Title);

            foreach (var document in MemoryDocuments)
            {
                ((PlayheadMemoryViewModel)document.Content).Chart = value;
            }
        }
    }

    public TracePosition? Playhead { get; private set; }

    public ITraceTimelineController? Controller { get; set; }

    public TraceViewRange? ViewRange => Chart?.GetViewRange();

    public TraceResult? Trace => Query.CurrentRun?.ExtraOf<TraceResult>();

    public TimeTravelTraceFile? TraceFile => Query.TraceFile;

    private QueryViewModel Query { get; }

    private DocumentViewModel CallStackDocument { get; }

    private List<DocumentViewModel> MemoryDocuments { get; } = [];

    private List<DocumentViewModel> BottomDocuments { get; } = [];

    private List<DocumentViewModel> StructureDocuments { get; } = [];

    private List<DocumentViewModel> PluginDocuments { get; } = [];

    private Dictionary<string, DocumentViewModel> TreeDocuments { get; } = [];

    private List<(DocumentViewModel Document, SnapshotTreeViewModel Owner, SnapshotTreeTab Tab)> TabDocuments { get; } = [];

    private int TabCount { get; set; }

    private DocumentViewModel? LastActivatedMemory { get; set; }

    private DocumentViewModel? ShownMemory { get; set; }

    private bool IsTimelinePlaying { get; set; }

    private bool IsPlaying => IsTimelinePlaying || Query.IsGuidePlaying;

    public void ShowCallStack()
    {
        IsCallStackVisible = true;

        Query.Layout.Dock.Activate(CallStackDocument);
    }

    public void ShowCallStackBelow(SnapshotTreeViewModel tree)
    {
        var dock = Query.Layout.Dock;

        if (!dock.Contains(CallStackDocument)
            && TreeDocuments.Values.FirstOrDefault(d => ReferenceEquals(d.Content, tree)) is { } document
            && dock.Contains(document))
        {
            Query.Layout.RegisterDocument(CallStackDocument.Key, CallStackDocument);

            BottomDocuments.Remove(CallStackDocument);

            dock.DockBelow(CallStackDocument, document);
        }

        ShowCallStack();
    }

    public void CloseCallStack()
    {
        PlayheadStack.Clear();

        IsCallStackVisible = false;
    }

    public void RequestPlayhead(TracePoint point)
    {
        if (Query.IsOutsideCrop(point.Position))
        {
            Query.QueryOptions.CropToQuery = false;
        }

        PlayheadRequested?.Invoke(this, point);
    }

    public void MovePlayhead(TracePoint point) => RequestPlayhead(point);

    public void SelectMemoryWrite(int write)
    {
        foreach (var memory in MemoryDocuments.Select(d => d.Content).OfType<PlayheadMemoryViewModel>())
        {
            memory.SelectStoreWrite(write);
        }
    }

    public void SetPlaying(bool isPlaying)
    {
        if (!isPlaying && Query.IsGuidePlaying)
        {
            Query.GuidePlayback.Stop();
        }

        PlayRequested?.Invoke(this, isPlaying);
    }

    public void ZoomToCall(CallTreeNode node, int callIndex)
    {
        if (Query.IsOutsideCrop(node))
        {
            Query.QueryOptions.CropToQuery = false;
        }

        PlayheadStack.RequestChart(c => c.ZoomToCall(node, callIndex));
    }

    public void ShowCallStack(TracePoint point)
    {
        Query.Layout.ShowTraceTimeline();

        RequestPlayhead(point);

        ShowCallStack();
    }

    public void FindInCallTree(CallTreeNode node, int callIndex) => Query.OpenCallTree(node, callIndex);

    public void FindReferences(ulong value)
    {
        Query.Layout.ShowCallTree();

        Query.CallTreeTab.FindReferences(value);
    }

    public void Search(string text)
    {
        Query.Layout.ShowTraceTimeline();

        Controller?.Search(text);
    }

    public void OpenBufferPage(TraceBufferReference reference)
    {
        if (!Query.MemoryHistory.IsQueryDatabase(reference))
        {
            return;
        }

        if (reference.IsBuffer)
        {
            Query.OpenPage(reference.Page);
        }
        else
        {
            Query.OpenPageAtOffset(reference.Page, reference.Offset);
        }
    }

    public void OpenPage(PageAddress pageAddress) => Query.OpenPage(pageAddress);

    public void OpenMemory(int block, ulong address, TracePosition position, int length = 1)
    {
        if (FindLiveMemory(block) is { } existing)
        {
            ShowAtBottom(existing);

            (existing.Content as PlayheadMemoryViewModel)?.ShowAddress(address, length);

            LastActivatedMemory = existing;

            ShowActiveMemoryUpdates();

            return;
        }

        if (CreateMemory(block, address, position) is not { } memory)
        {
            return;
        }

        if (length > 1)
        {
            memory.ShowAddress(address, length);
        }

        memory.SetPlayhead(Query.IsOutsideCrop(position) ? null : Playhead);

        AddMemoryDocument(memory, block);
    }

    public bool OpenMemoryAt(ulong address)
    {
        var history = Query.MemoryHistory;

        foreach (var position in new[] { Playhead, Query.TraceTimeline?.End.Position })
        {
            if (position is not { } at)
            {
                continue;
            }

            if (history.GetBlock(address, at) is >= 0 and var block)
            {
                Query.Layout.ShowTraceTimeline();

                OpenMemory(block, address, at);

                return true;
            }

            if (history.GetFreedBlock(address, at) is { } freed)
            {
                Query.Layout.ShowTraceTimeline();

                OpenMemory(freed.Block, address, freed.Position);

                return true;
            }

            if (history.GetBufferPage(address, at) is { } page && history.IsQueryDatabase(page))
            {
                OpenBufferPage(page);

                return true;
            }
        }

        return false;
    }

    public void OpenMemorySnapshot(int block, ulong address, TracePosition position)
    {
        if (CreateMemory(block, address, position) is not { } memory)
        {
            return;
        }

        memory.Freeze(position);

        AddMemoryDocument(memory, block);
    }

    public void HighlightMemory(int? block) => MemoryHighlightRequested?.Invoke(this, block);

    public void OpenCompilationTree() => ShowCompilationTree(true);

    public void OpenExecutionTree() => ShowExecutionTrace(true);

    public CompilationTreeViewModel ShowCompilationTree(bool isActivating)
        => ShowTree(CompilationTreeKey,
                    isActivating,
                    CreateCompilationTree,
                    static () => new CompilationTreeView(),
                    static () => new CompilationTreeTabCommands());

    public ExecutionTraceViewModel ShowExecutionTrace(bool isActivating)
        => ShowTree(ExecutionTreeKey,
                    isActivating,
                    () => CreateExecutionTrace(null, null),
                    static () => new ExecutionTraceView(),
                    static () => new ExecutionTraceTabCommands());

    public List<SnapshotTreeViewModel> GetTrees() => [.. TreeDocuments.Values.Select(d => (SnapshotTreeViewModel)d.Content)];

    public void SetTraceLoading(bool isLoading, string? status)
    {
        foreach (var tree in GetTrees())
        {
            tree.SetTraceLoading(isLoading, status);
        }
    }

    public void OpenHashTable(ulong group, TraceHashPart? part)
    {
        OpenHashTable(group, -1, -1, isBelowPlan: false);

        if (part is { } found && FindHashTable(group)?.Content is MemoryHashTableViewModel table)
        {
            table.ShowPart(group, found);
        }
    }

    public void OpenHashTable(ulong group, int partition, int bucket, bool isBelowPlan)
    {
        if (FindHashTable(group) is not { } document)
        {
            var table = new MemoryHashTableViewModel(Query.MemoryHistory, group, Playhead ?? TracePosition.Unknown, this);

            table.SetPlayhead(Playhead);

            document = new DocumentViewModel(table.Title,
                                             table,
                                             static () => new MemoryStructureView(),
                                             keepAlive: true,
                                             key: table.Key,
                                             persist: false)
            {
                MinWidth = HexViewControl.StandardWidth
            };

            StructureDocuments.Add(document);
        }

        ShowStructure(document, isBelowPlan);

        if (bucket >= 0)
        {
            ((MemoryHashTableViewModel)document.Content).ShowBucket(group, partition, bucket);
        }
    }

    public void OpenSortTable(ulong iterator, TraceSortPart? part)
    {
        OpenSortTable(iterator, isBelowPlan: false);

        if (part is { } found && FindSortTable(iterator)?.Content is MemorySortTableViewModel table)
        {
            table.ShowPart(found);
        }
    }

    public void OpenSortTable(ulong iterator, bool isBelowPlan)
    {
        if (FindSortTable(iterator) is not { } document)
        {
            var table = new MemorySortTableViewModel(Query.MemoryHistory, iterator, Playhead ?? TracePosition.Unknown, this);

            table.SetPlayhead(Playhead);

            document = new DocumentViewModel(table.Title,
                                             table,
                                             static () => new MemoryStructureView(),
                                             keepAlive: true,
                                             key: table.Key,
                                             persist: false)
            {
                MinWidth = HexViewControl.StandardWidth
            };

            StructureDocuments.Add(document);
        }

        ShowStructure(document, isBelowPlan);
    }

    public List<TraceMenuItem> GetMenuItems(TraceMenuTarget target)
    {
        var items = new List<TraceMenuItem>();

        if (Trace is { } trace
            && TraceHashTableReader.GetCallTarget(trace.MemoryHistory,
                                                  trace.Store.Calls,
                                                  target.Node,
                                                  target.CallIndex) is var (group, location))
        {
            items.Add(new TraceMenuItem("Open Hash Table",
                                        () => OpenHashTable(group, location?.Partition ?? -1, location?.Bucket ?? -1, isBelowPlan: false)));
        }

        if (GetObjectMemory(target) is var (block, address, position))
        {
            items.Add(new TraceMenuItem("Memory View", () => OpenMemory(block, address, position)));
        }

        foreach (var contributor in Query.MenuContributors)
        {
            contributor.AddItems(items, target, this);
        }

        return items;
    }

    public void OpenDocument(string key, Func<IPluginDocument> create)
    {
        if (PluginDocuments.FirstOrDefault(d => d.Key == key) is not { } document)
        {
            var plugin = create();

            document = new DocumentViewModel(plugin.Title, plugin, plugin.CreateView, keepAlive: true, key: key, persist: false);

            Query.Layout.RegisterDocument(key, document);

            PluginDocuments.Add(document);
        }

        ShowPluginDocument(document);
    }

    public void SetTrim(TracePosition? start, TracePosition? end)
    {
        Query.MemoryHistory.SetScope(start, end);

        foreach (var document in MemoryDocuments)
        {
            ((PlayheadMemoryViewModel)document.Content).RefreshScope();
        }
    }

    public void CloseMemory()
    {
        foreach (var document in MemoryDocuments.ToList())
        {
            CloseDocument(document);
        }

        foreach (var (key, document) in TreeDocuments.ToList())
        {
            if (key != ExecutionTreeKey)
            {
                Query.Layout.Close(document);
            }
        }

        foreach (var document in StructureDocuments.ToList())
        {
            CloseDocument(document);
        }
    }

    public void ResetExecutionTrace()
    {
        if (TreeDocuments.TryGetValue(ExecutionTreeKey, out var document))
        {
            ((ExecutionTraceViewModel)document.Content).Reset();
        }
    }

    public void SetTimelinePlaying(bool isPlaying)
    {
        IsTimelinePlaying = isPlaying;

        ShowPlaying();
    }

    public void ShowPlaying()
    {
        foreach (var execution in TreeDocuments.Values.Select(d => d.Content).OfType<ExecutionTraceViewModel>())
        {
            execution.SetPlaying(IsPlaying);
        }
    }

    public void SetPlayhead(TracePosition? position)
    {
        Playhead = position;

        if (position is { } value)
        {
            Query.SetTracePlayhead(value);
        }

        foreach (var document in MemoryDocuments)
        {
            ((PlayheadMemoryViewModel)document.Content).SetPlayhead(position);
        }

        foreach (var document in TreeDocuments.Values)
        {
            ((SnapshotTreeViewModel)document.Content).SetPlayhead(position);
        }

        foreach (var document in StructureDocuments)
        {
            ((MemoryStructureViewModel)document.Content).SetPlayhead(position);
        }
    }

    public void Dispose()
    {
        Query.Layout.Dock.DocumentClosed -= OnQueryDocumentClosed;

        Query.Layout.Dock.DocumentActivated -= OnQueryDocumentActivated;

        Query.Layout.Dock.SelectionChanged -= OnQueryDockChanged;

        Query.Layout.Dock.LayoutChanged -= OnQueryDockLayoutChanged;

        Query.Layout.Close(CallStackDocument);

        RemoveQueryDocument(CallStackDocument);

        CallStackDocument.DisposeView();

        foreach (var document in MemoryDocuments)
        {
            Query.Layout.Close(document);

            RemoveQueryDocument(document);

            DisposeMemory(document);
        }

        MemoryDocuments.Clear();

        BottomDocuments.Clear();

        foreach (var document in StructureDocuments)
        {
            Query.Layout.Close(document);

            Query.Layout.RemoveDocument(document.Key, out _);

            DisposeStructure(document);
        }

        StructureDocuments.Clear();

        foreach (var (treeKey, treeDocument) in TreeDocuments.ToList())
        {
            Query.Layout.Close(treeDocument);

            Query.Layout.RemoveDocument(treeDocument.Key, out _);

            TreeDocuments.Remove(treeKey);

            ReleaseCompilation((SnapshotTreeViewModel)treeDocument.Content);

            DisposeCompilation(treeDocument);
        }

        TabDocuments.Clear();

        foreach (var document in PluginDocuments)
        {
            Query.Layout.Close(document);

            Query.Layout.RemoveDocument(document.Key, out _);

            DisposePluginDocument(document);
        }

        PluginDocuments.Clear();
    }

    partial void OnIsCallStackVisibleChanged(bool value)
    {
        if (value == Query.Layout.Dock.Contains(CallStackDocument))
        {
            return;
        }

        if (value)
        {
            ShowAtBottom(CallStackDocument);
        }
        else
        {
            Query.Layout.Close(CallStackDocument);
        }

        ShowActiveMemoryUpdates();
    }

    private void ShowAtBottom(DocumentViewModel document)
    {
        var dock = Query.Layout.Dock;

        if (dock.Contains(document))
        {
            dock.Activate(document);

            return;
        }

        Query.Layout.RegisterDocument(document.Key, document);

        BottomDocuments.Remove(document);

        if (BottomDocuments.LastOrDefault(dock.Contains) is { } neighbour)
        {
            dock.ShowBeside(document, neighbour);
        }
        else
        {
            dock.DockBottom(document, ChartStar, PanelStar);
        }

        BottomDocuments.Add(document);
    }

    private void CloseDocument(DocumentViewModel document)
    {
        if (Query.Layout.Dock.Contains(document))
        {
            Query.Layout.Close(document);
        }
        else
        {
            OnQueryDocumentClosed(this, document);
        }
    }

    private FrameworkElement CreateCallStackCommands()
        => TabCommands.Panel(CommandSpacing,
                             new DecodeToggle(),
                             TabCommands.Button(TabCommands.Glyph(StepBackGlyph),
                                                "Previous Frame",
                                                (_, _) => PlayheadStack.Step(forward: false)),
                             TabCommands.Button(TabCommands.Glyph(StepForwardGlyph),
                                                "Next Frame",
                                                (_, _) => PlayheadStack.Step(forward: true)));

    private static FrameworkElement CreateMemoryCommands(PlayheadMemoryViewModel memory)
    {
        var snapshot = TabCommands.Button(TabCommands.Glyph(SnapshotGlyph), "Snapshot", (sender, _) =>
        {
            memory.Freeze();

            ((Button)sender).IsEnabled = false;
        });

        snapshot.IsEnabled = !memory.IsSnapshot;

        return TabCommands.Panel(CommandSpacing,
                                 TabCommands.Toggle(TabCommands.Label("Hex"),
                                                    memory.IsHexVisible,
                                                    "Show or hide the hex view",
                                                    (sender, _) => memory.IsHexVisible = TabCommands.IsChecked(sender)),
                                 TabCommands.Toggle(TabCommands.Label("Category"),
                                                    memory.IsCategoryVisible,
                                                    "Show or hide the category badges",
                                                    (sender, _) => memory.IsCategoryVisible = TabCommands.IsChecked(sender)),
                                 TabCommands.Button(TabCommands.Glyph(StepBackGlyph),
                                                    "Previous Update",
                                                    (_, _) => memory.StepWrite(isForward: false)),
                                 TabCommands.Button(TabCommands.Glyph(StepForwardGlyph),
                                                    "Next Update",
                                                    (_, _) => memory.StepWrite(isForward: true)),
                                 snapshot);
    }

    private void OnQueryDockLayoutChanged(object? sender, EventArgs e)
    {
        IsCallStackVisible = Query.Layout.Dock.Contains(CallStackDocument);

        ShowCompilationChanges();
    }

    private void OnQueryDocumentActivated(object? sender, DocumentViewModel? document)
    {
        if (document is null || !MemoryDocuments.Contains(document))
        {
            return;
        }

        LastActivatedMemory = document;

        ShowActiveMemoryUpdates();
    }

    private void ShowActiveMemoryUpdates()
    {
        var shown = MemoryDocuments.Where(d => ReferenceEquals(Query.Layout.Dock.FindGroup(d)?.SelectedDocument, d)).ToList();

        var active = LastActivatedMemory is { } last && shown.Contains(last) ? last : shown.LastOrDefault();

        if (ReferenceEquals(active, ShownMemory))
        {
            return;
        }

        ShownMemory = active;

        Chart?.ShowMemoryUpdates((active?.Content as PlayheadMemoryViewModel)?.GetUpdates(), active?.Title);
    }

    private void OnMemoryPlayheadRequested(object? sender, TracePoint point) => RequestPlayhead(point);

    private void OnMemoryOpened(object? sender, EventArgs e)
    {
        if (sender is PlayheadMemoryViewModel memory && ShownMemory is { } shown && ReferenceEquals(shown.Content, memory))
        {
            Chart?.ShowMemoryUpdates(memory.GetUpdates(), shown.Title);
        }
    }

    private void OnMemoryRequested(object? sender, MemoryRequest request)
    {
        if (sender is not PlayheadMemoryViewModel memory)
        {
            return;
        }

        var position = request.Position ?? memory.Position;

        var block = Query.MemoryHistory.GetBlock(request.Address, position);

        if (block >= 0 && request.IsSnapshot)
        {
            OpenMemorySnapshot(block, request.Address, position);
        }
        else if (block >= 0)
        {
            OpenMemory(block, request.Address, position, request.Length);
        }
    }

    private void OpenCompilationMemory(int block, ulong address, TracePosition position) => OpenMemory(block, address, position);

    private void RemoveQueryDocument(DocumentViewModel document)
    {
        if (Query.Layout.TryGetDocument(document.Key, out var registered) && ReferenceEquals(registered, document))
        {
            Query.Layout.RemoveDocument(document.Key, out _);
        }
    }

    private DocumentViewModel? FindLiveMemory(int block)
        => MemoryDocuments.FirstOrDefault(d => d.Key == GetMemoryKey(block) && d.Content is PlayheadMemoryViewModel { IsSnapshot: false });

    private static string GetMemoryKey(int block) => $"Memory{block}";

    private (int Block, ulong Address, TracePosition Position)? GetObjectMemory(TraceMenuTarget target)
    {
        if (target.Node is not { Frame.Function.ClassName.Length: > 0 } node
            || Query.TraceStore?.GetCall(node, target.CallIndex) is not { } call
            || call.GetValue(ArgumentLayout.ThisSlot) is not ({ } address and not 0))
        {
            return null;
        }

        var block = Query.MemoryHistory.GetBlock(address, call.FromPosition);

        return block >= 0 ? (block, address, call.FromPosition) : null;
    }

    private PlayheadMemoryViewModel? CreateMemory(int block, ulong address, TracePosition position)
    {
        var memory = new PlayheadMemoryViewModel(Query.MemoryHistory);

        if (!memory.Open(block, address, position))
        {
            return null;
        }

        memory.Chart = Chart;

        memory.Navigator = this;

        memory.PlayheadRequested += OnMemoryPlayheadRequested;

        memory.MemoryRequested += OnMemoryRequested;

        memory.Opened += OnMemoryOpened;

        return memory;
    }

    private void AddMemoryDocument(PlayheadMemoryViewModel memory, int block)
    {
        List<DocumentMenuItem> menuItems =
        [
            new("Open Hash Table", memory.OpenHashTable, () => memory.IsHashTableVisible),
            new("Open Sort Table", memory.OpenSortTable, () => memory.IsSortTableVisible),
            new("Duplicate", () => DuplicateMemory(memory), () => memory.IsSnapshot)
        ];

        var document = new DocumentViewModel(memory.Title,
                                             memory,
                                             static () => new TraceTimelineMemoryView(),
                                             keepAlive: true,
                                             key: GetMemoryKey(block),
                                             persist: false,
                                             commandsFactory: () => CreateMemoryCommands(memory))
        {
            MinWidth = HexViewControl.StandardWidth,
            MenuItems = menuItems
        };

        memory.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PlayheadMemoryViewModel.Title))
            {
                document.Title = memory.Title;
            }
        };

        MemoryDocuments.Add(document);

        ShowAtBottom(document);

        LastActivatedMemory = document;

        ShowActiveMemoryUpdates();
    }

    private void DuplicateMemory(PlayheadMemoryViewModel memory)
    {
        if (memory.Block >= 0)
        {
            OpenMemory(memory.Block, Query.MemoryHistory.Store.Blocks[memory.Block].Address, Playhead ?? memory.Position);
        }
    }

    private void OnQueryDocumentClosed(object? sender, DocumentViewModel document)
    {
        BottomDocuments.Remove(document);

        if (MemoryDocuments.Remove(document))
        {
            RemoveQueryDocument(document);

            DisposeMemory(document);

            ShowActiveMemoryUpdates();
        }
        else if (document.Content is SnapshotTreeViewModel closedTree && TreeDocuments.Remove(document.Key))
        {
            ReleaseCompilation(closedTree);

            Query.Layout.RemoveDocument(document.Key, out _);

            DisposeCompilation(document);

            CloseTabs(document, closedTree);
        }
        else if (PluginDocuments.Remove(document))
        {
            Query.Layout.RemoveDocument(document.Key, out _);

            DisposePluginDocument(document);
        }
        else if (StructureDocuments.Remove(document))
        {
            Query.Layout.RemoveDocument(document.Key, out _);

            DisposeStructure(document);
        }
    }

    private static void DisposePluginDocument(DocumentViewModel document)
    {
        document.DisposeView();

        (document.Content as IDisposable)?.Dispose();
    }

    private void ShowPluginDocument(DocumentViewModel document)
    {
        var dock = Query.Layout.Dock;

        if (dock.Contains(document))
        {
            dock.Show(document);
        }
        else if (PluginDocuments.FirstOrDefault(d => d != document && dock.Contains(d)) is { } neighbour)
        {
            dock.ShowBeside(document, neighbour);
        }
        else
        {
            dock.DockBottom(document);
        }
    }

    private DocumentViewModel? FindHashTable(ulong group)
        => StructureDocuments.FirstOrDefault(d => d.Content is MemoryHashTableViewModel table && table.Contains(group));

    private DocumentViewModel? FindSortTable(ulong iterator)
        => StructureDocuments.FirstOrDefault(d => d.Content is MemorySortTableViewModel table && table.Contains(iterator));

    private void ShowStructure(DocumentViewModel document, bool isBelowPlan)
    {
        if (Query.Layout.Dock.Contains(document))
        {
            Query.Layout.Dock.Activate(document);
        }
        else if (isBelowPlan)
        {
            Query.Layout.RegisterDocument(document.Key, document);

            Query.Layout.ShowBelowPlan(document);
        }
        else
        {
            ShowAtBottom(document);
        }
    }

    private static void DisposeStructure(DocumentViewModel document)
    {
        document.DisposeView();

        ((MemoryStructureViewModel)document.Content).Close();
    }

    private void OnQueryDockChanged(object? sender, EventArgs e) => ShowCompilationChanges();

    private void OnCompilationChangesChanged(object? sender, EventArgs e) => ShowCompilationChanges();

    private T ShowTree<T>(string key,
                          bool isActivating,
                          Func<T> create,
                          Func<FrameworkElement> createView,
                          Func<FrameworkElement>? createCommands = null)
        where T : SnapshotTreeViewModel
    {
        if (TreeDocuments.TryGetValue(key, out var existing))
        {
            if (isActivating)
            {
                Query.Layout.Show(existing);
            }

            return (T)existing.Content;
        }

        var tree = create();

        var document = CreateTreeDocument(key, tree, createView, createCommands);

        Query.Layout.ShowBesideTraceTimeline(document);

        TreeDocuments[key] = document;

        ShowCompilationChanges();

        return tree;
    }

    private DocumentViewModel CreateTreeDocument(string key,
                                                 SnapshotTreeViewModel tree,
                                                 Func<FrameworkElement> createView,
                                                 Func<FrameworkElement>? createCommands)
    {
        tree.SetPlayhead(Playhead);

        tree.Refresh();

        var document = new DocumentViewModel(tree.Title,
                                             tree,
                                             createView,
                                             keepAlive: true,
                                             key: key,
                                             persist: false,
                                             commandsFactory: createCommands);

        Query.Layout.RegisterDocument(key, document);

        return document;
    }

    private void OnTabRequested(object? sender, SnapshotTreeTab tab)
    {
        if (sender is not SnapshotTreeViewModel owner)
        {
            return;
        }

        if (TabDocuments.Find(t => t.Tab == tab) is { Document: { } open })
        {
            Query.Layout.Show(open);

            return;
        }

        var dock = Query.Layout.Dock;

        var neighbour = TabDocuments.LastOrDefault(t => t.Owner == owner && dock.Contains(t.Document)).Document
                        ?? TreeDocuments.Values.FirstOrDefault(d => ReferenceEquals(d.Content, owner));

        TabCount++;

        var key = $"{ExecutionTreeKey}{TabKeySeparator}{TabCount}";

        var tree = CreateExecutionTrace(tab, (owner as ExecutionTraceViewModel)?.Breakpoints);

        var document = CreateTreeDocument(key, tree, static () => new ExecutionTraceView(), null);

        if (neighbour is null)
        {
            Query.Layout.Show(document);
        }
        else
        {
            dock.ShowBeside(document, neighbour);
        }

        TreeDocuments[key] = document;

        TabDocuments.Add((document, owner, tab));
    }

    private void CloseTabs(DocumentViewModel document, SnapshotTreeViewModel tree)
    {
        if (TabDocuments.FindIndex(t => t.Document == document) is >= 0 and var index)
        {
            TabDocuments[index].Owner.CloseTab(TabDocuments[index].Tab);

            TabDocuments.RemoveAt(index);
        }

        var children = TabDocuments.Where(t => t.Owner == tree).Select(t => t.Document).ToList();

        TabDocuments.RemoveAll(t => t.Owner == tree);

        foreach (var child in children)
        {
            CloseDocument(child);
        }
    }

    private CompilationTreeViewModel CreateCompilationTree()
    {
        var tree = new CompilationTreeViewModel(Query.MemoryHistory,
                                                this,
                                                OpenCompilationMemory,
                                                Query.Settings,
                                                App.GetService<UserLayoutStore>())
        {
            LayoutLogger = CreateLayoutLogger()
        };

        tree.ChangesChanged += OnCompilationChangesChanged;

        tree.SetConfiguration(CreateConfiguration());

        tree.SetTraceLoading(Query.IsTraceLoading, Query.TraceStatus);

        return tree;
    }

    private static ILogger CreateLayoutLogger() => App.GetService<ILoggerFactory>().CreateLogger<GraphLayout>();

    private ExecutionTraceViewModel CreateExecutionTrace(SnapshotTreeTab? scope, ExecutionTraceBreakpointStore? breakpoints)
    {
        var tree = new ExecutionTraceViewModel(Query.MemoryHistory,
                                               this,
                                               OpenCompilationMemory,
                                               Query.Settings,
                                               App.GetService<UserLayoutStore>(),
                                               scope,
                                               breakpoints)
        {
            LayoutLogger = CreateLayoutLogger()
        };

        tree.SetPlaying(IsPlaying);

        tree.BreakpointsChanged += OnCompilationChangesChanged;

        tree.StepsChanged += OnCompilationChangesChanged;

        tree.TabRequested += OnTabRequested;

        tree.SetConfiguration(CreateConfiguration());

        tree.SetTraceLoading(Query.IsTraceLoading, Query.TraceStatus);

        return tree;
    }

    private static SnapshotTreeConfigurationViewModel CreateConfiguration()
        => new(App.GetService<TreeDefinitionStore>(), App.GetService<SettingsViewModel>());

    private void ShowCompilationChanges()
    {
        var execution = TreeDocuments.Values.Where(IsSelected).Select(d => d.Content).OfType<ExecutionTraceViewModel>().FirstOrDefault();

        Chart?.ShowBreakpoints(execution is { HasBreakpoints: true } ? execution.BreakpointPoints : null);

        if (GetShownTree(CompilationTreeKey) is CompilationTreeViewModel { Changes.Count: > 0 } compilation)
        {
            var changes = compilation.Changes;

            Chart?.SetCompilationSteps([.. changes.Select(c => c.Point)]);

            var marks = changes.Select(c => new TraceMemoryWrite(c.Point, 0, 0, c.ReplayNodeIndex)).ToArray();

            Chart?.ShowMemoryUpdates(new TraceMemoryWrites(marks), compilation.Title);

            return;
        }

        Chart?.SetCompilationSteps(null);

        if (execution is { HasBreakpoints: true })
        {
            Chart?.ShowMemoryUpdates(null, null);

            return;
        }

        if (execution?.GetStepMarks() is { Count: > 0 } steps)
        {
            Chart?.ShowMemoryUpdates(steps, execution.Title);

            return;
        }

        ShowActiveMemoryUpdates();
    }

    private SnapshotTreeViewModel? GetShownTree(string key)
        => TreeDocuments.TryGetValue(key, out var document) && IsSelected(document)
            ? document.Content as SnapshotTreeViewModel
            : null;

    private bool IsSelected(DocumentViewModel document)
        => ReferenceEquals(Query.Layout.Dock.FindGroup(document)?.SelectedDocument, document);

    private void ReleaseCompilation(SnapshotTreeViewModel tree)
    {
        if (tree is CompilationTreeViewModel compilation)
        {
            compilation.ChangesChanged -= OnCompilationChangesChanged;
        }

        if (tree is ExecutionTraceViewModel execution)
        {
            execution.BreakpointsChanged -= OnCompilationChangesChanged;

            execution.StepsChanged -= OnCompilationChangesChanged;

            execution.TabRequested -= OnTabRequested;
        }

        ShowCompilationChanges();
    }

    private static void DisposeCompilation(DocumentViewModel document)
    {
        document.DisposeView();

        ((SnapshotTreeViewModel)document.Content).Close();
    }

    private void DisposeMemory(DocumentViewModel document)
    {
        document.DisposeView();

        var memory = (PlayheadMemoryViewModel)document.Content;

        memory.PlayheadRequested -= OnMemoryPlayheadRequested;

        memory.MemoryRequested -= OnMemoryRequested;

        memory.Opened -= OnMemoryOpened;

        memory.Close();
    }
}
