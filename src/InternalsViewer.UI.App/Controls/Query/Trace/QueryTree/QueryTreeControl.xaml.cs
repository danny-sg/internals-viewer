using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using static InternalsViewer.UI.App.Controls.Query.Trace.QueryTree.QueryTreeTextMeasurer;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl : UserControl, IDisposable
{
    private const double DragThreshold = 3;

    private const double ToolTipGap = 14;

    private const double ToolTipPadding = 12;

    private const double ChevronMargin = 8;

    private const double LineHitDistance = 4;

    private const double ResizeInside = 2;

    private const double ResizeOutside = 4;

    private const double FitShare = 0.5;

    private const string ExpandText = "Expand";

    private const string CollapseText = "Collapse";

    private const string ExpandAllText = "Expand All";

    private const string CollapseAllText = "Collapse All";

    private const string SetStartText = "Set Start";

    private const string ClearStartText = "Clear Start";

    private const string EmbedText = "Embed";

    private const string ClearEmbedText = "Clear Embed";

    private const string OpenInNewTabText = "Open in New Tab";

    private const string DefaultFieldsText = "Default";

    private const string ResetAllFieldsText = "Reset All";

    private const string ResetWidthText = "Reset Width";

    private const string ResetAllWidthsText = "Reset All Widths";

    private const string ActivityBarText = "Activity Bar";

    private const string OffsetsText = "Offsets";

    private const string CopyText = "Copy";

    private const float FocusMargin = 24;

    public static readonly DependencyProperty SceneProperty =
        DependencyProperty.Register(nameof(Scene),
                                    typeof(QueryTreeScene),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(null, OnSceneChanged));

    public QueryTreeScene? Scene
    {
        get => (QueryTreeScene?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public static readonly DependencyProperty ProgressProperty =
        DependencyProperty.Register(nameof(Progress),
                                    typeof(double),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(0d, OnProgressChanged));

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public static readonly DependencyProperty IsActivityVisibleProperty =
        DependencyProperty.Register(nameof(IsActivityVisible),
                                    typeof(bool),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(false));

    public bool IsActivityVisible
    {
        get => (bool)GetValue(IsActivityVisibleProperty);
        set => SetValue(IsActivityVisibleProperty, value);
    }

    public static readonly DependencyProperty IsOffsetVisibleProperty =
        DependencyProperty.Register(nameof(IsOffsetVisible),
                                    typeof(bool),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(false));

    public bool IsOffsetVisible
    {
        get => (bool)GetValue(IsOffsetVisibleProperty);
        set => SetValue(IsOffsetVisibleProperty, value);
    }

    public static readonly DependencyProperty IsDataChangeVisibleProperty =
        DependencyProperty.Register(nameof(IsDataChangeVisible),
                                    typeof(bool),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(true, OnIsDataChangeVisibleChanged));

    public bool IsDataChangeVisible
    {
        get => (bool)GetValue(IsDataChangeVisibleProperty);
        set => SetValue(IsDataChangeVisibleProperty, value);
    }

    public static readonly DependencyProperty ExpandAllCommandProperty =
        DependencyProperty.Register(nameof(ExpandAllCommand),
                                    typeof(ICommand),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(null));

    public ICommand? ExpandAllCommand
    {
        get => (ICommand?)GetValue(ExpandAllCommandProperty);
        set => SetValue(ExpandAllCommandProperty, value);
    }

    public static readonly DependencyProperty CollapseAllCommandProperty =
        DependencyProperty.Register(nameof(CollapseAllCommand),
                                    typeof(ICommand),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(null));

    public ICommand? CollapseAllCommand
    {
        get => (ICommand?)GetValue(CollapseAllCommandProperty);
        set => SetValue(CollapseAllCommandProperty, value);
    }

    public static readonly DependencyProperty ClearBreakpointsCommandProperty =
        DependencyProperty.Register(nameof(ClearBreakpointsCommand),
                                    typeof(ICommand),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(null));

    public ICommand? ClearBreakpointsCommand
    {
        get => (ICommand?)GetValue(ClearBreakpointsCommandProperty);
        set => SetValue(ClearBreakpointsCommandProperty, value);
    }

    public QueryTreeControl()
    {
        InitializeComponent();

        IndicatorOverlay = new TraceIndicatorOverlay(TreeCanvas.Invalidate);

        RootGrid.Children.Add(IndicatorOverlay.Text);

        TreeCanvas.PaintSurface += OnPaintSurface;
        TreeCanvas.PointerPressed += OnPointerPressed;
        TreeCanvas.PointerMoved += OnPointerMoved;
        TreeCanvas.PointerReleased += OnPointerReleased;
        TreeCanvas.PointerCaptureLost += OnPointerCaptureLost;
        TreeCanvas.PointerExited += OnPointerExited;
        TreeCanvas.PointerWheelChanged += OnPointerWheelChanged;
        TreeCanvas.RightTapped += OnRightTapped;
        TreeCanvas.DoubleTapped += OnDoubleTapped;
        TreeCanvas.SizeChanged += OnCanvasSizeChanged;

        ActualThemeChanged += OnActualThemeChanged;

        Loaded += OnLoaded;
    }

    public event EventHandler<long?>? RouteChanged;

    public event EventHandler? FieldsReset;

    public event EventHandler<IReadOnlyDictionary<long, double?>>? NodeWidthsChanged;

    public event EventHandler<bool>? ActivityVisibleChanged;

    public event EventHandler<bool>? OffsetVisibleChanged;

    private QueryTreePaints Paints { get; } = new();

    private TraceIndicatorOverlay IndicatorOverlay { get; }

    private CanvasViewport Viewport { get; } = new();

    private bool IsThemeDirty { get; set; } = true;

    private bool IsPressed { get; set; }

    private bool IsPanning { get; set; }

    private Point PressPoint { get; set; }

    private SKPoint PressOffset { get; set; }

    private QueryTreeNode? PressNode { get; set; }

    private QueryTreeRow? PressRow { get; set; }

    private Action? PressToggle { get; set; }

    private QueryTreeNode? ResizeNode { get; set; }

    private double ResizeWidth { get; set; }

    private QueryTreeNode? HoveredNode { get; set; }

    private QueryTreeRow? HoveredRow { get; set; }

    private QueryTreeLabelCell? HoveredLabel { get; set; }

    private QueryTreeConnection? HoveredConnection { get; set; }

    private QueryTreeConnection? SelectedConnection { get; set; }

    private long? RouteStart { get; set; }

    private QueryTreeValueRoute SelectedRoute { get; set; } = QueryTreeValueRoute.Empty;

    private QueryTreeFlow Flow { get; set; } = QueryTreeFlow.Empty;

    private Dictionary<(long Source, int Row, long Target, int TargetRow),
                       (HighlightFade Fade, bool IsActual, bool IsCopy)> FlowFades { get; } = [];

    private HashSet<(long Source, int Row, long Target, int TargetRow)> FlowKeys { get; set; } = [];

    private bool IsFlowFrameAttached { get; set; }

    private Point? HoverPoint { get; set; }

    private QueryTreePinnedBand? PinnedBand { get; set; }

    private int FocusNode { get; set; } = -1;

    private InputSystemCursorShape CursorShape { get; set; } = InputSystemCursorShape.Arrow;

    private bool IsStepBack { get; set; }

    private UIElement? KeyRoot { get; set; }

    private KeyEventHandler ShiftHandler => field ??= OnShiftChanged;

    public void Dispose()
    {
        TreeCanvas.PaintSurface -= OnPaintSurface;
        TreeCanvas.PointerPressed -= OnPointerPressed;
        TreeCanvas.PointerMoved -= OnPointerMoved;
        TreeCanvas.PointerReleased -= OnPointerReleased;
        TreeCanvas.PointerCaptureLost -= OnPointerCaptureLost;
        TreeCanvas.PointerExited -= OnPointerExited;
        TreeCanvas.PointerWheelChanged -= OnPointerWheelChanged;
        TreeCanvas.RightTapped -= OnRightTapped;
        TreeCanvas.DoubleTapped -= OnDoubleTapped;
        TreeCanvas.SizeChanged -= OnCanvasSizeChanged;

        ActualThemeChanged -= OnActualThemeChanged;

        Loaded -= OnLoaded;

        SetKeyRoot(null);

        SetHover(null, null);

        SetIndicator(null);

        SetFlowFrameAttached(false);

        IndicatorOverlay.Dispose();

        Paints.Dispose();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        IsThemeDirty = true;

        UpdateExtent();

        TreeCanvas.Invalidate();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        IsThemeDirty = true;

        TreeCanvas.Invalidate();
    }

    private void ApplyTheme()
    {
        Paints.Accent = GetColour(AccentProbe, Paints.Accent);
        Paints.Link = GetColour(LinkProbe, Paints.Link);
        Paints.Text = GetColour(TextProbe, Paints.Text);
        Paints.Heading = GetColour(HeadingProbe, Paints.Heading);
        Paints.HoverFill = GetColour(HoverProbe, Paints.HoverFill);
        Paints.Step = GetColour(StepProbe, Paints.Step);

        IndicatorOverlay.Paints.Apply(ActualTheme == ElementTheme.Dark, Paints.Accent);
    }

    private static SKColor GetColour(Border probe, SKColor fallback)
        => probe.Background is SolidColorBrush brush
            ? new SKColor(brush.Color.R, brush.Color.G, brush.Color.B, brush.Color.A)
            : fallback;

    private void SetScene(QueryTreeScene? scene)
    {
        Trimmed.Clear();

        var hovered = HoveredNode is { } node ? scene?.Nodes.FirstOrDefault(n => n.Id == node.Id) : null;

        if (hovered is null)
        {
            SetHover(null, null);
        }
        else
        {
            HoveredNode = hovered;

            HoveredRow = null;
        }

        HoveredCell = null;

        HoveredLabel = null;

        KeepPress(scene);

        HoveredConnection = FindConnection(scene, HoveredConnection);

        SelectedConnection = FindConnection(scene, SelectedConnection);

        Flow = scene is null ? QueryTreeFlow.Empty : new QueryTreeFlow(scene.Nodes, scene.Lineage);

        UpdateChanges(scene);

        UpdateFlows(scene);

        ValueCells = GetValueCells(scene);

        UpdateRoute(scene);

        UpdateExtent();

        ShowFocus(scene);

        RevealPendingIndicator();

        if (HoverPoint is { } point)
        {
            UpdateHover(point);
        }

        TreeCanvas.Invalidate();
    }

    private void ShowFocus(QueryTreeScene? scene)
    {
        if (scene is null || scene.Focus < 0 || scene.Focus == FocusNode)
        {
            return;
        }

        FocusNode = scene.Focus;

        if (scene.Nodes.FirstOrDefault(n => n.Id == scene.Focus) is not { } node)
        {
            return;
        }

        if (Viewport.SetOffset((float)node.X * Viewport.Zoom - FocusMargin, (float)node.Y * Viewport.Zoom - FocusMargin))
        {
            SyncScrollBars();
        }
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(TreeCanvas);

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        IsRevealPending = false;

        Focus(FocusState.Pointer);

        if (Indicator is { } indicator && IndicatorOverlay.Press(ToSkPoint(point.Position), indicator))
        {
            HideToolTip();

            TreeCanvas.CapturePointer(e.Pointer);

            e.Handled = true;

            return;
        }

        IsPressed = true;

        IsPanning = false;

        PressPoint = point.Position;

        PressOffset = new SKPoint(Viewport.OffsetX, Viewport.OffsetY);

        ResizeNode = HitResizeEdge(point.Position);

        ResizeWidth = ResizeNode?.Width ?? 0;

        PressToggle = ResizeNode is null ? HitContainerAction(point.Position) : null;

        PressNode = PressToggle is null && ResizeNode is null ? HitTest(point.Position) : null;

        PressRow = HitRow(PressNode, point.Position);

        HideToolTip();

        TreeCanvas.CapturePointer(e.Pointer);

        e.Handled = true;
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var position = e.GetCurrentPoint(TreeCanvas).Position;

        if (IndicatorOverlay.Drag(ToSkPoint(position)))
        {
            e.Handled = true;

            return;
        }

        if (!IsPressed)
        {
            SetKeyRoot(XamlRoot?.Content);

            SetStepBack(e.KeyModifiers.HasFlag(VirtualKeyModifiers.Shift));

            UpdateHover(position);

            return;
        }

        if (ResizeNode is { } resized)
        {
            ResizeWidth = Math.Max(QueryTreeNode.MinimumWidth, resized.Width + (position.X - PressPoint.X) / Viewport.Zoom);

            TreeCanvas.Invalidate();

            e.Handled = true;

            return;
        }

        if (!IsPanning && Distance(PressPoint, position) > DragThreshold)
        {
            IsPanning = true;

            SetCursor(InputSystemCursorShape.SizeAll);
        }

        if (IsPanning && Viewport.SetOffset(PressOffset.X - (float)(position.X - PressPoint.X),
                                            PressOffset.Y - (float)(position.Y - PressPoint.Y)))
        {
            SyncScrollBars();

            TreeCanvas.Invalidate();
        }

        e.Handled = true;
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (IndicatorOverlay.Release() || !IsPressed)
        {
            TreeCanvas.ReleasePointerCapture(e.Pointer);

            UpdateHover(e.GetCurrentPoint(TreeCanvas).Position);

            return;
        }

        var position = e.GetCurrentPoint(TreeCanvas).Position;

        var hit = GetHit(position);

        if (ResizeNode is { } resized)
        {
            if (Math.Abs(ResizeWidth - resized.Width) >= 1)
            {
                SetWidths(new Dictionary<long, double?> { [resized.Id] = ResizeWidth });
            }
        }
        else if (!IsPanning
                 && IsSelecting
                 && PressNode is { } selected
                 && ReferenceEquals(hit.Node, selected)
                 && !(PressRow is { Toggle: not null } && IsOnChevron(selected, position))
                 && !(PressRow is null && HitSummaryToggle(selected, position) is not null))
        {
            Select(selected, PressRow is { } pressed && ReferenceEquals(hit.Row, pressed) ? pressed : null);
        }
        else if (!IsPanning && PressNode is { } node && ReferenceEquals(hit.Node, node))
        {
            if (PressRow is { } row && ReferenceEquals(hit.Row, row))
            {
                if (HitBreakpoint(hit) is { } breakpoint)
                {
                    breakpoint.ToggleBreakpoint();
                }
                else if (HitStepWatch(hit) is { } stepWatch)
                {
                    (e.KeyModifiers.HasFlag(VirtualKeyModifiers.Shift) ? stepWatch.StepPrevious : stepWatch.StepNext)?.Invoke();
                }
                else if (HitLabelCell(hit)?.Open is { } labelOpen)
                {
                    labelOpen();
                }
                else if (row.Toggle is { } toggle && IsOnChevron(node, position))
                {
                    toggle();
                }
                else if (HitCell(hit) is { Open: { } openCell })
                {
                    openCell();
                }
                else if (row is { IsData: true, Node: { } rowNode })
                {
                    SelectRoute(rowNode);
                }
                else
                {
                    row.Open?.Invoke();
                }
            }
            else if (HitHeaderBreakpoint(node, position) is { } header)
            {
                header.ToggleBreakpoint();
            }
            else if (HitSummaryToggle(node, position) is { } toggleSummary)
            {
                toggleSummary();
            }
            else if (IsOnValue(node, position))
            {
                SelectRoute(node.Id);
            }
            else
            {
                node.Open?.Invoke();
            }
        }
        else if (!IsPanning && PressToggle is { } toggle && ReferenceEquals(HitContainerAction(position), toggle))
        {
            toggle();
        }
        else if (!IsPanning && IsSelecting && PressNode is null && PressToggle is null && HitContainer(position) is { } container)
        {
            SelectContainer(container);
        }
        else if (!IsPanning && PressNode is null && PressToggle is null)
        {
            SelectedConnection = HitConnection(position);

            SelectRoute(null);
        }

        EndPointer();

        TreeCanvas.ReleasePointerCapture(e.Pointer);

        UpdateHover(e.GetCurrentPoint(TreeCanvas).Position);

        e.Handled = true;
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e) => EndPointer();

    private void EndPointer()
    {
        IndicatorOverlay.Release();

        IsPressed = false;

        IsPanning = false;

        PressNode = null;

        PressRow = null;

        PressToggle = null;

        if (ResizeNode is not null)
        {
            ResizeNode = null;

            TreeCanvas.Invalidate();
        }

        SetCursor(InputSystemCursorShape.Arrow);
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (IsPressed)
        {
            return;
        }

        HoverPoint = null;

        SetKeyRoot(null);

        SetHover(null, null);

        SetHoveredCell(null);

        SetHoveredLabel(null);

        SetHoveredConnection(null);

        SetHoveredHeader(null, null);

        HideToolTip();

        SetCursor(InputSystemCursorShape.Arrow);
    }

    private void UpdateHover(Point position)
    {
        HoverPoint = position;

        if (IndicatorOverlay.GetHit(ToSkPoint(position)) is { } indicatorHit)
        {
            SetHover(null, null);

            SetHoveredCell(null);

            SetHoveredLabel(null);

            SetHoveredConnection(null);

            SetHoveredHeader(null, null);

            HideToolTip();

            SetCursor(indicatorHit == TraceIndicatorHit.Body ? InputSystemCursorShape.SizeAll : InputSystemCursorShape.Hand);

            return;
        }

        var hit = GetHit(position);

        var (node, row) = (hit.Node, hit.Row);

        var cell = HitCell(hit);

        var label = HitLabelCell(hit);

        SetHover(node, row);

        SetHoveredCell(cell);

        SetHoveredLabel(label);

        SetHoveredConnection(node is null ? HitConnection(position) : null);

        UpdateHoveredHeader(node, row, position);

        var breakpoint = HitContainerBreakpoint(position)
                         ?? HitBreakpoint(hit)
                         ?? (node is not null && row is null ? HitHeaderBreakpoint(node, position) : null);

        var summary = node is not null && row is null ? HitSummaryToggle(node, position) : null;

        var stepWatch = HitStepWatch(hit);

        var open = summary ?? (row is null ? node?.Open : cell is { Open: { } openCell } ? openCell : row.Open);

        var isValue = row is { IsData: true, Node: not null }
                      || node is not null && row is null && IsOnValue(node, position)
                      || label?.Open is not null;

        SetCursor(HitResizeEdge(position) is not null
                      ? InputSystemCursorShape.SizeWestEast
                      : open is not null || isValue || breakpoint is not null || stepWatch is not null || HoveredConnection is not null
                          ? InputSystemCursorShape.Hand
                          : InputSystemCursorShape.Arrow);

        var toolTip = breakpoint is { } hitBreakpoint
            ? hitBreakpoint.IsBreakpoint ? ClearBreakpointText : SetBreakpointText
            : stepWatch is not null ? IsStepBack ? StepPreviousText : StepNextText
            : summary is not null ? node is { IsSummary: true } ? ShowDetailText : ShowSummaryText
            : row?.ToolTip ?? node?.ToolTip;

        if (toolTip is { Length: > 0 })
        {
            OpenToolTip(toolTip, position, breakpoint is { IsBreakpoint: false });
        }
        else
        {
            HideToolTip();
        }
    }

    private void SetHover(QueryTreeNode? node, QueryTreeRow? row)
    {
        if (ReferenceEquals(node, HoveredNode) && ReferenceEquals(row, HoveredRow))
        {
            return;
        }

        (HoveredRow is null ? HoveredNode?.Hover : HoveredRow.Hover)?.Invoke(false);

        HoveredNode = node;

        HoveredRow = row;

        (HoveredRow is null ? HoveredNode?.Hover : HoveredRow.Hover)?.Invoke(true);

        TreeCanvas.Invalidate();
    }

    private void SetHoveredLabel(QueryTreeLabelCell? label)
    {
        if (label == HoveredLabel)
        {
            return;
        }

        HoveredLabel = label;

        TreeCanvas.Invalidate();
    }

    private QueryTreeNode? HitTest(Point position)
    {
        if (GetHitScene(position) is not ({ } scene, var point))
        {
            return null;
        }

        return scene.Nodes.FirstOrDefault(n => Contains(point, n.X, n.Y, n.Width, n.Height));
    }

    private PointerHit GetHit(Point position)
    {
        var node = HitTest(position);

        if (node is null || HitRow(node, position) is not { } row)
        {
            return new PointerHit(node, null);
        }

        var view = GetView(node);

        var rect = GetNodeRect(node, view);

        var unit = view.Zoom * view.Scale;

        return new PointerHit(node, row)
        {
            Rect = rect,
            Columns = Paints.Measurer.GetRowColumns(node, rect, unit),
            X = (float)(position.X * view.Scale),
            Unit = unit,
            Zoom = view.Zoom
        };
    }

    private void OnDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        var position = e.GetPosition(TreeCanvas);

        if (IndicatorOverlay.GetHit(ToSkPoint(position)) is not null)
        {
            e.Handled = true;

            return;
        }

        if (HitResizeEdge(position) is { } edge)
        {
            SetWidths(new Dictionary<long, double?> { [edge.Id] = Math.Min(Paints.Measurer.GetFitWidth(edge), GetFitLimit()) });
        }
        else if (GetHit(position) is { Node: { } node } hit
                 && IsResizable(node)
                 && ToContent(position, node).Y >= node.Y + node.RowsTop
                 && !IsOnChevron(node, position)
                 && HitBreakpoint(hit) is null
                 && HitStepWatch(hit) is null)
        {
            var width = Math.Min(Paints.Measurer.GetFitWidth(node, hit.Row), GetFitLimit());

            if (width > node.Width)
            {
                SetWidths(new Dictionary<long, double?> { [node.Id] = width });
            }
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void SetWidths(Dictionary<long, double?> widths) => NodeWidthsChanged?.Invoke(this, widths);

    private double GetFitLimit() => FitShare * TreeCanvas.ActualWidth / Viewport.Zoom;

    private static bool IsResizable(QueryTreeNode node)
        => node is { IsStage: false } and not { IsContainerCollapsed: true, Operator: not null };

    private QueryTreeNode? HitResizeEdge(Point position)
    {
        if (GetHitScene(position) is not ({ } scene, var point))
        {
            return null;
        }

        return scene.Nodes.FirstOrDefault(n => IsResizable(n)
                                               && point.X >= n.X + n.Width - ResizeInside / Viewport.Zoom
                                               && point.X <= n.X + n.Width + ResizeOutside / Viewport.Zoom
                                               && point.Y >= (n.Operator is null ? n.Y : n.Y + QueryTreeNode.OperatorHeight)
                                               && point.Y < n.Y + n.Height);
    }

    private QueryTreeContainer? HitContainer(Point position)
    {
        if (GetHitScene(position) is not ({ } scene, var point))
        {
            return null;
        }

        var index = scene.Containers.FindLastIndex(c => Contains(point, c.X, c.Y, c.Width, c.Height));

        return index >= 0 ? scene.Containers[index] : null;
    }

    private static bool Contains(SKPoint point, double x, double y, double width, double height)
        => point.X >= x && point.X < x + width && point.Y >= y && point.Y < y + height;

    private QueryTreePinnedBand? GetPinnedBand()
    {
        if (Scene is not { PinnedBandHeight: > 0 } scene)
        {
            return null;
        }

        var (x, y) = ((double)Viewport.OffsetX / Viewport.Zoom, (double)Viewport.OffsetY / Viewport.Zoom);

        if (PinnedBand is not { } band || !ReferenceEquals(band.Scene, scene) || band.ShiftX != x || band.ShiftY != y)
        {
            PinnedBand = new QueryTreePinnedBand(scene, x, y);
        }

        return PinnedBand;
    }

    private bool IsPinned(QueryTreeNode node) => Scene?.IsInPinnedBand(node.Y) == true;

    private SKPoint ToPinnedContent(Point position) => new((float)(position.X / Viewport.Zoom), (float)(position.Y / Viewport.Zoom));

    private SKPoint ToContent(Point position, QueryTreeNode node)
        => IsPinned(node) ? ToPinnedContent(position) : Viewport.ToContent(position.X, position.Y);

    private (QueryTreeScene Scene, SKPoint Point)? GetHitScene(Point position)
    {
        if (Scene is not { } scene)
        {
            return null;
        }

        if (GetPinnedBand() is not { } band)
        {
            return (scene, Viewport.ToContent(position.X, position.Y));
        }

        var pinned = ToPinnedContent(position);

        return scene.IsInPinnedBand(pinned.Y) ? (band.Band, pinned) : (band.Tree, Viewport.ToContent(position.X, position.Y));
    }

    private static QueryTreeConnection? FindConnection(QueryTreeScene? scene, QueryTreeConnection? connection)
        => connection is null
            ? null
            : scene?.Connections.FirstOrDefault(c => c.Source == connection.Source
                                                     && c.Row == connection.Row
                                                     && c.Target == connection.Target);

    private static double GetDistance(double x, double y, QueryTreeLine line)
    {
        var (dx, dy) = (line.X2 - line.X1, line.Y2 - line.Y1);

        var length = dx * dx + dy * dy;

        var along = length == 0 ? 0 : Math.Clamp(((x - line.X1) * dx + (y - line.Y1) * dy) / length, 0, 1);

        var (nearX, nearY) = (line.X1 + along * dx, line.Y1 + along * dy);

        return Math.Sqrt((x - nearX) * (x - nearX) + (y - nearY) * (y - nearY));
    }

    private QueryTreeConnection? HitConnection(Point position)
    {
        if (GetHitScene(position) is not ({ } scene, var point))
        {
            return null;
        }

        var nearest = LineHitDistance / Viewport.Zoom;

        QueryTreeConnection? found = null;

        foreach (var connection in scene.Connections)
        {
            foreach (var line in connection.Lines)
            {
                var distance = GetDistance(point.X, point.Y, line);

                if (distance <= nearest)
                {
                    nearest = distance;

                    found = connection;
                }
            }
        }

        return found;
    }

    private void SetHoveredConnection(QueryTreeConnection? connection)
    {
        if (ReferenceEquals(connection, HoveredConnection))
        {
            return;
        }

        HoveredConnection = connection;

        TreeCanvas.Invalidate();
    }

    private Action? HitContainerToggle(Point position)
    {
        if (GetHitScene(position) is not ({ } scene, var point))
        {
            return null;
        }

        return scene.Containers.FindLast(c => c.Toggle is not null
                                              && point.Y >= c.Y
                                              && point.Y < c.Y + QueryTreeNode.OperatorHeight
                                              && IsOnChevron(point.X, c.X + c.Width)
                                              && point.X < c.X + c.Width).Toggle;
    }

    private void KeepPress(QueryTreeScene? scene)
    {
        var index = PressNode is { } pressed && PressRow is { } row ? GetRowIndex(pressed, row) : -1;

        var node = PressNode is { } previous ? scene?.Nodes.FirstOrDefault(n => n.Id == previous.Id) : null;

        PressNode = node;

        PressRow = node is not null && index >= 0 && index < node.Rows.Count ? node.Rows[index] : null;
    }

    private void SelectRoute(long? node)
    {
        RouteStart = node;

        if (node is not null)
        {
            SelectedConnection = null;
        }

        UpdateRoute(Scene);

        TreeCanvas.Invalidate();
    }

    private void UpdateRoute(QueryTreeScene? scene)
    {
        SelectedRoute = RouteStart is { } start && scene is not null
            ? QueryTreeValueRoute.Create([start], scene)
            : QueryTreeValueRoute.Empty;

        RouteChanged?.Invoke(this, RouteStart);
    }

    private void UpdateFlows(QueryTreeScene? scene)
    {
        var now = Environment.TickCount64;

        var shown = new HashSet<(long Source, int Row, long Target, int TargetRow)>();

        var updated = scene is { Lineage.Updated.Count: > 0 }
            ? QueryTreeValueRoute.Create(scene.Lineage.Updated, scene)
            : QueryTreeValueRoute.Empty;

        foreach (var connection in scene?.Connections ?? [])
        {
            var key = GetFlowKey(connection);

            shown.Add(key);

            var isCopyHit = updated.IsCopyHit(connection);

            if (IsDataChangeVisible
                && HadData(connection, key)
                && (isCopyHit || (updated.IsOnRoute(connection) && !updated.IsObjectLink(connection))))
            {
                var fade = FlowFades.TryGetValue(key, out var lit) ? lit.Fade : new HighlightFade();

                fade.Light(now);

                FlowFades[key] = (fade, updated.IsActual(connection), isCopyHit);
            }
            else if (FlowFades.TryGetValue(key, out var faded))
            {
                faded.Fade.Fade(now);
            }
        }

        foreach (var key in FlowFades.Keys.Where(k => !shown.Contains(k)).ToList())
        {
            FlowFades.Remove(key);
        }

        FlowKeys = shown;

        SetFlowFrameAttached(IsFading(now));
    }

    private bool HadData(QueryTreeConnection connection, (long Source, int Row, long Target, int TargetRow) key)
        => FlowKeys.Contains(key) && (connection.TargetRow < 0 || ValueCells.Contains((connection.Target, connection.TargetRow, -1)));

    private static (long Source, int Row, long Target, int TargetRow) GetFlowKey(QueryTreeConnection connection)
        => (connection.Source, connection.Row, connection.Target, connection.TargetRow);

    private void SetFlowFrameAttached(bool isAttached)
    {
        if (isAttached == IsFlowFrameAttached)
        {
            return;
        }

        IsFlowFrameAttached = isAttached;

        if (isAttached)
        {
            CompositionTarget.Rendering += OnFlowFrame;
        }
        else
        {
            CompositionTarget.Rendering -= OnFlowFrame;
        }
    }

    private void OnFlowFrame(object? sender, object e)
    {
        TreeCanvas.Invalidate();

        var now = Environment.TickCount64;

        if (!IsFading(now))
        {
            SetFlowFrameAttached(false);
        }
    }

    private bool IsOnValue(QueryTreeNode node, Point position)
        => node is { IsData: true, Rows.Count: 0, Detail.Length: > 0 } && IsBelowTitle(node, position);

    private static QueryTreeLabelCell? HitLabelCell(in PointerHit hit)
    {
        if (hit is not { Node: { } node, Row: { } row } || GetRowIndex(node, row) is not (>= 0 and var index))
        {
            return null;
        }

        for (var column = 0; column < row.Depth; column++)
        {
            if (hit.X >= GetCellLeft(hit.Rect, hit.Columns, column) && hit.X < hit.Columns.GetLeftLine(column + 1))
            {
                return QueryTreeRowLabel.GetLabelIndex(node.Rows, index, column) is >= 0 and var label
                    ? new QueryTreeLabelCell(node.Rows[label], column)
                    : null;
            }
        }

        return null;
    }

    private static QueryTreeCell? HitCell(in PointerHit hit)
    {
        if (hit.Row is not { Cells.Count: > 0 } row)
        {
            return null;
        }

        var columns = hit.Columns;

        for (var cell = 0; cell < Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth)); cell++)
        {
            if (hit.X >= columns.Cells[row.Depth][cell] && hit.X < columns.GetCellRight(row.Depth, cell))
            {
                return row.Cells[cell];
            }
        }

        return null;
    }

    private static QueryTreeRow? GetLabelRow(QueryTreeNode node, QueryTreeRow row)
    {
        if (GetRowIndex(node, row) is not (>= 0 and var index))
        {
            return null;
        }

        var start = index;

        while (start > 0 && node.Rows[start].Label.Length == 0 && node.Rows[start - 1].Depth >= row.Depth)
        {
            start--;
        }

        return node.Rows[start] is { Depth: > 0 } labelled
               && labelled.Depth == row.Depth
               && (labelled.ToggleList is not null || labelled.LabelOpen is not null)
            ? labelled
            : null;
    }

    private bool IsOnChevron(QueryTreeNode node, Point position) => IsOnChevron(ToContent(position, node).X, node.X + node.Width);

    private static bool IsOnChevron(double x, double right) => x >= right - QueryTreeNode.ChevronSpace - ChevronMargin;

    private QueryTreeRow? HitRow(QueryTreeNode? node, Point position)
    {
        if (node is not { Rows.Count: > 0 })
        {
            return null;
        }

        var point = ToContent(position, node);

        var offset = point.Y - node.Y - node.RowsTop;

        var index = (int)Math.Floor(offset / QueryTreeNode.RowHeight);

        return offset >= 0 && index < node.Rows.Count ? node.Rows[index] : null;
    }

    private void OpenToolTip(string text, Point position, bool isSetBreakpoint)
    {
        SetToolTipBackground(isSetBreakpoint);

        ToolTipText.Text = text;

        ToolTipPopup.IsOpen = true;

        ToolTipText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        var width = ToolTipText.DesiredSize.Width + ToolTipPadding;

        var left = position.X + ToolTipGap + width > TreeCanvas.ActualWidth
            ? position.X - ToolTipGap - width
            : position.X + ToolTipGap;

        ToolTipPopup.HorizontalOffset = Math.Max(0, left);

        ToolTipPopup.VerticalOffset = position.Y + ToolTipGap;
    }

    private void HideToolTip() => ToolTipPopup.IsOpen = false;

    private void SetCursor(InputSystemCursorShape shape)
    {
        if (shape == CursorShape)
        {
            return;
        }

        CursorShape = shape;

        ProtectedCursor = InputSystemCursor.Create(shape);
    }

    private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(TreeCanvas);

        var delta = point.Properties.MouseWheelDelta;

        IsRevealPending = false;

        HideToolTip();

        var changed = point.Properties.IsHorizontalMouseWheel
            ? Viewport.SetOffset(Viewport.OffsetX + delta, Viewport.OffsetY)
            : IsKeyDown(VirtualKey.Control)
                ? Viewport.ZoomAt(delta, point.Position.X, point.Position.Y, point.Timestamp)
                : IsKeyDown(VirtualKey.Shift)
                    ? Viewport.SetOffset(Viewport.OffsetX - delta, Viewport.OffsetY)
                    : Viewport.SetOffset(Viewport.OffsetX, Viewport.OffsetY - delta);

        if (changed)
        {
            SyncScrollBars();

            TreeCanvas.Invalidate();
        }

        e.Handled = true;
    }

    private static bool IsKeyDown(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void SetKeyRoot(UIElement? root)
    {
        if (ReferenceEquals(root, KeyRoot))
        {
            return;
        }

        KeyRoot?.RemoveHandler(KeyDownEvent, ShiftHandler);

        KeyRoot?.RemoveHandler(KeyUpEvent, ShiftHandler);

        KeyRoot = root;

        KeyRoot?.AddHandler(KeyDownEvent, ShiftHandler, true);

        KeyRoot?.AddHandler(KeyUpEvent, ShiftHandler, true);
    }

    private void OnShiftChanged(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift))
        {
            return;
        }

        SetStepBack(!e.KeyStatus.IsKeyReleased);

        if (HoverPoint is { } point && !IsPressed)
        {
            UpdateHover(point);
        }
    }

    private void SetStepBack(bool isStepBack)
    {
        if (isStepBack == IsStepBack)
        {
            return;
        }

        IsStepBack = isStepBack;

        TreeCanvas.Invalidate();
    }

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        var point = e.GetPosition(TreeCanvas);

        if (IndicatorOverlay.GetHit(ToSkPoint(point)) is not null)
        {
            e.Handled = true;

            return;
        }

        var menu = new MenuFlyout();

        var hit = GetHit(point);

        var (node, row) = (hit.Node, hit.Row);

        var container = node is null ? HitContainer(point) : null;

        var label = HitLabelCell(hit);

        if (node is not null && row is not null)
        {
            if (row is { IsInTab: false, Toggle: { } toggle })
            {
                AddCollapseItems(menu, row.IsCollapsed, toggle, null, null);
            }
            else if (row.Toggle is null && GetLabelRow(node, row) is { ToggleList: { } toggleList } list)
            {
                AddCollapseItems(menu, list.IsListCollapsed, toggleList, null, null);
            }

            AddTabItem(menu, label is { } cell ? cell.OpenTab : row.OpenTab ?? row.OpenObjectTab);

            AddEmbedItems(menu, row);
        }
        else if (node is not null)
        {
            AddCollapseItems(menu, node.IsCollapsed, node.Toggle, node.ExpandAll, node.CollapseAll);

            if (node.DraggedWidth is not null)
            {
                menu.Items.Add(MenuItems.Create(ResetWidthText, () => SetWidths(new Dictionary<long, double?> { [node.Id] = null })));

                menu.Items.Add(new MenuFlyoutSeparator());
            }
        }
        else if (container is { } found)
        {
            if (!found.IsInTab)
            {
                AddCollapseItems(menu, found.IsCollapsed, found.Toggle, found.ExpandAll, found.CollapseAll);
            }

            AddTabItem(menu, found.OpenTab);
        }

        if (node is not null)
        {
            AddStartItems(menu, node);
        }

        if ((label is { IsInner: false } outer ? outer.FieldMenu : row?.FieldMenu ?? node?.FieldMenu) is { } fields)
        {
            AddFieldItems(menu, fields);
        }

        if (node is null && container is null)
        {
            AddCollapseItems(menu, false, null, GetAction(ExpandAllCommand), GetAction(CollapseAllCommand));

            menu.Items.Add(MenuItems.Create("Zoom to 100%", () => ZoomTo(1)));

            menu.Items.Add(MenuItems.Create("Zoom to Fit", ZoomToFit));

            menu.Items.Add(new MenuFlyoutSeparator());

            menu.Items.Add(MenuItems.Toggle(ActivityBarText, IsActivityVisible, v => ActivityVisibleChanged?.Invoke(this, v)));

            menu.Items.Add(MenuItems.Toggle(OffsetsText, IsOffsetVisible, v => OffsetVisibleChanged?.Invoke(this, v)));

            if (FieldsReset is not null)
            {
                menu.Items.Add(new MenuFlyoutSeparator());

                menu.Items.Add(MenuItems.Create(ResetAllFieldsText, () => FieldsReset?.Invoke(this, EventArgs.Empty)));
            }

            if (Scene?.Nodes.Where(n => n.DraggedWidth is not null).Select(n => n.Id).ToList() is { Count: > 0 } dragged)
            {
                menu.Items.Add(new MenuFlyoutSeparator());

                menu.Items.Add(MenuItems.Create(ResetAllWidthsText, () => SetWidths(dragged.ToDictionary(n => n, _ => (double?)null))));
            }

            if (GetAction(ClearBreakpointsCommand) is { } clearBreakpoints)
            {
                menu.Items.Add(new MenuFlyoutSeparator());

                menu.Items.Add(MenuItems.Create(ClearAllBreakpointsText, clearBreakpoints));
            }
        }

        if (GetCopy(point, hit, container) is { } copy)
        {
            if (menu.Items.Count > 0 && menu.Items[^1] is not MenuFlyoutSeparator)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            menu.Items.Add(MenuItems.Create(CopyText, () => ClipboardText.Copy(copy())));
        }

        while (menu.Items.Count > 0 && menu.Items[^1] is MenuFlyoutSeparator)
        {
            menu.Items.RemoveAt(menu.Items.Count - 1);
        }

        HideToolTip();

        if (menu.Items.Count > 0)
        {
            menu.ShowAt(TreeCanvas, point);
        }

        e.Handled = true;
    }

    private Func<string>? GetCopy(Point position, in PointerHit hit, QueryTreeContainer? container)
    {
        if (Scene is not { Nodes.Count: > 0 } scene)
        {
            return null;
        }

        var text = new QueryTreeTextBuilder(scene);

        if (container is { } found)
        {
            return () => text.GetText(found);
        }

        if (hit.Node is not { } node)
        {
            return text.GetText;
        }

        if (hit.Row is not { } row)
        {
            if (text.GetDetail(node) is { } detail && IsBelowTitle(node, position))
            {
                return () => detail;
            }

            return () => text.GetText(node);
        }

        if (HitBlock(hit, node, GetRowIndex(node, row)) is var (first, count))
        {
            return () => text.GetRowsText(node, first, count);
        }

        if (HitCell(hit) is { } cell)
        {
            return () => cell.Text;
        }

        if (IsOnRowValue(hit, row) && text.GetValue(row) is { } value)
        {
            return () => value;
        }

        return () => text.GetRowText(row);
    }

    private bool IsBelowTitle(QueryTreeNode node, Point position)
        => ToContent(position, node).Y >= node.Y + node.ActivitySpace + HeaderHeight;

    private static (int First, int Count)? HitBlock(in PointerHit hit, QueryTreeNode node, int index)
    {
        var (rect, columns, x) = (hit.Rect, hit.Columns, hit.X);

        for (var start = index; start >= 0; start--)
        {
            var row = node.Rows[start];

            if (row.Headings.Count > 0)
            {
                var span = QueryTreeRowLabel.GetTableSpan(node.Rows, start);

                if (index < start + span
                    && (start == index || (x >= GetCellLeft(rect, columns, row.Depth) && x < columns.GetLeftLine(row.Depth + 1))))
                {
                    return (start, span);
                }

                continue;
            }

            if (row is not { Label.Length: > 0, Depth: > 0 })
            {
                continue;
            }

            for (var column = Math.Max(QueryTreeRowLabel.GetFirstColumn(row), 0); column < row.Depth; column++)
            {
                var span = QueryTreeRowLabel.GetSpan(node.Rows, start, column);

                if (index < start + span && x >= GetCellLeft(rect, columns, column) && x < columns.GetLeftLine(column + 1))
                {
                    return (start, span);
                }
            }
        }

        return null;
    }

    private static bool IsOnRowValue(in PointerHit hit, QueryTreeRow row)
        => row.IsValue || (!row.IsNameOnly && hit.X >= hit.Columns.GetLine(row.Depth));

    private static Action? GetAction(ICommand? command) => command?.CanExecute(null) == true ? () => command.Execute(null) : null;

    private static void AddCollapseItems(MenuFlyout menu, bool isCollapsed, Action? toggle, Action? expandAll, Action? collapseAll)
    {
        if (toggle is not null)
        {
            menu.Items.Add(MenuItems.Create(isCollapsed ? ExpandText : CollapseText, toggle));
        }

        if (expandAll is not null)
        {
            menu.Items.Add(MenuItems.Create(ExpandAllText, expandAll));
        }

        if (collapseAll is not null)
        {
            menu.Items.Add(MenuItems.Create(CollapseAllText, collapseAll));
        }

        if (menu.Items.Count > 0)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
        }
    }

    private static void AddTabItem(MenuFlyout menu, Action? openTab)
    {
        if (openTab is null)
        {
            return;
        }

        menu.Items.Add(MenuItems.Create(OpenInNewTabText, openTab));

        menu.Items.Add(new MenuFlyoutSeparator());
    }

    private static void AddStartItems(MenuFlyout menu, QueryTreeNode node)
    {
        if (node.SetStart is { } setStart)
        {
            menu.Items.Add(MenuItems.Create(SetStartText, setStart));
        }

        if (node.ClearStart is { } clearStart)
        {
            menu.Items.Add(MenuItems.Create(ClearStartText, clearStart));
        }

        if (menu.Items.Count > 0 && menu.Items[^1] is not MenuFlyoutSeparator)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
        }
    }

    private static void AddEmbedItems(MenuFlyout menu, QueryTreeRow row)
    {
        if (row.Embed is { } embed)
        {
            menu.Items.Add(MenuItems.Create(EmbedText, embed));
        }

        if (row.ClearEmbed is { } clearEmbed)
        {
            menu.Items.Add(MenuItems.Create(ClearEmbedText, clearEmbed));
        }

        if (menu.Items.Count > 0 && menu.Items[^1] is not MenuFlyoutSeparator)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
        }
    }

    private static void AddFieldItems(MenuFlyout menu, QueryTreeFieldMenu fields)
    {
        var choices = fields.GetChoices();

        if (choices.Count == 0)
        {
            return;
        }

        foreach (var choice in choices)
        {
            if (choice.IsGroupStart && menu.Items.Count > 0 && menu.Items[^1] is not MenuFlyoutSeparator)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            menu.Items.Add(GetFieldItem(choice, fields.Toggle));
        }

        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(MenuItems.Create(DefaultFieldsText, fields.Reset));

        menu.Items.Add(new MenuFlyoutSeparator());
    }

    private static MenuFlyoutItemBase GetFieldItem(QueryTreeFieldChoice choice, Action<string> toggle)
        => choice.Choices.Count > 0
            ? MenuItems.SubMenu(choice.Name, [.. choice.Choices.Select(c => GetFieldItem(c, toggle))])
            : MenuItems.Toggle(choice.Name, choice.IsShown, _ => ToggleField(choice, toggle));

    private static void ToggleField(QueryTreeFieldChoice choice, Action<string> toggle)
    {
        if (choice.Toggle is { } own)
        {
            own();
        }
        else
        {
            toggle(choice.Name);
        }
    }

    private void ZoomTo(float zoom)
    {
        if (Viewport.ZoomTo(zoom, TreeCanvas.ActualWidth / 2, TreeCanvas.ActualHeight / 2))
        {
            SyncScrollBars();

            TreeCanvas.Invalidate();
        }
    }

    private void ZoomToFit()
    {
        if (Scene is not { } scene)
        {
            return;
        }

        Viewport.Fit(new SKRect(0, 0, (float)scene.Width, (float)scene.Height));

        SyncScrollBars();

        TreeCanvas.Invalidate();
    }

    private void OnScrollBarScroll(object sender, ScrollEventArgs e)
    {
        IsRevealPending = false;

        var horizontal = ReferenceEquals(sender, HorizontalScrollBar) ? (float)e.NewValue : Viewport.OffsetX;

        var vertical = ReferenceEquals(sender, VerticalScrollBar) ? (float)e.NewValue : Viewport.OffsetY;

        if (Viewport.SetOffset(horizontal, vertical))
        {
            SyncScrollBars();

            TreeCanvas.Invalidate();
        }
    }

    private void OnCanvasSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateExtent();

        TreeCanvas.Invalidate();
    }

    private void UpdateExtent()
    {
        var scene = Scene;

        Viewport.SetExtent((float)(scene?.Width ?? 0),
                           (float)(scene?.Height ?? 0),
                           (float)TreeCanvas.ActualWidth,
                           (float)TreeCanvas.ActualHeight);

        SyncScrollBars();
    }

    private void SyncScrollBars()
    {
        VerticalScrollBar.Maximum = Viewport.MaximumOffsetY;
        VerticalScrollBar.ViewportSize = TreeCanvas.ActualHeight;
        VerticalScrollBar.Visibility = Viewport.MaximumOffsetY > 0 ? Visibility.Visible : Visibility.Collapsed;
        VerticalScrollBar.Value = Viewport.OffsetY;

        HorizontalScrollBar.Maximum = Viewport.MaximumOffsetX;
        HorizontalScrollBar.ViewportSize = TreeCanvas.ActualWidth;
        HorizontalScrollBar.Visibility = Viewport.MaximumOffsetX > 0 ? Visibility.Visible : Visibility.Collapsed;
        HorizontalScrollBar.Value = Viewport.OffsetX;
    }

    private static double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static void OnSceneChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((QueryTreeControl)d).SetScene(e.NewValue as QueryTreeScene);

    private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((QueryTreeControl)d).TreeCanvas.Invalidate();

    private static void OnIsDataChangeVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (QueryTreeControl)d;

        if (e.NewValue is false)
        {
            control.FlowFades.Clear();
        }

        control.TreeCanvas.Invalidate();
    }

    private readonly record struct PointerHit(QueryTreeNode? Node, QueryTreeRow? Row)
    {
        public SKRect Rect { get; init; }

        public RowColumns Columns { get; init; }

        public float X { get; init; }

        public float Unit { get; init; }

        public float Zoom { get; init; }
    }
}
