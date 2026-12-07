using System.Collections.Generic;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Views.Query.Trace.ExecutionTrace;

public sealed partial class ExecutionTraceView : UserControl, IDisposable
{
    public ExecutionTraceView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;

        TreeControl.RouteChanged += OnRouteChanged;

        TreeControl.FieldsReset += OnFieldsReset;

        TreeControl.NodeWidthsChanged += OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged += OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged += OnOffsetVisibleChanged;
    }

    public ExecutionTraceViewModel? ViewModel => DataContext as ExecutionTraceViewModel;

    public void Dispose()
    {
        DataContextChanged -= OnDataContextChanged;

        TreeControl.RouteChanged -= OnRouteChanged;

        TreeControl.FieldsReset -= OnFieldsReset;

        TreeControl.NodeWidthsChanged -= OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged -= OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged -= OnOffsetVisibleChanged;

        TreeControl.Dispose();
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        TreeControl.SetIndicator(ViewModel?.Indicator);

        Bindings.Update();
    }

    private void OnRouteChanged(object? sender, long? node) => ViewModel?.SelectPath(node);

    private void OnNodeWidthsChanged(object? sender, IReadOnlyDictionary<long, double?> widths) => ViewModel?.SetNodeWidths(widths);

    private void OnFieldsReset(object? sender, EventArgs e) => ViewModel?.ResetAllFields();

    private void OnActivityVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetActivityVisible(isVisible);

    private void OnOffsetVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetOffsetVisible(isVisible);
}
