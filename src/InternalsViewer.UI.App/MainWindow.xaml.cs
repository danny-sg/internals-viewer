using System.IO;
using CommunityToolkit.Mvvm.Messaging;
using InternalsViewer.Connection.BackupFile.Connection;
using InternalsViewer.Internals.Connections.File;
using InternalsViewer.Internals.Connections.Server;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Interfaces.Connections;
using InternalsViewer.Internals.Interfaces.Services.Loaders.Engine;
using InternalsViewer.Internals.Readers.Pages;
using InternalsViewer.Mcp.Tabs;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Messages;
using InternalsViewer.UI.App.Models.Connections;
using InternalsViewer.UI.App.ViewModels;
using InternalsViewer.UI.App.ViewModels.Connections;
using InternalsViewer.UI.App.ViewModels.Database;
using InternalsViewer.UI.App.ViewModels.Index;
using InternalsViewer.UI.App.ViewModels.Page;
using InternalsViewer.UI.App.ViewModels.Query;
using InternalsViewer.UI.App.ViewModels.Tabs;
using InternalsViewer.UI.App.ViewModels.Columnstore;
using InternalsViewer.UI.App.Views;
using InternalsViewer.UI.App.Views.Columnstore;
using InternalsViewer.UI.App.Views.Connect;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinUIEx;
using WinUIEx.Messaging;
using QueryView = InternalsViewer.UI.App.Views.Query.QueryView;
using InternalsViewer.Connection.BackupFile.Media;
using InternalsViewer.Internals.Engine.Loading;
using ExceptionDialog = InternalsViewer.UI.App.Controls.Dialogs.ExceptionDialog;
using LogRecordItem = InternalsViewer.UI.App.Models.Logging.LogRecordItem;
using PasswordDialog = InternalsViewer.UI.App.Controls.Dialogs.PasswordDialog;
using WinDbgInstallDialog = InternalsViewer.UI.App.Controls.Dialogs.WinDbgInstallDialog;
using InternalsViewer.Query.FullTrace.Recording;

namespace InternalsViewer.UI.App;

public sealed partial class MainWindow
{
    private ILogger? _logger;

    public MainWindow(IDatabaseService databaseService,
                      IEnumerable<IConnectionTypeFactory> connectionFactories,
                      MainViewModel mainViewModel,
                      AppLogViewModel appLogViewModel,
                      PageTabViewModelFactory pageTabViewModelFactory,
                      DatabaseTabViewModelFactory databaseTabViewModelFactory,
                      ConnectServerViewModelFactory connectServerViewModelFactory,
                      IndexTabViewModelFactory indexTabViewModelFactory,
                      ColumnstoreTabViewModelFactory columnstoreTabViewModelFactory,
                      QueryViewModelFactory queryViewModelFactory)
    {
        Title = "Internals Viewer";

        DatabaseService = databaseService;
        ConnectionFactories = connectionFactories;

        ViewModel = mainViewModel;
        AppLogViewModel = appLogViewModel;
        PageTabViewModelFactory = pageTabViewModelFactory;
        DatabaseTabViewModelFactory = databaseTabViewModelFactory;
        ConnectServerViewModelFactory = connectServerViewModelFactory;
        IndexTabViewModelFactory = indexTabViewModelFactory;
        ColumnstoreTabViewModelFactory = columnstoreTabViewModelFactory;
        QueryViewModelFactory = queryViewModelFactory;

        ExtendsContentIntoTitleBar = true;

        InitializeComponent();

        AltKeyMonitor = AltKeyBeep.Silence(this);

        AppWindow.Closing += OnAppWindowClosing;

        Closed += (_, _) =>
        {
            _isClosed = true;

            WindowCts.Cancel();
            WindowCts.Dispose();
            AltKeyMonitor.Dispose();
        };

        this.SetIcon("Assets/InternalsViewer.ico");

        SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };

        WeakReferenceMessenger.Default.Register<ConnectServerMessage>(this, (_, m)
            => m.Reply(ConnectServer(m.ConnectionString, m.Recent, m.IsPasswordRequired, m.OpenQuery)));

        WeakReferenceMessenger.Default.Register<ConnectFileMessage>(this, (_, m)
            => m.Reply(ConnectFile(m.Filename, m.Recent)));

        WeakReferenceMessenger.Default.Register<ConnectBackupMessage>(this, (_, m)
            => m.Reply(ConnectBackup(m)));

        WeakReferenceMessenger.Default.Register<OpenPageMessage>(this, (_, m)
            => m.Reply(OpenPage(m.Request)));

        WeakReferenceMessenger.Default.Register<OpenIndexMessage>(this, (_, m)
            => m.Reply(OpenIndex(m.Request.Database, m.Request.RootPageAddress)));

        WeakReferenceMessenger.Default.Register<OpenColumnstoreMessage>(this, (_, m)
            => m.Reply(OpenColumnstore(m.Request.Database, m.Request.AllocationUnitId)));

        WeakReferenceMessenger.Default.Register<ExceptionMessage>(this, (_, m)
                       => m.Reply(ShowExceptionDialog(m.Exception)));

        WeakReferenceMessenger.Default.Register<OpenQueryMessage>(this, (_, m)
            => m.Reply(OpenQuery(m.Database)));

        WeakReferenceMessenger.Default.Register<OpenLogMessage>(this, (_, m)
            => m.Reply(OpenLogTab()));

        SetTitleBar(CustomDragRegion);
    }

    private IDatabaseService DatabaseService { get; }

    private IEnumerable<IConnectionTypeFactory> ConnectionFactories { get; }

    private TabViewItem? ConnectTab { get; set; }

    private TabViewItem? LogTab { get; set; }

    private MainViewModel ViewModel { get; }

    private AppLogViewModel AppLogViewModel { get; }

    private PageTabViewModelFactory PageTabViewModelFactory { get; }

    private DatabaseTabViewModelFactory DatabaseTabViewModelFactory { get; }

    private IndexTabViewModelFactory IndexTabViewModelFactory { get; }

    private ColumnstoreTabViewModelFactory ColumnstoreTabViewModelFactory { get; }

    private QueryViewModelFactory QueryViewModelFactory { get;  }

    private ConnectServerViewModelFactory ConnectServerViewModelFactory { get; }

    private CancellationTokenSource WindowCts { get; } = new();

    private bool _isClosePending;

    private bool _isCleanedUp;

    private bool _isClosed;

    private ClosedWork ClosedTabs { get; } = new();

    private WindowMessageMonitor AltKeyMonitor { get; }

    private ILogger Logger => _logger ??= App.GetService<ILoggerFactory>().CreateLogger<MainWindow>();

    public async Task InitializeAsync()
    {
        await ViewModel.InitializeAsync();
    }

    private async Task<bool> ShowExceptionDialog(Exception exception)
    {
        if (exception is WinDbgNotFoundException)
        {
            var install = new WinDbgInstallDialog(exception.Message)
            {
                XamlRoot = Content.XamlRoot,
                Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style
            };

            await install.ShowAsync();

            return true;
        }

        var dialog = new ExceptionDialog
        {
            Message = exception.Message,
            StackTrace = exception.StackTrace ?? string.Empty,
            XamlRoot = Content.XamlRoot,
            Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style
        };

        await dialog.ShowAsync();

        return true;
    }

    private async Task<string> ShowPasswordDialog()
    {
        var dialog = new PasswordDialog();

        dialog.XamlRoot = Content.XamlRoot;
        dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;

        var result = await dialog.ShowAsync();

        if (result == ContentDialogResult.Primary)
        {
            return dialog.Password;
        }

        return string.Empty;
    }

    private async Task<bool> ConnectServer(string connectionString,
                                           RecentConnection recent,
                                           bool isPasswordRequired,
                                           bool openQuery)
    {
        if (isPasswordRequired)
        {
            var result = PasswordProtection.Unprotect(recent.ProtectedPassword) ?? await ShowPasswordDialog();

            if (string.IsNullOrEmpty(result))
            {
                return false;
            }

            connectionString = ConnectionHelper.SetPassword(connectionString, result);

            recent.ProtectedPassword = PasswordProtection.Protect(result);
        }

        var factory = (IConnectionTypeFactory<ServerConnectionConfig>)ConnectionFactories
            .Single(f => f.Identifier == ServerConnectionFactory.ServerIdentifier);

        var connection = factory.Create(c => c.ConnectionString = connectionString);

        if (!await AddConnection(connection, openQuery))
        {
            return false;
        }

        await ViewModel.AddRecentConnectionCommand.ExecuteAsync(recent);

        return true;
    }

    private async Task<bool> ConnectFile(string filename, RecentConnection recent)
    {
        var factory = (IConnectionTypeFactory<FileConnectionTypeConfig>)ConnectionFactories
            .Single(f => f.Identifier == FileConnectionFactory.FileIdentifier);

        var connection = factory.Create(c => c.Filename = filename);

        if (!await AddConnection(connection))
        {
            return false;
        }

        await ViewModel.AddRecentConnectionCommand.ExecuteAsync(recent);

        return true;
    }

    private async Task<bool> ConnectBackup(ConnectBackupMessage message)
    {
        var factory = (IConnectionTypeFactory<BackupConnectionTypeConfig>)ConnectionFactories
            .Single(f => f.Identifier == BackupConnectionFactory.BackupIdentifier);

        var filenames = message.Filename.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var connection = factory.Create(c => c.Filenames = [.. filenames]);

        var error = await TryAddConnection(connection, message.Progress);

        if (error is null)
        {
            await ViewModel.AddRecentConnectionCommand.ExecuteAsync(message.Recent);

            return true;
        }

        await connection.DisposeAsync();

        if (IsExpectedBackupError(error))
        {
            message.ErrorMessage = error.Message;
        }
        else
        {
            await WeakReferenceMessenger.Default.Send(new ExceptionMessage(error));
        }

        return false;
    }

    private static bool IsExpectedBackupError(Exception exception) =>
        exception is NotSupportedException
            or InvalidDataException
            or BackupMediaSetException
            or MissingDataFileException
            or FileNotFoundException
            or EndOfStreamException;

    private async Task<bool> OpenPage(OpenPageRequest request)
    {
        try
        {
            var viewModel = PageTabViewModelFactory.Create(request.Database);

            await viewModel.LoadPage(request.PageAddress, request.Slot);

            viewModel.LogRecords =
            [
                .. request.LogRecords.Select(r => new LogRecordItem { Record = r })
            ];

            var content = new PageView();

            content.DataContext = viewModel;

            var svg = new SvgImageSource(new Uri("ms-appx:///Assets/TabIcons/PageTabIcon.svg"));

            var title = $"Page {request.PageAddress.PageId}";

            var tab = new TabViewItem
            {
                Name = title,
                IconSource = new ImageIconSource { ImageSource = svg },
            };

            BindTabTitle(viewModel, tab);

            AddWindowTab(tab, content);
        }
        catch (Exception ex)
        {
            await WeakReferenceMessenger.Default.Send(new ExceptionMessage(ex));

            return false;
        }

        return true;
    }

    private bool OpenQuery(DatabaseSource database)
    {
        var viewModel = QueryViewModelFactory.Create(database);

        var content = new QueryView();

        content.DataContext = viewModel;

        var svg = new SvgImageSource(new Uri("ms-appx:///Assets/TabIcons/QueryTabIcon.svg"))
        {
            RasterizePixelHeight = 32, RasterizePixelWidth = 32
        };

        var title = $"Query";

        var tab = new TabViewItem
        {
            Name = title,
            IconSource = new ImageIconSource { ImageSource = svg },
        };

        BindTabTitle(viewModel, tab);

        AddWindowTab(tab, content);

        return true;
    }

    private bool OpenColumnstore(DatabaseSource database, long allocationUnitId)
    {
        try
        {
            var viewModel = ColumnstoreTabViewModelFactory.Create(database, allocationUnitId);

            var content = new ColumnstoreView { DataContext = viewModel };

            var svg = new SvgImageSource(new Uri("ms-appx:///Assets/TabIcons/ColumnstoreTabIcon.svg"));

            var tab = new TabViewItem
            {
                Name = "Columnstore",
                IconSource = new ImageIconSource { ImageSource = svg }
            };

            BindTabTitle(viewModel, tab);

            AddWindowTab(tab, content);

            return true;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Could not open the tab");

            return false;
        }
    }

    private bool OpenIndex(DatabaseSource database, PageAddress rootPageAddress)
    {
        try
        {
            var viewModel = IndexTabViewModelFactory.Create(database);

            viewModel.RootPage = rootPageAddress;

            var content = new IndexView();

            content.DataContext = viewModel;

            var title = $"Index";

            var svg = new SvgImageSource(new Uri("ms-appx:///Assets/TabIcons/IndexTabIcon.svg"));

            var tab = new TabViewItem
            {
                Name = title,
                IconSource = new ImageIconSource { ImageSource = svg },
            };


            BindTabTitle(viewModel, tab);

            AddWindowTab(tab, content);
        }
        catch (Exception ex)
        {
#pragma warning disable VSTHRD110
            WeakReferenceMessenger.Default.Send(new ExceptionMessage(ex));
#pragma warning restore VSTHRD110
        }

        return true;
    }

    internal IEnumerable<(TabViewModel ViewModel, McpArea Area, bool IsActive)> GetTabs()
    {
        var selected = (WindowTabView.SelectedItem as TabViewItem)?.Tag;

        foreach (var child in TabContentHost.Children)
        {
            var isActive = ReferenceEquals(child, selected);

            switch ((child as FrameworkElement)?.DataContext)
            {
                case QueryViewModel query:
                    yield return (query, McpArea.Query, isActive);
                    break;
                case DatabaseTabViewModel database:
                    yield return (database, McpArea.Allocations, isActive);
                    break;
                case PageTabViewModel page:
                    yield return (page, McpArea.Page, isActive);
                    break;
                case IndexTabViewModel index:
                    yield return (index, McpArea.Index, isActive);
                    break;
                case ColumnstoreTabViewModel columnstore:
                    yield return (columnstore, McpArea.Columnstore, isActive);
                    break;
            }
        }
    }

    /// <summary>
    /// A running query or trace recording has to be cancelled, and its cleanup finished, before the window goes.
    /// The close is held back while that happens (at most <see cref="ShutdownCancellation.CleanupTimeout"/>), then repeated.
    /// </summary>
    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_isCleanedUp || _isClosed)
        {
            return;
        }

        var work = GetQueryViewModels().Select(q => (ICancellableWork)q.ViewModel).ToList();

        if (!ShutdownCancellation.HasWork(work, ClosedTabs.Unfinished))
        {
            return;
        }

        args.Cancel = true;

        if (_isClosePending)
        {
            return;
        }

        _isClosePending = true;

        try
        {
            await ShutdownCancellation.CancelAndWaitAsync(work, ShutdownCancellation.CleanupTimeout, ClosedTabs.Unfinished);
        }
        finally
        {
            _isCleanedUp = true;

            // A second click on X can close the window while the first wait is ending.
            if (!_isClosed)
            {
                Close();
            }
        }
    }

    internal IEnumerable<(QueryViewModel ViewModel, bool IsActive)> GetQueryViewModels()
    {
        var selected = (WindowTabView.SelectedItem as TabViewItem)?.Tag;

        foreach (var child in TabContentHost.Children)
        {
            if (child is QueryView { DataContext: QueryViewModel viewModel })
            {
                yield return (viewModel, ReferenceEquals(child, selected));
            }
        }
    }

    private void BindTabTitle(TabViewModel viewModel, TabViewItem tab)
    {
        var titleBinding = new Binding { Mode = BindingMode.OneWay };

        titleBinding.Source = viewModel;

        tab.Style = RootGrid.Resources["MainWindowTabStyle"] as Style;

        tab.SetBinding(TabViewItem.HeaderProperty, titleBinding);
    }

    private void AddWindowTab(TabViewItem tab, FrameworkElement content)
    {
        tab.Tag = content;

        content.Visibility = Visibility.Collapsed;

        TabContentHost.Children.Add(content);

        WindowTabView.TabItems.Add(tab);
        WindowTabView.SelectedItem = tab;
    }

    private void TabView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = (WindowTabView.SelectedItem as TabViewItem)?.Tag;

        foreach (var child in TabContentHost.Children)
        {
            child.Visibility = ReferenceEquals(child, selected) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private async Task<bool> AddConnection(IConnectionType connection, bool openQuery = false)
    {
        var error = await TryAddConnection(connection, openQuery: openQuery);

        if (error is null)
        {
            return true;
        }

        await WeakReferenceMessenger.Default.Send(new ExceptionMessage(error));

        return false;
    }

    private async Task<Exception?> TryAddConnection(IConnectionType connection,
                                                    IProgress<ProgressDetail>? progress = null,
                                                    bool openQuery = false)
    {
        try
        {
            DatabaseSource database = null!;

            await Task.Run(async () =>
            {
                database = await DatabaseService.LoadAsync(connection.Name, connection, WindowCts.Token, progress);
            });

            var viewModel = DatabaseTabViewModelFactory.Create(database);

            viewModel.Load(connection.Name);

            DispatcherQueue.TryEnqueue(() =>
            {
                var content = new DatabaseView();

                content.DataContext = viewModel;

                var svg = new SvgImageSource(new Uri("ms-appx:///Assets/TabIcons/DatabaseTabIcon.svg"));

                var tab = new TabViewItem
                {
                    Name = connection.Name,
                    IconSource = new ImageIconSource { ImageSource = svg }
                };

                BindTabTitle(viewModel, tab);

                AddWindowTab(tab, content);

                if (openQuery)
                {
                    OpenQuery(database);
                }
            });

            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private void TabView_OnTabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
    {
        CloseTab(args.Tab);
    }

    internal void ActivateTab(TabViewModel viewModel)
    {
        WindowTabView.SelectedItem = FindTab(viewModel)
                                     ?? throw new InvalidOperationException("The tab is no longer open.");
    }

    internal void CloseTab(TabViewModel viewModel)
    {
        CloseTab(FindTab(viewModel) ?? throw new InvalidOperationException("The tab is no longer open."));
    }

    private TabViewItem? FindTab(TabViewModel viewModel)
        => WindowTabView.TabItems
                        .OfType<TabViewItem>()
                        .FirstOrDefault(t => t.Tag is FrameworkElement { DataContext: TabViewModel model }
                                             && ReferenceEquals(model, viewModel));

    private void CloseTab(TabViewItem tab)
    {
        // Close tab if it's not the connect tab
        if (tab != ConnectTab)
        {
            // Dispose here rather than on Unloaded: TabView fires Unloaded on every tab switch
            // (the non-selected tab's content leaves the visual tree), which would tear down the
            // tab's content while it is still open. Disposing on actual close avoids that.
            if (tab.Tag is FrameworkElement content)
            {
                // A busy query tab is cancelled here, because once the tab is gone the window can no longer find it
                // to cancel it when the app closes. Its cleanup is remembered so closing the app still waits for it.
                if (content.DataContext is ICancellableWork work)
                {
                    ClosedTabs.Close(work);
                }

                TabContentHost.Children.Remove(content);

                if (content is IDisposable disposable)
                {
                    disposable.Dispose();
                }

                tab.Tag = null;
            }

            WindowTabView.TabItems.Remove(tab);
        }
    }

    private void TabView_Loaded(object sender, RoutedEventArgs e)
    {
        var tabView = sender as TabView;

        if (tabView != null)
        {
            ConnectTab = AddConnectTab();
            ConnectTab.IsClosable = false;
        }
    }

    private TabViewItem AddConnectTab()
    {
        var content = new ConnectView(ConnectServerViewModelFactory)
        {
            DataContext = ViewModel
        };

        ViewModel.Name = "Internals Viewer";

        var icon = new ImageIconSource { ImageSource = new BitmapImage(new Uri("ms-appx:///Assets/AppIcon16.png")) };

        var connectTab = new TabViewItem
        {
            IconSource = icon,
            IsClosable = false
        };

        BindTabTitle(ViewModel, connectTab);

        AddWindowTab(connectTab, content);

        return connectTab;
    }

    private Task<bool> OpenLogTab()
    {
        if (LogTab != null && WindowTabView.TabItems.Contains(LogTab))
        {
            WindowTabView.SelectedItem = LogTab;
            return Task.FromResult(true);
        }

        var content = new AppLogView();

        var svg = new SvgImageSource(new Uri("ms-appx:///Assets/TabIcons/PageTabIcon.svg"));

        LogTab = new TabViewItem
        {
            Header = "Log",
            IconSource = new ImageIconSource { ImageSource = svg },
            IsClosable = true
        };

        AddWindowTab(LogTab, content);

        return Task.FromResult(true);
    }
}
