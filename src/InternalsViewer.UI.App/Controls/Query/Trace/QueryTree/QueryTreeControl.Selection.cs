using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using Microsoft.UI.Xaml.Controls;
using SkiaSharp;
using Windows.Foundation;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl
{
    private const byte SelectionFillAlpha = 0x30;

    public static readonly DependencyProperty IsSelectingProperty =
        DependencyProperty.Register(nameof(IsSelecting),
                                    typeof(bool),
                                    typeof(QueryTreeControl),
                                    new PropertyMetadata(false, OnIsSelectingChanged));

    public bool IsSelecting
    {
        get => (bool)GetValue(IsSelectingProperty);
        set => SetValue(IsSelectingProperty, value);
    }

    public event EventHandler<QueryTreeSelection>? TargetSelected;

    public Func<QueryTreeSelection?, MenuFlyout?>? DeveloperMenu { get; set; }

    private QueryTreeSelection? Selection { get; set; }

    private long SelectionBox { get; set; }

    private bool IsRowSelected { get; set; }

    private bool ShowDeveloperMenu(Point point, in PointerHit hit)
    {
        if (!IsSelecting || DeveloperMenu is not { } getMenu)
        {
            return false;
        }

        if (hit.Node is { } node)
        {
            Select(node, hit.Row, HitLabelCell(hit));
        }
        else if (HitContainer(point) is { } container)
        {
            SelectContainer(container);
        }
        else
        {
            Selection = null;

            TreeCanvas.Invalidate();
        }

        if (getMenu(Selection) is not { Items.Count: > 0 } menu)
        {
            return false;
        }

        HideToolTip();

        menu.ShowAt(TreeCanvas, point);

        return true;
    }

    private void Select(QueryTreeNode node, QueryTreeRow? row, QueryTreeLabelCell? label)
    {
        SelectionBox = node.Id;

        IsRowSelected = row is not null;

        SetSelection(label?.Selection ?? new QueryTreeSelection(row?.Node ?? node.Id, row?.Field, false));
    }

    private void SelectContainer(QueryTreeContainer container)
    {
        SelectionBox = container.Node;

        IsRowSelected = false;

        SetSelection(new QueryTreeSelection(container.Node, null, true));
    }

    private void SetSelection(QueryTreeSelection selection)
    {
        Selection = selection;

        TargetSelected?.Invoke(this, selection);

        TreeCanvas.Invalidate();
    }

    private void DrawSelection(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        if (!IsSelecting || Selection is not { } selection)
        {
            return;
        }

        if (selection.IsContainer)
        {
            foreach (var container in scene.Containers.Where(c => c.Node == selection.Node))
            {
                DrawSelectionRect(canvas,
                                  new SKRect(MathF.Round(view.ToX(container.X)),
                                             MathF.Round(view.ToY(container.Y)),
                                             MathF.Round(view.ToX(container.X + container.Width)),
                                             MathF.Round(view.ToY(container.Y + container.Height))),
                                  view);
            }

            return;
        }

        if (scene.Nodes.FirstOrDefault(n => n.Id == SelectionBox) is not { } node || !view.IsVisible(node))
        {
            return;
        }

        var rect = GetNodeRect(node, view);

        var index = IsRowSelected ? GetSelectedRow(node, selection) : -1;

        if (index >= 0)
        {
            var (top, bottom) = GetRowBounds(node, rect, index, view.Zoom * view.Scale);

            rect = new SKRect(rect.Left, top, rect.Right, bottom);
        }

        DrawSelectionRect(canvas, rect, view);
    }

    private void DrawSelectionRect(SKCanvas canvas, SKRect rect, SceneView view)
    {
        Paints.Fill.Color = Paints.Accent.WithAlpha(SelectionFillAlpha);

        canvas.DrawRect(rect, Paints.Fill);

        var width = view.Thickness * 2;

        Paints.Stroke.Color = Paints.Accent;

        Paints.Stroke.StrokeWidth = width;

        canvas.DrawRect(new SKRect(rect.Left + width / 2, rect.Top + width / 2, rect.Right - width / 2, rect.Bottom - width / 2),
                        Paints.Stroke);
    }

    private static int GetSelectedRow(QueryTreeNode node, QueryTreeSelection selection)
    {
        for (var index = 0; index < node.Rows.Count; index++)
        {
            var row = node.Rows[index];

            if (((row.Node ?? node.Id) == selection.Node && row.Field == selection.Field) || IsLabelSelected(row, selection))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsLabelSelected(QueryTreeRow row, QueryTreeSelection selection)
        => selection.Field is null && (row.LabelNode == selection.Node || row.OuterLabels.Any(l => l.Node == selection.Node));

    private static void OnIsSelectingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (QueryTreeControl)d;

        if (e.NewValue is false)
        {
            control.Selection = null;
        }

        control.TreeCanvas.Invalidate();
    }
}
