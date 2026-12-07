using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using InternalsViewer.UI.App.Controls.Query.Timeline;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Views.Query.Trace.QueryTree;

public sealed partial class QueryTreeView : UserControl, IDisposable
{
    private const string CompilationCommandBarKey = "CompilationCommandBar";

    private const string ExecutionCommandBarKey = "ExecutionCommandBar";

    public QueryTreeView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;

        TreeControl.RouteChanged += OnRouteChanged;

        TreeControl.FieldsReset += OnFieldsReset;

        TreeControl.NodeWidthsChanged += OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged += OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged += OnOffsetVisibleChanged;
    }

    public QueryTreeViewModel? ViewModel => DataContext as QueryTreeViewModel;

    private QueryTreeViewModel? Subscribed { get; set; }

    private ComboBox? RootBox { get; set; }

    private bool IsShowingRoots { get; set; }

    public void Dispose()
    {
        DataContextChanged -= OnDataContextChanged;

        TreeControl.RouteChanged -= OnRouteChanged;

        TreeControl.FieldsReset -= OnFieldsReset;

        TreeControl.NodeWidthsChanged -= OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged -= OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged -= OnOffsetVisibleChanged;

        Subscribe(null);

        TreeControl.Dispose();
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        Subscribe(ViewModel);

        TreeControl.SetIndicator(ViewModel?.Indicator);

        ShowCommandBar();

        Bindings.Update();

        ShowChange();

        ShowRoots();
    }

    private void Subscribe(QueryTreeViewModel? viewModel)
    {
        if (Subscribed is not null)
        {
            Subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        }

        Subscribed = viewModel;

        if (Subscribed is not null)
        {
            Subscribed.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(QueryTreeCompilationViewModel.ChangeText) or nameof(QueryTreeCompilationViewModel.ChangeColour))
        {
            ShowChange();
        }
        else if (e.PropertyName is nameof(QueryTreeCompilationViewModel.Roots) or nameof(QueryTreeCompilationViewModel.SelectedRoot))
        {
            ShowRoots();
        }
    }

    private void ShowCommandBar()
    {
        CommandBarHost.ContentTemplate = ViewModel is null
            ? null
            : (DataTemplate)Resources[ViewModel is QueryTreeExecutionViewModel ? ExecutionCommandBarKey : CompilationCommandBarKey];

        CommandBarHost.Content = ViewModel;
    }

    private void ShowRoots()
    {
        if (RootBox is null)
        {
            return;
        }

        IsShowingRoots = true;

        var compilation = ViewModel as QueryTreeCompilationViewModel;

        var roots = compilation?.Roots ?? [];

        if (!ReferenceEquals(RootBox.Tag, roots))
        {
            RootBox.Tag = roots;

            RootBox.ItemsSource = roots.Select(r => r.Name).ToList();
        }

        RootBox.SelectedIndex = compilation?.SelectedRoot is { } selected ? roots.IndexOf(selected) : -1;

        IsShowingRoots = false;
    }

    private void OnRootBoxLoaded(object sender, RoutedEventArgs e)
    {
        RootBox = (ComboBox)sender;

        ShowRoots();
    }

    private void OnRootSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsShowingRoots
            || ViewModel is not QueryTreeCompilationViewModel viewModel
            || RootBox is null
            || RootBox.SelectedIndex < 0
            || RootBox.SelectedIndex >= viewModel.Roots.Count)
        {
            return;
        }

        viewModel.SelectRoot(viewModel.Roots[RootBox.SelectedIndex]);
    }

    private void OnRouteChanged(object? sender, long? node) => (ViewModel as QueryTreeExecutionViewModel)?.SelectPath(node);

    private void OnNodeWidthsChanged(object? sender, IReadOnlyDictionary<long, double?> widths) => ViewModel?.SetNodeWidths(widths);

    private void OnFieldsReset(object? sender, EventArgs e) => ViewModel?.ResetAllFields();

    private void OnActivityVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetActivityVisible(isVisible);

    private void OnOffsetVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetOffsetVisible(isVisible);

    private void ShowChange()
    {
        if (ViewModel is not QueryTreeCompilationViewModel { ChangeText.Length: > 0 } viewModel)
        {
            ChangeBadge.Visibility = Visibility.Collapsed;

            return;
        }

        var colour = viewModel.ChangeColour;

        ChangeBadge.Background = new SolidColorBrush(colour);

        ChangeLabel.Foreground = new SolidColorBrush(TimelineColours.IsLight(colour.ToSkColor()) ? Colors.Black : Colors.White);

        ChangeLabel.Text = viewModel.ChangeText;

        ToolTipService.SetToolTip(ChangeBadge, viewModel.ChangeText);

        ChangeBadge.Visibility = Visibility.Visible;
    }

}
