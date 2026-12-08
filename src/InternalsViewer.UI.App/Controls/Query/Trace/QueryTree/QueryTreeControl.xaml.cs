using System.Collections.Generic;
using System.Linq;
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

    private const string StepBackText = "Step Back";

    private const string StepForwardText = "Step Forward";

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

    private Dictionary<(long Source, int Row, long Target, int TargetRow), (HighlightFade Fade, bool IsActual)> FlowFades { get; } = [];

    private bool IsFlowFrameAttached { get; set; }

    private Point? HoverPoint { get; set; }

    private QueryTreePinnedBand? PinnedBand { get; set; }

    private int FocusNode { get; set; } = -1;

    private InputSystemCursorShape CursorShape { get; set; } = InputSystemCursorShape.Arrow;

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
        Paints.Line = GetColour(LineProbe, Paints.Line);
        Paints.Node = GetColour(NodeProbe, Paints.Node);
        Paints.Value = GetColour(ValueProbe, Paints.Value);
        Paints.Stage = GetColour(StageProbe, Paints.Stage);
        Paints.Border = GetColour(BorderProbe, Paints.Border);
        Paints.Accent = GetColour(AccentProbe, Paints.Accent);
        Paints.Link = GetColour(LinkProbe, Paints.Link);
        Paints.Text = GetColour(TextProbe, Paints.Text);
        Paints.Heading = GetColour(HeadingProbe, Paints.Heading);
        Paints.Current = GetColour(CurrentProbe, Paints.Current);
        Paints.Output = GetColour(OutputProbe, Paints.Output);
        Paints.OutputRow = GetColour(OutputRowProbe, Paints.OutputRow);
        Paints.Panel = GetColour(PanelProbe, Paints.Panel);

        Paints.Container = GetColour(ContainerProbe, Paints.Container);
        Paints.ContainerHeader = GetColour(ContainerHeaderProbe, Paints.ContainerHeader);
        Paints.Outside = GetColour(OutsideProbe, Paints.Outside);
        Paints.Reference = GetColour(ReferenceProbe, Paints.Reference);
        Paints.Route = GetColour(RouteProbe, Paints.Route);
        Paints.RouteLine = GetColour(RouteLineProbe, Paints.RouteLine);
        Paints.RouteSource = GetColour(RouteSourceProbe, Paints.RouteSource);
        Paints.RouteSourceLine = GetColour(RouteSourceLineProbe, Paints.RouteSourceLine);
        Paints.DataLine = GetColour(DataLineProbe, Paints.DataLine);
        Paints.HoverFill = GetColour(HoverProbe, Paints.HoverFill);
        Paints.Step = GetColour(StepProbe, Paints.Step);
        Paints.Progress = GetColour(ProgressProbe, Paints.Progress);
        Paints.Active = GetColour(ActiveProbe, Paints.Active);
        Paints.PinnedBand = GetColour(PinnedBandProbe, Paints.PinnedBand);
        Paints.PinnedBandText = GetColour(PinnedBandTextProbe, Paints.PinnedBandText);
        Paints.Change = GetColour(ChangeProbe, Paints.Change);
        Paints.Breakpoint = GetColour(BreakpointProbe, Paints.Breakpoint);
        Paints.BreakpointGhost = GetColour(BreakpointGhostProbe, Paints.BreakpointGhost);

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

        PressToggle = ResizeNode is null ? HitContainerToggle(point.Position) : null;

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

        if (ResizeNode is { } resized)
        {
            if (Math.Abs(ResizeWidth - resized.Width) >= 1)
            {
                SetWidths(new Dictionary<long, double?> { [resized.Id] = ResizeWidth });
            }
        }
        else if (!IsPanning && PressNode is { } node && ReferenceEquals(HitTest(position), node))
        {
            if (PressRow is { } row && ReferenceEquals(HitRow(node, position), row))
            {
                var labelOpen = HitLabel(node, row, position);

                if (HitBreakpoint(node, row, position) is { } breakpoint)
                {
                    breakpoint.ToggleBreakpoint();
                }
                else if (labelOpen is not null)
                {
                    labelOpen();
                }
                else if (row.Toggle is { } toggle && IsOnChevron(node, position))
                {
                    toggle();
                }
                else if (HitCell(node, row, position) is { Open: { } openCell })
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
            else if (HitStep(node, position) is { } step)
            {
                step.Step?.Invoke();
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
        else if (!IsPanning && PressToggle is { } toggle && ReferenceEquals(HitContainerToggle(position), toggle))
        {
            toggle();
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

        SetHover(null, null);

        SetHoveredCell(null);

        SetHoveredLabel(null);

        SetHoveredConnection(null);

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

            HideToolTip();

            SetCursor(indicatorHit == TraceIndicatorHit.Body ? InputSystemCursorShape.SizeAll : InputSystemCursorShape.Hand);

            return;
        }

        var node = HitTest(position);

        var row = HitRow(node, position);

        SetHover(node, row);

        SetHoveredCell(node is not null && row is not null ? HitCell(node, row, position) : null);

        SetHoveredLabel(HitLabelCell(node, row, position));

        SetHoveredConnection(node is null ? HitConnection(position) : null);

        var breakpoint = node is not null ? HitBreakpoint(node, row, position) : null;

        var step = node is not null && row is null ? HitStep(node, position) : null;

        var open = step is { } hit
            ? hit.Step
            : row is null ? node?.Open : node is not null && HitCell(node, row, position) is { Open: { } cell } ? cell : row.Open;

        var isValue = row is { IsData: true, Node: not null }
                      || node is not null && row is null && step is null && IsOnValue(node, position)
                      || HitLabel(node, row, position) is not null;

        SetCursor(HitResizeEdge(position) is not null
                      ? InputSystemCursorShape.SizeWestEast
                      : open is not null || isValue || breakpoint is not null || HoveredConnection is not null
                          ? InputSystemCursorShape.Hand
                          : InputSystemCursorShape.Arrow);

        var toolTip = breakpoint is { } hitBreakpoint
            ? hitBreakpoint.IsBreakpoint ? ClearBreakpointText : SetBreakpointText
            : step?.ToolTip ?? row?.ToolTip ?? node?.ToolTip;

        if (toolTip is { Length: > 0 })
        {
            OpenToolTip(toolTip, position);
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
        else if (HitTest(position) is { } node
                 && IsResizable(node)
                 && ToContent(position, node).Y >= node.Y + node.RowsTop
                 && !IsOnChevron(node, position)
                 && HitBreakpoint(node, HitRow(node, position), position) is null)
        {
            var width = Math.Min(Paints.Measurer.GetFitWidth(node, HitRow(node, position)), GetFitLimit());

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

            if (updated.IsOnRoute(connection) && !updated.IsObjectLink(connection))
            {
                var fade = FlowFades.TryGetValue(key, out var lit) ? lit.Fade : new HighlightFade();

                fade.Light(now);

                FlowFades[key] = (fade, updated.IsActual(connection));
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

        SetFlowFrameAttached(IsFading(now));
    }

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

    private (Action? Step, string ToolTip)? HitStep(QueryTreeNode node, Point position)
    {
        if (!node.IsSteppable)
        {
            return null;
        }

        var point = ToContent(position, node);

        var top = node.Y + node.TitleTop;

        var back = node.X + TextPadding + QueryTreeNode.StepSize + QueryTreeNode.StepGap / 2;

        var forward = back + QueryTreeNode.StepSize + QueryTreeNode.StepGap;

        if (point.Y < top || point.Y >= top + QueryTreeNode.HeaderHeight || point.X < node.X || point.X >= forward)
        {
            return null;
        }

        return point.X < back ? (GetStep(node, node.StepBack), StepBackText) : (GetStep(node, node.Step), StepForwardText);
    }

    private Action? GetStep(QueryTreeNode node, Action? step) => Scene?.ValuesHidden.Contains(node.Id) == true ? null : step;

    private bool IsOnValue(QueryTreeNode node, Point position)
        => node is { IsData: true, Rows.Count: 0, Detail.Length: > 0 }
           && ToContent(position, node).Y >= node.Y + node.ActivitySpace + HeaderHeight;

    private Action? HitLabel(QueryTreeNode? node, QueryTreeRow? row, Point position) => HitLabelCell(node, row, position)?.Open;

    private QueryTreeLabelCell? HitLabelCell(QueryTreeNode? node, QueryTreeRow? row, Point position)
    {
        if (node is null || row is null || GetRowIndex(node, row) is not (>= 0 and var index))
        {
            return null;
        }

        var view = GetView(node);

        var rect = GetNodeRect(node, view);

        var columns = Paints.Measurer.GetRowColumns(node, rect, view.Zoom * view.Scale);

        var x = (float)(position.X * view.Scale);

        for (var column = 0; column < row.Depth; column++)
        {
            if (x >= GetCellLeft(rect, columns, column) && x < columns.GetLine(column))
            {
                return QueryTreeRowLabel.GetLabelIndex(node.Rows, index, column) is >= 0 and var label
                    ? new QueryTreeLabelCell(node.Rows[label], column)
                    : null;
            }
        }

        return null;
    }

    private QueryTreeCell? HitCell(QueryTreeNode node, QueryTreeRow row, Point position)
    {
        if (row.Cells.Count == 0)
        {
            return null;
        }

        var view = GetView(node);

        var columns = Paints.Measurer.GetRowColumns(node, GetNodeRect(node, view), view.Zoom * view.Scale);

        var x = (float)(position.X * view.Scale);

        for (var cell = 0; cell < Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth)); cell++)
        {
            if (x >= columns.Cells[row.Depth][cell] && x < columns.GetCellRight(row.Depth, cell))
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

    private void OpenToolTip(string text, Point position)
    {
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

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        var point = e.GetPosition(TreeCanvas);

        if (IndicatorOverlay.GetHit(ToSkPoint(point)) is not null)
        {
            e.Handled = true;

            return;
        }

        var menu = new MenuFlyout();

        var node = HitTest(point);

        var row = HitRow(node, point);

        var container = node is null ? HitContainer(point) : null;

        var label = HitLabelCell(node, row, point);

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
        }

        if (GetCopy(point, node, row, container) is { } copy)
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

    private Func<string>? GetCopy(Point position, QueryTreeNode? node, QueryTreeRow? row, QueryTreeContainer? container)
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

        if (node is null)
        {
            return text.GetText;
        }

        if (row is null)
        {
            if (text.GetDetail(node) is { } detail && IsBelowTitle(node, position))
            {
                return () => detail;
            }

            return () => text.GetText(node);
        }

        if (HitBlock(node, GetRowIndex(node, row), position) is var (first, count))
        {
            return () => text.GetRowsText(node, first, count);
        }

        if (HitCell(node, row, position) is { } cell)
        {
            return () => cell.Text;
        }

        if (IsOnRowValue(node, row, position) && text.GetValue(node, row) is { } value)
        {
            return () => value;
        }

        return () => text.GetRowText(node, row);
    }

    private bool IsBelowTitle(QueryTreeNode node, Point position)
        => ToContent(position, node).Y >= node.Y + node.ActivitySpace + HeaderHeight;

    private (int First, int Count)? HitBlock(QueryTreeNode node, int index, Point position)
    {
        var view = GetView(node);

        var rect = GetNodeRect(node, view);

        var columns = Paints.Measurer.GetRowColumns(node, rect, view.Zoom * view.Scale);

        var x = (float)(position.X * view.Scale);

        for (var start = index; start >= 0; start--)
        {
            var row = node.Rows[start];

            if (row.Headings.Count > 0)
            {
                var span = GetTableSpan(node, start);

                if (index < start + span
                    && (start == index || (x >= GetCellLeft(rect, columns, row.Depth) && x < columns.GetLine(row.Depth))))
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

                if (index < start + span && x >= GetCellLeft(rect, columns, column) && x < columns.GetLine(column))
                {
                    return (start, span);
                }
            }
        }

        return null;
    }

    private bool IsOnRowValue(QueryTreeNode node, QueryTreeRow row, Point position)
    {
        if (row.IsValue || row.IsNameOnly)
        {
            return row.IsValue;
        }

        var view = GetView(node);

        var columns = Paints.Measurer.GetRowColumns(node, GetNodeRect(node, view), view.Zoom * view.Scale);

        return position.X * view.Scale >= columns.GetLine(row.Depth);
    }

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
            menu.Items.Add(MenuItems.Toggle(choice.Name, choice.IsShown, _ => fields.Toggle(choice.Name)));
        }

        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(MenuItems.Create(DefaultFieldsText, fields.Reset));

        menu.Items.Add(new MenuFlyoutSeparator());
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
}
