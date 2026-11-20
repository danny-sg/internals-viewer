using System.ComponentModel;
using System.Threading.Tasks;
using InternalsViewer.UI.App.Controls.HexView;
using InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory.Enums;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Views.Query.Trace.Timeline.Memory;

public sealed partial class TraceTimelineMemoryView : UserControl
{
    private const double DetailsMinimumWidth = 240;

    public TraceTimelineMemoryView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
    }

    public PlayheadMemoryViewModel? ViewModel => DataContext as PlayheadMemoryViewModel;

    public MemoryViewMode Mode { get; private set; } = MemoryViewMode.Compact;

    private PlayheadMemoryViewModel? Subscribed { get; set; }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs e)
    {
        if (Subscribed is { } previous)
        {
            previous.PropertyChanged -= OnViewModelPropertyChanged;

            previous.FieldConfigureRequested -= OnFieldConfigureRequested;
        }

        Subscribed = ViewModel;

        if (Subscribed is { } current)
        {
            current.PropertyChanged += OnViewModelPropertyChanged;

            current.FieldConfigureRequested += OnFieldConfigureRequested;
        }

        Bindings.Update();

        ApplyLayout();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayheadMemoryViewModel.IsHexVisible))
        {
            ApplyLayout();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Mode = e.NewSize.Width >= HexViewControl.StandardWidth + DetailsMinimumWidth ? MemoryViewMode.Full : MemoryViewMode.Compact;

        ApplyLayout();
    }

    private void ApplyLayout()
    {
        var isHexVisible = ViewModel?.IsHexVisible != false;

        var isDetailsVisible = !isHexVisible || Mode == MemoryViewMode.Full;

        HexColumn.Width = !isHexVisible
            ? new GridLength(0)
            : isDetailsVisible
                ? new GridLength(HexViewControl.StandardWidth)
                : new GridLength(1, GridUnitType.Star);

        DetailsColumn.Width = isDetailsVisible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        Details.Visibility = isDetailsVisible ? Visibility.Visible : Visibility.Collapsed;

        Hex.Visibility = isHexVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnChangeNavigationRequested(object? sender, HexChangeNavigation e) => ViewModel?.GoToChange(e.Offset, e.IsForward);

    private void OnOffsetClicked(object? sender, int offset) => ViewModel?.ShowAccessesAt(offset);

    private void OnHexFieldConfigureRequested(object? sender, HexFieldRange range) => ViewModel?.ConfigureField(range.Offset, range.Length);

    private void OnFieldConfigureRequested(object? sender, MemoryFieldRequest request) => _ = ConfigureFieldAsync(request);

    private async Task ConfigureFieldAsync(MemoryFieldRequest request)
    {
        var store = App.GetService<UserLayoutStore>();

        var dialog = new MemoryFieldDialog(request, store.GetPath(request.Layout))
        {
            XamlRoot = XamlRoot,
            Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary || dialog.Field is not { } field)
        {
            return;
        }

        if (store.Save(request.Layout, field))
        {
            ViewModel?.ReloadLayout();
        }
    }

    private void OnHashTableClick(object sender, RoutedEventArgs e) => ViewModel?.OpenHashTable();

    private void OnSortTableClick(object sender, RoutedEventArgs e) => ViewModel?.OpenSortTable();
}
