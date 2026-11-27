using System;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Compilation;

public sealed partial class CompilationTreeControl : UserControl, IDisposable
{
    private const double DragThreshold = 3;

    private const double ToolTipGap = 14;

    private const double ToolTipPadding = 12;

    private const double ChevronMargin = 8;

    private const double LineHitDistance = 4;

    private const string ExpandText = "Expand";

    private const string CollapseText = "Collapse";

    private const string ExpandAllText = "Expand All";

    private const string CollapseAllText = "Collapse All";

    private const string DefaultFieldsText = "Default";

    private const string ResetAllFieldsText = "Reset All";

    private const float FocusMargin = 24;

    public static readonly DependencyProperty SceneProperty =
        DependencyProperty.Register(nameof(Scene),
                                    typeof(CompilationTreeScene),
                                    typeof(CompilationTreeControl),
                                    new PropertyMetadata(null, OnSceneChanged));

    public CompilationTreeScene? Scene
    {
        get => (CompilationTreeScene?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public CompilationTreeControl()
    {
        InitializeComponent();

        TreeCanvas.PaintSurface += OnPaintSurface;
        TreeCanvas.PointerPressed += OnPointerPressed;
        TreeCanvas.PointerMoved += OnPointerMoved;
        TreeCanvas.PointerReleased += OnPointerReleased;
        TreeCanvas.PointerCaptureLost += OnPointerCaptureLost;
        TreeCanvas.PointerExited += OnPointerExited;
        TreeCanvas.PointerWheelChanged += OnPointerWheelChanged;
        TreeCanvas.RightTapped += OnRightTapped;
        TreeCanvas.SizeChanged += OnCanvasSizeChanged;

        ActualThemeChanged += OnActualThemeChanged;

        Loaded += OnLoaded;
    }

    public event EventHandler<long?>? RouteChanged;

    public event EventHandler? FieldsReset;

    private CompilationTreePaints Paints { get; } = new();

    private CanvasViewport Viewport { get; } = new();

    private bool IsThemeDirty { get; set; } = true;

    private bool IsPressed { get; set; }

    private bool IsPanning { get; set; }

    private Point PressPoint { get; set; }

    private SKPoint PressOffset { get; set; }

    private CompilationTreeBox? PressBox { get; set; }

    private CompilationTreeRow? PressRow { get; set; }

    private Action? PressToggle { get; set; }

    private CompilationTreeBox? HoveredBox { get; set; }

    private CompilationTreeRow? HoveredRow { get; set; }

    private CompilationTreeConnection? HoveredConnection { get; set; }

    private CompilationTreeConnection? SelectedConnection { get; set; }

    private long? RouteStart { get; set; }

    private IReadOnlySet<long> Route { get; set; } = new HashSet<long>();

    private IReadOnlySet<long> RouteBoxes { get; set; } = new HashSet<long>();

    private IReadOnlySet<long> RouteSourced { get; set; } = new HashSet<long>();

    private IReadOnlySet<long> RouteActualBoxes { get; set; } = new HashSet<long>();

    private Dictionary<long, CompilationTreeBox> RouteBoxesByNode { get; set; } = [];

    private IReadOnlySet<long> RouteVia { get; set; } = new HashSet<long>();

    private CompilationTreeFlow Flow { get; set; } = CompilationTreeFlow.Empty;

    private Point? HoverPoint { get; set; }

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
        TreeCanvas.SizeChanged -= OnCanvasSizeChanged;

        ActualThemeChanged -= OnActualThemeChanged;

        Loaded -= OnLoaded;

        SetHover(null, null);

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
        Paints.Outside = GetColour(OutsideProbe, Paints.Outside);
        Paints.Reference = GetColour(ReferenceProbe, Paints.Reference);
        Paints.Route = GetColour(RouteProbe, Paints.Route);
        Paints.RouteLine = GetColour(RouteLineProbe, Paints.RouteLine);
        Paints.RouteSource = GetColour(RouteSourceProbe, Paints.RouteSource);
        Paints.RouteSourceLine = GetColour(RouteSourceLineProbe, Paints.RouteSourceLine);
        Paints.DataLine = GetColour(DataLineProbe, Paints.DataLine);
        Paints.HoverFill = GetColour(HoverProbe, Paints.HoverFill);
    }

    private static SKColor GetColour(Border probe, SKColor fallback)
        => probe.Background is SolidColorBrush brush
            ? new SKColor(brush.Color.R, brush.Color.G, brush.Color.B, brush.Color.A)
            : fallback;

    private void SetScene(CompilationTreeScene? scene)
    {
        Trimmed.Clear();

        var hovered = HoveredBox is { } box ? scene?.Boxes.FirstOrDefault(b => b.Node == box.Node) : null;

        if (hovered is null)
        {
            SetHover(null, null);
        }
        else
        {
            HoveredBox = hovered;

            HoveredRow = null;
        }

        KeepPress(scene);

        HoveredConnection = FindConnection(scene, HoveredConnection);

        SelectedConnection = FindConnection(scene, SelectedConnection);

        Flow = scene is null ? CompilationTreeFlow.Empty : new CompilationTreeFlow(scene.Boxes, scene.Lineage);

        UpdateRoute(scene);

        UpdateExtent();

        ShowFocus(scene);

        if (HoverPoint is { } point)
        {
            UpdateHover(point);
        }

        TreeCanvas.Invalidate();
    }

    private void ShowFocus(CompilationTreeScene? scene)
    {
        if (scene is null || scene.Focus < 0 || scene.Focus == FocusNode)
        {
            return;
        }

        FocusNode = scene.Focus;

        if (scene.Boxes.FirstOrDefault(b => b.Node == scene.Focus) is not { } box)
        {
            return;
        }

        if (Viewport.SetOffset((float)box.X * Viewport.Zoom - FocusMargin, (float)box.Y * Viewport.Zoom - FocusMargin))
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

        IsPressed = true;

        IsPanning = false;

        PressPoint = point.Position;

        PressOffset = new SKPoint(Viewport.OffsetX, Viewport.OffsetY);

        PressToggle = HitContainerToggle(point.Position);

        PressBox = PressToggle is null ? HitTest(point.Position) : null;

        PressRow = HitRow(PressBox, point.Position);

        HideToolTip();

        TreeCanvas.CapturePointer(e.Pointer);

        e.Handled = true;
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var position = e.GetCurrentPoint(TreeCanvas).Position;

        if (!IsPressed)
        {
            UpdateHover(position);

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
        if (!IsPressed)
        {
            return;
        }

        var position = e.GetCurrentPoint(TreeCanvas).Position;

        if (!IsPanning && PressBox is { } box && ReferenceEquals(HitTest(position), box))
        {
            if (PressRow is { } row && ReferenceEquals(HitRow(box, position), row))
            {
                if (HitListLabel(box, row, position) is { ToggleList: { } toggleList })
                {
                    toggleList();
                }
                else if (row.Toggle is { } toggle && IsOnChevron(box, position))
                {
                    toggle();
                }
                else if (HitCell(box, row, position) is { Open: { } openCell })
                {
                    openCell();
                }
                else if (row is { IsData: true, Node: { } node })
                {
                    SelectRoute(node);
                }
                else
                {
                    row.Open?.Invoke();
                }
            }
            else if (IsOnValue(box, position))
            {
                SelectRoute(box.Node);
            }
            else
            {
                box.Open?.Invoke();
            }
        }
        else if (!IsPanning && PressToggle is { } toggle && ReferenceEquals(HitContainerToggle(position), toggle))
        {
            toggle();
        }
        else if (!IsPanning && PressBox is null && PressToggle is null)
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
        IsPressed = false;

        IsPanning = false;

        PressBox = null;

        PressRow = null;

        PressToggle = null;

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

        SetHoveredConnection(null);

        HideToolTip();

        SetCursor(InputSystemCursorShape.Arrow);
    }

    private void UpdateHover(Point position)
    {
        HoverPoint = position;

        var box = HitTest(position);

        var row = HitRow(box, position);

        SetHover(box, row);

        SetHoveredConnection(box is null ? HitConnection(position) : null);

        var open = row is null ? box?.Open : box is not null && HitCell(box, row, position) is { Open: { } cell } ? cell : row.Open;

        var isValue = row is { IsData: true, Node: not null }
                      || box is not null && row is null && IsOnValue(box, position)
                      || HitListLabel(box, row, position) is not null;

        SetCursor(open is not null || isValue || HoveredConnection is not null ? InputSystemCursorShape.Hand : InputSystemCursorShape.Arrow);

        var toolTip = row?.ToolTip ?? box?.ToolTip;

        if (toolTip is { Length: > 0 })
        {
            OpenToolTip(toolTip, position);
        }
        else
        {
            HideToolTip();
        }
    }

    private void SetHover(CompilationTreeBox? box, CompilationTreeRow? row)
    {
        if (ReferenceEquals(box, HoveredBox) && ReferenceEquals(row, HoveredRow))
        {
            return;
        }

        (HoveredRow is null ? HoveredBox?.Hover : HoveredRow.Hover)?.Invoke(false);

        HoveredBox = box;

        HoveredRow = row;

        (HoveredRow is null ? HoveredBox?.Hover : HoveredRow.Hover)?.Invoke(true);

        TreeCanvas.Invalidate();
    }

    private CompilationTreeBox? HitTest(Point position)
    {
        if (Scene is not { } scene)
        {
            return null;
        }

        var point = Viewport.ToContent(position.X, position.Y);

        return scene.Boxes.FirstOrDefault(b => point.X >= b.X
                                               && point.X < b.X + b.Width
                                               && point.Y >= b.Y
                                               && point.Y < b.Y + b.Height);
    }

    private CompilationTreeContainer? HitContainer(Point position)
    {
        if (Scene is not { } scene)
        {
            return null;
        }

        var point = Viewport.ToContent(position.X, position.Y);

        var index = scene.Containers.FindLastIndex(c => point.X >= c.X
                                                        && point.X < c.X + c.Width
                                                        && point.Y >= c.Y
                                                        && point.Y < c.Y + c.Height);

        return index >= 0 ? scene.Containers[index] : null;
    }

    private static CompilationTreeConnection? FindConnection(CompilationTreeScene? scene, CompilationTreeConnection? connection)
        => connection is null
            ? null
            : scene?.Connections.FirstOrDefault(c => c.Source == connection.Source
                                                     && c.Row == connection.Row
                                                     && c.Target == connection.Target);

    private static double GetDistance(double x, double y, CompilationTreeLine line)
    {
        var (dx, dy) = (line.X2 - line.X1, line.Y2 - line.Y1);

        var length = dx * dx + dy * dy;

        var along = length == 0 ? 0 : Math.Clamp(((x - line.X1) * dx + (y - line.Y1) * dy) / length, 0, 1);

        var (nearX, nearY) = (line.X1 + along * dx, line.Y1 + along * dy);

        return Math.Sqrt((x - nearX) * (x - nearX) + (y - nearY) * (y - nearY));
    }

    private CompilationTreeConnection? HitConnection(Point position)
    {
        if (Scene is not { } scene)
        {
            return null;
        }

        var point = Viewport.ToContent(position.X, position.Y);

        var nearest = LineHitDistance / Viewport.Zoom;

        CompilationTreeConnection? found = null;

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

    private void SetHoveredConnection(CompilationTreeConnection? connection)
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
        if (Scene is not { } scene)
        {
            return null;
        }

        var point = Viewport.ToContent(position.X, position.Y);

        return scene.Containers.FindLast(c => c.Toggle is not null
                                              && point.Y >= c.Y
                                              && point.Y < c.Y + CompilationTreeBox.OperatorHeight
                                              && point.X >= c.X + c.Width - CompilationTreeBox.ChevronSpace - ChevronMargin
                                              && point.X < c.X + c.Width).Toggle;
    }

    private void KeepPress(CompilationTreeScene? scene)
    {
        var index = PressBox is { } pressed && PressRow is { } row ? GetRowIndex(pressed, row) : -1;

        var box = PressBox is { } previous ? scene?.Boxes.FirstOrDefault(b => b.Node == previous.Node) : null;

        PressBox = box;

        PressRow = box is not null && index >= 0 && index < box.Rows.Count ? box.Rows[index] : null;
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

    private void UpdateRoute(CompilationTreeScene? scene)
    {
        Route = RouteStart is { } start && scene is not null ? scene.Lineage.GetRoute(start) : new HashSet<long>();

        RouteBoxes = scene is null
            ? new HashSet<long>()
            : scene.Boxes.Where(b => Route.Contains(b.Node) || b.Rows.Any(r => r.Node is { } node && Route.Contains(node)))
                         .Select(b => b.Node)
                         .ToHashSet();

        RouteSourced = scene is null ? new HashSet<long>() : scene.Lineage.GetSourced(Route, scene.Boxes);

        RouteActualBoxes = scene is null
            ? new HashSet<long>()
            : scene.Boxes.Where(b => IsActualNode(b.Node) || b.Rows.Any(r => r.Node is { } node && IsActualNode(node)))
                         .Select(b => b.Node)
                         .ToHashSet();

        RouteBoxesByNode = scene is null ? [] : scene.Boxes.DistinctBy(b => b.Node).ToDictionary(b => b.Node);

        RouteVia = scene is null ? new HashSet<long>() : scene.Lineage.GetVia(Route);

        RouteChanged?.Invoke(this, RouteStart);
    }

    private bool IsOnValue(CompilationTreeBox box, Point position)
        => box is { IsData: true, Rows.Count: 0, Detail.Length: > 0 }
           && Viewport.ToContent(position.X, position.Y).Y >= box.Y + HeaderHeight;

    private CompilationTreeRow? HitListLabel(CompilationTreeBox? box, CompilationTreeRow? row, Point position)
    {
        if (box is null || row is null || GetListRow(box, row) is not { } labelled)
        {
            return null;
        }

        var view = GetView();

        var rect = GetBoxRect(box, view);

        var columns = GetRowColumns(box, rect, view.Zoom * view.Scale);

        var x = (float)(position.X * view.Scale);

        var left = labelled.Depth > 1 ? columns.GetLine(labelled.Depth - 2) : rect.Left;

        return x >= left && x < columns.GetLine(labelled.Depth - 1) ? labelled : null;
    }

    private CompilationTreeCell? HitCell(CompilationTreeBox box, CompilationTreeRow row, Point position)
    {
        if (row.Cells.Count == 0)
        {
            return null;
        }

        var view = GetView();

        var columns = GetRowColumns(box, GetBoxRect(box, view), view.Zoom * view.Scale);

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

    private static CompilationTreeRow? GetListRow(CompilationTreeBox box, CompilationTreeRow row)
    {
        if (GetRowIndex(box, row) is not (>= 0 and var index))
        {
            return null;
        }

        var start = index;

        while (start > 0 && box.Rows[start].Label.Length == 0 && box.Rows[start - 1].Depth >= row.Depth)
        {
            start--;
        }

        return box.Rows[start] is { ToggleList: not null, Depth: > 0 } labelled && labelled.Depth == row.Depth ? labelled : null;
    }

    private bool IsOnChevron(CompilationTreeBox box, Point position)
        => Viewport.ToContent(position.X, position.Y).X >= box.X + box.Width - CompilationTreeBox.ChevronSpace - ChevronMargin;

    private CompilationTreeRow? HitRow(CompilationTreeBox? box, Point position)
    {
        if (box is not { Rows.Count: > 0 })
        {
            return null;
        }

        var point = Viewport.ToContent(position.X, position.Y);

        var offset = point.Y - box.Y - box.RowsTop;

        var index = (int)Math.Floor(offset / CompilationTreeBox.RowHeight);

        return offset >= 0 && index < box.Rows.Count ? box.Rows[index] : null;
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

        var menu = new MenuFlyout();

        var box = HitTest(point);

        var row = HitRow(box, point);

        var container = box is null ? HitContainer(point) : null;

        if (box is not null && row is not null)
        {
            if (row.Toggle is { } toggle)
            {
                AddCollapseItems(menu, row.IsCollapsed, toggle, null, null);
            }
            else if (GetListRow(box, row) is { ToggleList: { } toggleList } list)
            {
                AddCollapseItems(menu, list.IsListCollapsed, toggleList, null, null);
            }
        }
        else if (box is not null)
        {
            AddCollapseItems(menu, box.IsCollapsed, box.Toggle, box.ExpandAll, box.CollapseAll);
        }
        else if (container is { } found)
        {
            AddCollapseItems(menu, found.IsCollapsed, found.Toggle, found.ExpandAll, found.CollapseAll);
        }

        if ((row?.FieldMenu ?? box?.FieldMenu) is { } fields)
        {
            AddFieldItems(menu, fields);
        }

        if (box is null && container is null)
        {
            menu.Items.Add(MenuItems.Create("Zoom to 100%", () => ZoomTo(1)));

            menu.Items.Add(MenuItems.Create("Zoom to Fit", ZoomToFit));

            if (FieldsReset is not null)
            {
                menu.Items.Add(new MenuFlyoutSeparator());

                menu.Items.Add(MenuItems.Create(ResetAllFieldsText, () => FieldsReset?.Invoke(this, EventArgs.Empty)));
            }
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

    private static void AddFieldItems(MenuFlyout menu, CompilationTreeFieldMenu fields)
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
        => ((CompilationTreeControl)d).SetScene(e.NewValue as CompilationTreeScene);
}
