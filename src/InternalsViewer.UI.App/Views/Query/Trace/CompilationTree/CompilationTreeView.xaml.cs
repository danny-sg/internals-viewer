using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using InternalsViewer.UI.App.Controls.Query.Timeline;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.CompilationTree;
using InternalsViewer.UI.App.Views.Query.Trace.SnapshotTree;
using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Views.Query.Trace.CompilationTree;

public sealed partial class CompilationTreeView : UserControl, IDisposable
{
    public CompilationTreeView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;

        TreeControl.FieldsReset += OnFieldsReset;

        TreeControl.NodeWidthsChanged += OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged += OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged += OnOffsetVisibleChanged;

        TreeControl.TargetSelected += OnTargetSelected;

        TreeControl.DeveloperMenu = GetDeveloperMenu;
    }

    public CompilationTreeViewModel? ViewModel => DataContext as CompilationTreeViewModel;

    private CompilationTreeViewModel? Subscribed { get; set; }

    private bool IsShowingRoots { get; set; }

    public void Dispose()
    {
        DataContextChanged -= OnDataContextChanged;

        TreeControl.FieldsReset -= OnFieldsReset;

        TreeControl.NodeWidthsChanged -= OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged -= OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged -= OnOffsetVisibleChanged;

        TreeControl.TargetSelected -= OnTargetSelected;

        Subscribe(null);

        TreeControl.Dispose();
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        Subscribe(ViewModel);

        TreeControl.SetIndicator(ViewModel?.Indicator);

        Bindings.Update();

        ShowChange();

        ShowRoots();
    }

    private void Subscribe(CompilationTreeViewModel? viewModel)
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
        if (e.PropertyName is nameof(CompilationTreeViewModel.ChangeText) or nameof(CompilationTreeViewModel.ChangeColour))
        {
            ShowChange();
        }
        else if (e.PropertyName is nameof(CompilationTreeViewModel.Roots) or nameof(CompilationTreeViewModel.SelectedRoot))
        {
            ShowRoots();
        }
    }

    private void ShowRoots()
    {
        IsShowingRoots = true;

        var roots = ViewModel?.Roots ?? [];

        if (!ReferenceEquals(RootBox.Tag, roots))
        {
            RootBox.Tag = roots;

            RootBox.ItemsSource = roots.Select(r => r.Name).ToList();
        }

        RootBox.SelectedIndex = ViewModel?.SelectedRoot is { } selected ? roots.IndexOf(selected) : -1;

        IsShowingRoots = false;
    }

    private void OnRootSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsShowingRoots || ViewModel is not { } viewModel || RootBox.SelectedIndex < 0 || RootBox.SelectedIndex >= viewModel.Roots.Count)
        {
            return;
        }

        viewModel.SelectRoot(viewModel.Roots[RootBox.SelectedIndex]);
    }

    private void OnNodeWidthsChanged(object? sender, IReadOnlyDictionary<long, double?> widths) => ViewModel?.SetNodeWidths(widths);

    private void OnFieldsReset(object? sender, EventArgs e) => ViewModel?.ResetAll();

    private void OnActivityVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetActivityVisible(isVisible);

    private void OnOffsetVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetOffsetVisible(isVisible);

    private void OnTargetSelected(object? sender, QueryTreeSelection selection) => ViewModel?.SelectConfiguration(selection);

    private MenuFlyout? GetDeveloperMenu(QueryTreeSelection? selection)
        => ViewModel?.Configuration is { } configuration
            ? SnapshotTreeConfigurationMenu.Create(configuration, selection is not null, XamlRoot, CopyLayout)
            : null;

    private void CopyLayout()
    {
        if (ViewModel?.GetLayoutText() is { } text)
        {
            ClipboardText.Copy(text);
        }
    }

    private void ShowChange()
    {
        if (ViewModel is not { ChangeText.Length: > 0 } viewModel)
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
