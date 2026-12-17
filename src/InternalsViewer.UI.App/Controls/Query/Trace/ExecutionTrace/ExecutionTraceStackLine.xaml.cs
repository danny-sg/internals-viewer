using System.Collections.ObjectModel;
using System.Collections.Specialized;
using InternalsViewer.UI.App.Controls.Query.Timeline;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.ExecutionTrace;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Controls.Query.Trace.ExecutionTrace;

public sealed partial class ExecutionTraceStackLine : UserControl
{
    private const double EdgeTolerance = 0.5;

    private const double PageFraction = 0.5;

    public static readonly DependencyProperty CallsProperty =
        DependencyProperty.Register(nameof(Calls),
                                    typeof(ObservableCollection<ExecutionTraceStackCall>),
                                    typeof(ExecutionTraceStackLine),
                                    new PropertyMetadata(null, OnCallsChanged));

    public ObservableCollection<ExecutionTraceStackCall>? Calls
    {
        get => (ObservableCollection<ExecutionTraceStackCall>?)GetValue(CallsProperty);
        set => SetValue(CallsProperty, value);
    }

    public ExecutionTraceStackLine()
    {
        InitializeComponent();

        Viewer.AddHandler(PointerPressedEvent, new PointerEventHandler(OnPointerPressed), true);

        Viewer.AddHandler(PointerMovedEvent, new PointerEventHandler(OnPointerMoved), true);

        Viewer.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnPointerReleased), true);

        Viewer.PointerCaptureLost += OnPointerCaptureLost;
    }

    private bool IsDragging { get; set; }

    private double DragStart { get; set; }

    private double DragOffset { get; set; }

    private bool IsSnapPending { get; set; }

    public static Brush GetCallBackground(Windows.UI.Color colour) => new SolidColorBrush(colour);

    public static Brush GetCallForeground(Windows.UI.Color colour)
        => new SolidColorBrush(TimelineColours.IsLight(colour.ToSkColor()) ? Colors.Black : Colors.White);

    private void OnCallsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueSnap();

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateButtons();

        QueueSnap();
    }

    private void OnCallsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateButtons();

        QueueSnap();
    }

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) => UpdateButtons();

    private void OnPreviousClick(object sender, RoutedEventArgs e)
        => ScrollTo(Viewer.HorizontalOffset - Viewer.ViewportWidth * PageFraction);

    private void OnNextClick(object sender, RoutedEventArgs e)
        => ScrollTo(Viewer.HorizontalOffset + Viewer.ViewportWidth * PageFraction);

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(Viewer);

        if (e.Pointer.PointerDeviceType == PointerDeviceType.Touch
            || !point.Properties.IsLeftButtonPressed
            || Viewer.ScrollableWidth <= 0)
        {
            return;
        }

        DragStart = point.Position.X;

        DragOffset = Viewer.HorizontalOffset;

        IsDragging = Viewer.CapturePointer(e.Pointer);

        e.Handled = IsDragging;
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!IsDragging)
        {
            return;
        }

        var offset = DragOffset - (e.GetCurrentPoint(Viewer).Position.X - DragStart);

        Viewer.ChangeView(Math.Clamp(offset, 0, Viewer.ScrollableWidth), null, null, true);

        e.Handled = true;
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!IsDragging)
        {
            return;
        }

        IsDragging = false;

        Viewer.ReleasePointerCapture(e.Pointer);

        e.Handled = true;
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e) => IsDragging = false;

    private void ScrollTo(double offset) => Viewer.ChangeView(Math.Clamp(offset, 0, Viewer.ScrollableWidth), null, null);

    private void QueueSnap()
    {
        if (IsSnapPending)
        {
            return;
        }

        IsSnapPending = true;

        DispatcherQueue.TryEnqueue(Snap);
    }

    private void Snap()
    {
        IsSnapPending = false;

        if (!IsDragging)
        {
            Viewer.ChangeView(Viewer.ScrollableWidth, null, null, true);
        }
    }

    private void UpdateButtons()
    {
        var visibility = CallRepeater.ActualWidth > ActualWidth ? Visibility.Visible : Visibility.Collapsed;

        PreviousButton.Visibility = visibility;

        NextButton.Visibility = visibility;

        PreviousButton.IsEnabled = Viewer.HorizontalOffset > EdgeTolerance;

        NextButton.IsEnabled = Viewer.HorizontalOffset < Viewer.ScrollableWidth - EdgeTolerance;
    }

    private static void OnCallsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var line = (ExecutionTraceStackLine)d;

        if (e.OldValue is ObservableCollection<ExecutionTraceStackCall> previous)
        {
            previous.CollectionChanged -= line.OnCallsCollectionChanged;
        }

        if (e.NewValue is ObservableCollection<ExecutionTraceStackCall> calls)
        {
            calls.CollectionChanged += line.OnCallsCollectionChanged;
        }

        line.CallRepeater.ItemsSource = e.NewValue;

        line.QueueSnap();
    }
}
