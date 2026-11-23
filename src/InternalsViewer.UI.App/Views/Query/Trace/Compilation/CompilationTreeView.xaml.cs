using System;
using System.ComponentModel;
using System.Linq;
using InternalsViewer.UI.App.Controls.Query.Timeline;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;
using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Views.Query.Trace.Compilation;

public sealed partial class CompilationTreeView : UserControl, IDisposable
{
    private const string StageEndGlyph = "\uE893";

    public CompilationTreeView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
    }

    public CompilationTreeViewModel? ViewModel => DataContext as CompilationTreeViewModel;

    private CompilationTreeViewModel? Subscribed { get; set; }

    private bool IsShowingRoots { get; set; }

    public void Dispose()
    {
        DataContextChanged -= OnDataContextChanged;

        Subscribe(null);

        TreeControl.Dispose();
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        Subscribe(ViewModel);

        Bindings.Update();

        ShowChange();

        ShowStages();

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
        else if (e.PropertyName == nameof(CompilationTreeViewModel.Stages))
        {
            ShowStages();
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

        RootBox.SelectedIndex = ViewModel?.SelectedRoot is { } selected ? roots.ToList().IndexOf(selected) : -1;

        IsShowingRoots = false;
    }

    private void OnRootSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsShowingRoots || ViewModel is not { } viewModel || RootBox.SelectedIndex < 0 || RootBox.SelectedIndex >= viewModel.Roots.Count)
        {
            return;
        }

        viewModel.SelectedRoot = viewModel.Roots[RootBox.SelectedIndex];
    }

    private void ShowStages()
    {
        StageBar.PrimaryCommands.Clear();

        if (ViewModel is not { } viewModel)
        {
            return;
        }

        foreach (var stage in viewModel.Stages)
        {
            StageBar.PrimaryCommands.Add(CreateStageButton(viewModel, stage));
        }
    }

    private static AppBarButton CreateStageButton(CompilationTreeViewModel viewModel, CompilationTreeStage stage)
    {
        var button = new AppBarButton
        {
            Label = stage.Name,
            Icon = new FontIcon { Glyph = StageEndGlyph }
        };

        ToolTipService.SetToolTip(button, $"Show the Result of {stage.Name}");

        button.Click += (_, _) => viewModel.JumpTo(stage);

        return button;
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
