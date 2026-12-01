using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Allocation;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Interfaces.MetadataProviders;
using InternalsViewer.Internals.Interfaces.Services.Loaders.Engine;
using InternalsViewer.UI.App.Messages;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.ViewModels.Allocation;
using InternalsViewer.UI.App.ViewModels.Tabs;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Internals.Connections.Server;
using DatabaseFile = InternalsViewer.UI.App.Models.DatabaseFile;
using InternalsViewer.UI.App.Models.Allocations;
using AllocationLayer = InternalsViewer.UI.App.Models.Allocations.AllocationLayer;

namespace InternalsViewer.UI.App.ViewModels.Database;

public sealed class DatabaseTabViewModelFactory(ILogger<DatabaseTabViewModel> logger,
                                                IBufferPoolInfoProvider bufferPoolInfoProvider,
                                                IDatabaseService databaseService,
                                                SettingsService settingsService)
{
    private IBufferPoolInfoProvider BufferPoolInfoProvider { get; } = bufferPoolInfoProvider;

    private IDatabaseService DatabaseService { get; } = databaseService;

    private SettingsService SettingsService { get; } = settingsService;

    public DatabaseTabViewModel Create(DatabaseSource database)
        => new(logger, database, BufferPoolInfoProvider, DatabaseService, SettingsService);
}

public sealed partial class DatabaseTabViewModel(ILogger<DatabaseTabViewModel> logger,
                                                 DatabaseSource database,
                                                 IBufferPoolInfoProvider bufferPoolInfoProvider,
                                                 IDatabaseService databaseService,
                                                 SettingsService settingsService)
    : TabViewModel, IAllocationViewModel, IAsyncDisposable
{
    private const string TooltipEnabledKey = "DatabaseTooltipEnabled";

    [ObservableProperty]
    private DatabaseSource _database = database;

    [ObservableProperty]
    private DatabaseFile[] _databaseFiles = [];

    [ObservableProperty]
    private bool _isTabbedView;

    [ObservableProperty]
    private ObservableCollection<AllocationLayer> _allocationLayers = [];

    [ObservableProperty]
    private IReadOnlyList<Color> _iconCells = DatabaseIconBuilder.DefaultCells;

    [ObservableProperty]
    private PfsChain _pfsChain = new();

    [ObservableProperty]
    private ObservableCollection<AllocationLayer> _selectedLayers = [];

    [ObservableProperty]
    private int _extentCount;

    [ObservableProperty]
    private AllocationOverViewModel _allocationOver = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GridAllocationLayers))]
    private string _filter = string.Empty;

    [ObservableProperty]
    private bool _isDetailVisible = true;

    [ObservableProperty]
    private bool _isDisplaySystemObjects = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPfsVisible))]
    private string _overlay = "Overlay";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Overlay))]
    private bool _hasOverlay;

    [ObservableProperty]
    private bool _isQueryReplayVisible;

    [ObservableProperty]
    private bool _isTooltipEnabled = true;

    [ObservableProperty]
    private short _fileId = 1;

    [ObservableProperty]
    private PageAddress? _scrollTarget;

    [ObservableProperty]
    private double _allocationMapHeight = 200;

    public IReadOnlyList<AllocationBorder> AllocationBorders => [];

    public bool IsPfsVisible => Overlay == "PFS";

    public static long SequenceFrom => 0;

    public static long SequenceTo => 0;

    public long PagePlayhead => 0;

    public RowIdentifier? SelectedRowIdentifier => null;

    public int SelectedRowSlotCount => 0;

    public bool IsServerConnection => Database.Connection is ServerConnectionType;

    public List<AllocationLayer> GridAllocationLayers
        =>
        [
            .. AllocationLayers.Where(w => string.IsNullOrEmpty(Filter)
                                           || w.Name.Contains(Filter, StringComparison.CurrentCultureIgnoreCase))
        ];

    private ILogger<DatabaseTabViewModel> Logger { get; } = logger;

    private IDatabaseService DatabaseService { get; } = databaseService;

    private IBufferPoolInfoProvider BufferPoolInfoProvider { get; } = bufferPoolInfoProvider;

    private SettingsService SettingsService { get; } = settingsService;

    public void Load(string name)
    {
        Logger.LogDebug("Loading database: {Name}", name);

        Name = name;

        DatabaseFiles =
        [
            .. Database.Files
                       .Select((f, i) => new DatabaseFile(this)
                       {
                           FileId = f.FileId,
                           Name = f.Name,
                           FileName = f.FileName,
                           Size = f.Size,
                           IsHeaderVisible = Database.Files.Count > 1,
                           IsViewToggleVisible = i == 0 && Database.Files.Count > 1
                       })
        ];

        IsLoading = true;

        _ = LoadTooltipEnabledAsync();

        // Generating the allocation layers walks the whole allocation map, so build it off the UI thread.
        _ = LoadAllocationLayersAsync();
    }

    public ValueTask DisposeAsync()
    {
        base.Dispose();

        return Database.Connection.DisposeAsync();
    }

    [RelayCommand]
    private async Task SetOverlay(string overlay)
    {
        var changed = overlay != Overlay;

        Overlay = overlay;

        HasOverlay = Overlay != "Overlay";

        if (!changed)
        {
            return;
        }

        foreach (var layer in AllocationLayers)
        {
            if (!string.IsNullOrEmpty(layer.LayerName) && layer.LayerName != Overlay)
            {
                // Overlay not selected
                layer.Opacity = 0;

                continue;
            }

            if (Overlay == "PFS")
            {
                layer.Opacity = (byte)(layer.LayerName == Overlay ? 100 : 20);

                continue;
            }

            if (Overlay == "Buffer Pool")
            {
                layer.Opacity = layer.LayerName == Overlay ? (byte)100 : GetSelectionOpacity(layer);

                continue;
            }

            if (HasOverlay)
            {
                layer.Opacity = (byte)(layer.LayerName == Overlay ? 100 : 0);
            }
            else
            {
                layer.Opacity = string.IsNullOrEmpty(layer.LayerName) ? GetSelectionOpacity(layer) : (byte)0;
            }
        }

        AllocationLayers = [.. AllocationLayers];

        if (Overlay == "Buffer Pool")
        {
            await RefreshBufferPool();
        }
    }

    private async Task RefreshBufferPool()
    {
        try
        {
            var bufferPoolPages = await BufferPoolInfoProvider.GetBufferPoolEntries(Database);

            DispatcherQueue.TryEnqueue(() =>
            {
                var layer = AllocationLayers.FirstOrDefault(l => l.LayerName == "Buffer Pool");

                if (layer != null)
                {
                    layer.PageSpans = (PageSpan[])
                    [
                        ..bufferPoolPages.Clean.Select(s => new PageSpan(s, 0, 0, System.Drawing.Color.DarkCyan)),
                        ..bufferPoolPages.Dirty.Select(s => new PageSpan(s, 0, 0, System.Drawing.Color.DarkRed)),
                    ];

                    AllocationLayers = [.. AllocationLayers];
                }
            });
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to refresh buffer pool overlay for database: {Name}", Database.Name);
        }
    }

    [RelayCommand]
    private void OpenPage(PageAddress pageAddress)
    {
#pragma warning disable VSTHRD110
        WeakReferenceMessenger.Default.Send(new OpenPageMessage(new OpenPageRequest(Database, pageAddress)));
#pragma warning restore VSTHRD110
    }

    [RelayCommand]
    private void OpenQueryReplay()
    {
#pragma warning disable VSTHRD110
        WeakReferenceMessenger.Default.Send(new OpenQueryMessage(Database));
#pragma warning restore VSTHRD110
    }

    partial void OnSelectedLayersChanged(ObservableCollection<AllocationLayer>? oldValue, ObservableCollection<AllocationLayer> newValue)
    {
        RefreshAllocationLayerSelection();
    }

    private void RefreshAllocationLayerSelection()
    {
        var updatedLayers = AllocationLayers.Select(s =>
        {
            if (!s.IsAllocationLayer)
            {
                s.Opacity = GetSelectionOpacity(s);
            }

            return s;
        }).ToList();

        AllocationLayers = new ObservableCollection<AllocationLayer>(updatedLayers);
    }

    private byte GetSelectionOpacity(AllocationLayer layer)
        => (byte)(SelectedLayers.Count == 0 || SelectedLayers.Any(l => l.Name == layer.Name) ? 100 : 20);

    // Started on the UI thread, so the property set (which raises PropertyChanged for the toggle binding) resumes there.
    private async Task LoadTooltipEnabledAsync()
    {
        var saved = await SettingsService.ReadSettingAsync<bool?>(TooltipEnabledKey);

        if (saved.HasValue)
        {
            IsTooltipEnabled = saved.Value;
        }
    }

    partial void OnIsTooltipEnabledChanged(bool value)
    {
        _ = SettingsService.SaveSettingAsync(TooltipEnabledKey, value);
    }

    partial void OnIsDisplaySystemObjectsChanged(bool value)
    {
        _ = LoadAllocationLayersAsync();
    }

    private async Task LoadAllocationLayersAsync()
    {
        try
        {
            var layersStart = Stopwatch.GetTimestamp();

            var (layers, extentCount, pfsChain, iconCells) = await Task.Run(() =>
            {
                var generated = AllocationLayerBuilder.GenerateLayers(Database, true, IsDisplaySystemObjects);
                var extents = Database.GetFilePageCount(1) / 8;
                var pfs = Database.Pfs.First().Value;

                return (generated, extents, pfs, DatabaseIconBuilder.Build(generated));
            });

            Logger.LogDebug("Generated allocation layers in: {Elapsed}", Stopwatch.GetElapsedTime(layersStart));

            AllocationLayers = new ObservableCollection<AllocationLayer>(layers);

            ExtentCount = extentCount;
            PfsChain = pfsChain;
            IconCells = iconCells;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to generate allocation layers for database: {Name}", Database.Name);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task Refresh()
    {
        await Task.Run(async () =>
        {
            var result = await DatabaseService.LoadAsync(Database.Name, Database.Connection, CancellationToken);

            if (Overlay == "Buffer Pool")
            {
                await RefreshBufferPool();
            }

            DispatcherQueue.TryEnqueue(() =>
            {
                Database = result;

                Load(Database.Name);
            });
        }, CancellationToken);
    }
}