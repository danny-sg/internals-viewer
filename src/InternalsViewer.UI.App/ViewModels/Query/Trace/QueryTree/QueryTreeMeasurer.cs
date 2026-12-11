using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayoutNode;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeMeasurer(QueryTreeLayoutTree tree,
                                        QueryTreePlacer placer,
                                        QueryTreeSceneBuilder scene)
{
    public const double OutsideClearance = 2 * LinkGap;

    private QueryTreeLayoutTree Tree { get; } = tree;

    private QueryTreePlacer Placer { get; } = placer;

    private QueryTreeSceneBuilder Scene { get; } = scene;

    public void Measure(QueryTreeLayoutNode node)
    {
        foreach (var child in node.Children)
        {
            Measure(child);
        }

        var below = node.GetBelow();

        var side = node.GetSide();

        var (main, mainHeight) = MeasureMain(node, below);

        if (node.GetNear() is { Count: > 0 } near)
        {
            var tops = node.GetSideTops(near);

            main = Math.Max(main, node.GetNearColumn(near) + near.Max(c => c.Width));

            mainHeight = Math.Max(mainHeight, tops[^1] + near[^1].Height);
        }

        (main, mainHeight) = MeasureCorners(node, main, mainHeight);

        node.MainWidth = main;

        node.MainHeight = mainHeight;

        var width = main;

        var height = mainHeight;

        var lowest = side.Count > 0 ? side[^1] : null;

        if (node.GetSplit() is { Count: > 0 } split)
        {
            var tops = node.GetSideTops(split);

            width = node.GetRightWidth();

            height = Math.Max(height, tops[^1] + split[^1].Height);

            lowest = split[^1];
        }

        if (side.Count > 0)
        {
            var tops = node.GetSideTops(side);

            width = node.GetSideWidth(side);

            var bottom = tops[^1] + side[^1].Height;

            if (bottom >= height)
            {
                lowest = side[^1];
            }

            height = Math.Max(height, bottom);
        }

        if (node.GetLeftSide() is { Count: > 0 } leftSide)
        {
            var tops = node.GetSideTops(leftSide);

            var bottom = tops[^1] + leftSide[^1].Height;

            if (lowest is null || bottom > height)
            {
                lowest = leftSide[^1];
            }

            height = Math.Max(height, bottom);
        }

        node.OwnedTop = height;

        node.SideShift = 0;

        node.Inset = GetContainerInset(node) + GetOutputSpace(node) + GetLeftSpace(node);

        if (Tree.IsLeftRight && side.Count > 0 && below.Count > 0
            && node.GetOutside(node.GetOwnedSets()) is { Count: > 0 } outside)
        {
            FitOutside(node, side, outside, mainHeight, height);
        }

        if (Tree.IsLeftRight && below.Count > 0)
        {
            RaisePanels(node);
        }

        SetSideContainedWidth(node, side);

        node.Width = Math.Max(Math.Max(main, width + node.SideShift), node.OwnedWidth) + node.Inset;

        node.Height = Math.Max(Math.Max(height, node.OwnedTop + node.OwnedHeight), GetOutputHeight(node));

        node.BottomContainer = node.OwnedTop + node.OwnedHeight < height && lowest is not null
            ? lowest.BottomContainer
            : GetBottomContainer(node, lowest, height > mainHeight);

        if (IsRaisedInto(node))
        {
            node.Height = Math.Min(node.Height, Placer.PlaceTrial(node, () => GetSubtreeBottom(node)));
        }
    }

    private static void KeepInsideSidesOutside(QueryTreeLayoutNode node,
                                               List<List<QueryTreeLayoutNode>> sets,
                                               List<QueryTreeLayoutNode> inside)
    {
        var aboveRight = node.ContainedWidth;

        foreach (var child in inside)
        {
            var childSide = child.GetSide();

            var isSplit = child.GetSplit().Count > 0;

            if (isSplit || (childSide.Count > 0 && !childSide.TrueForAll(c => c.Container == node.Container)))
            {
                var isRaised = childSide.Count > 0 && child.GetRaisedContainer(childSide[0]) is not null;

                var right = isRaised && !isSplit ? aboveRight : node.ContainedWidth;

                var shift = right - (node.GetInsideLeft(child) + child.Inset + child.MainWidth + child.SideShift);

                if (shift > 0 && (isSplit || isRaised || child.HasOutsideRight || !node.IsPassedByLane(sets, child)))
                {
                    child.SideShift += shift;

                    child.Width = Math.Max(child.Width, child.GetRightWidth() + child.SideShift + child.Inset);
                }
            }

            aboveRight = Math.Max(aboveRight, node.GetInsideLeft(child) + child.Inset + child.Width);
        }
    }

    private (double Width, double Height) MeasureCorners(QueryTreeLayoutNode node, double main, double mainHeight)
    {
        var corners = node.GetCorners();

        if (corners.Count == 0)
        {
            return (main, mainHeight);
        }

        var bottom = GetContainedBottom(node);

        foreach (var corner in corners)
        {
            bottom += corner.GetDrop(true);

            corner.CornerTop = bottom;

            bottom += corner.Height;

            main = Math.Max(main, corner.CornerLeft + corner.Width);
        }

        return (main, Math.Max(mainHeight, bottom));
    }

    private double GetContainedBottom(QueryTreeLayoutNode node)
    {
        List<QueryTreeLayoutNode> roots = [.. node.GetOwnedSets().Where(node.IsInside).SelectMany(s => s), .. node.GetNear()];

        if (roots.Count == 0)
        {
            return node.Node.Height;
        }

        return Placer.PlaceTrial(node, () =>
        {
            var right = node.Node.X - node.NodeOffset + node.ContainedWidth;

            return GetSubtree(roots).Where(n => n.Container == node.Container || n.Node.X < right)
                                    .Select(n => n.Node.Y + n.Node.Height - node.Node.Y)
                                    .Append(node.Node.Height)
                                    .Max();
        });
    }

    private static void SetCornerLefts(QueryTreeLayoutNode node)
    {
        var right = node.ContainedWidth;

        if (node.GetNear() is { Count: > 0 } near)
        {
            var column = node.GetNearColumn(near);

            right = near.Where(c => c.Container == node.Container).Select(c => column + c.Inset + c.ContainedWidth).Append(right).Max();
        }

        foreach (var corner in node.GetCorners())
        {
            corner.CornerLeft = Math.Max(node.NodeOffset + corner.Before, right - corner.Inset - corner.ContainedWidth);

            node.ContainedWidth = Math.Max(node.ContainedWidth, corner.CornerLeft + corner.Inset + corner.ContainedWidth);
        }
    }

    private static double GetLeftSpace(QueryTreeLayoutNode node)
        => node.GetLeftSide() is { Count: > 0 } leftSide ? leftSide.Max(c => c.Width) + node.GetSideGap(leftSide) : 0;

    private static void SetSideContainedWidth(QueryTreeLayoutNode node, List<QueryTreeLayoutNode> side)
    {
        if (node.Container is not { } container || side.Count == 0)
        {
            return;
        }

        var column = node.GetSideColumn(side) + node.SideShift;

        foreach (var child in side.Where(c => c.Container == container))
        {
            node.ContainedWidth = Math.Max(node.ContainedWidth, column + child.Inset + child.ContainedWidth);
        }
    }

    private static double GetOutputSpace(QueryTreeLayoutNode node)
        => node.GetOutputs() is { Count: > 0 } outputs ? outputs.Max(c => c.Before + c.Width) + ColumnGap : 0;

    private static double GetOutputHeight(QueryTreeLayoutNode node)
        => node.GetOutputs() is { Count: > 0 } outputs
            ? node.OutputTop + outputs.Sum(c => c.Above + c.Height) + (outputs.Count - 1) * RowGap
            : 0;

    private static double GetSideShift(List<QueryTreeArea> sideAreas, List<QueryTreeArea> outsideAreas, double move, double gap)
    {
        var blocked = new List<(double Low, double High)>();

        foreach (var outside in outsideAreas)
        {
            foreach (var side in sideAreas)
            {
                if (outside.Top + move < side.Bottom + OutsideClearance - Tolerance
                    && side.Top < outside.Bottom + move + OutsideClearance - Tolerance)
                {
                    blocked.Add((outside.Left - gap - side.Right, outside.Right + gap - side.Left));
                }
            }
        }

        var shift = 0d;

        for (var isMoved = true; isMoved;)
        {
            isMoved = false;

            foreach (var (low, high) in blocked)
            {
                if (shift > low + Tolerance && shift < high - Tolerance)
                {
                    shift = high;

                    isMoved = true;
                }
            }
        }

        return shift;
    }

    private (double Width, double Height) MeasureMain(QueryTreeLayoutNode node, List<QueryTreeLayoutNode> below)
    {
        var owner = node.Node;

        node.OwnedWidth = 0;

        node.OwnedHeight = 0;

        node.ContainedWidth = owner.Width;

        if (below.Count == 0)
        {
            node.NodeOffset = 0;

            SetCornerLefts(node);

            return (owner.Width, owner.Height);
        }

        if (!Tree.IsLeftRight)
        {
            var width = Math.Max(owner.Width, GetRowWidth(below));

            node.NodeOffset = (width - owner.Width) / 2;

            return (width, owner.Height + (GetLevelGap(below) + below.Max(c => c.Height)));
        }

        var sets = node.GetOwnedSets();

        node.NodeOffset = node.GetLaneSpace(sets, false);

        var rightSpace = node.GetLaneSpace(sets, true);

        List<QueryTreeLayoutNode> inside = [.. sets.Where(node.IsInside).SelectMany(s => s)];

        node.ContainedWidth = Math.Max(node.NodeOffset + owner.Width + rightSpace,
                                       inside.Count > 0 ? inside.Max(c => node.GetInsideLeft(c) + c.Inset + c.ContainedWidth) : 0);

        SetCornerLefts(node);

        KeepInsideSidesOutside(node, sets, inside);

        node.OwnedWidth = node.NodeOffset + Math.Max(below.Max(c => OwnedIndent + c.Before + c.Width), owner.Width + rightSpace);

        foreach (var child in below)
        {
            child.Rise = 0;
        }

        SetOwnedHeight(node, sets);

        var insideWidth = inside.Count > 0 ? node.NodeOffset + inside.Max(c => OwnedIndent + c.Before + c.Width) : 0;

        return (Math.Max(node.NodeOffset + owner.Width + rightSpace, insideWidth),
                owner.Height + inside.Sum(c => c.GetDrop(true) + c.Height));
    }

    private void FitOutside(QueryTreeLayoutNode node,
                            List<QueryTreeLayoutNode> side,
                            List<QueryTreeLayoutNode> outside,
                            double mainHeight,
                            double height)
    {
        var (sideAreas, outsideAreas) = Placer.PlaceTrial(node, () => (GetAreas(side), GetAreas(outside)));

        var mainRight = node.Inset + node.MainWidth;

        var sideRight = sideAreas.Max(a => a.Right);

        var sideBottom = sideAreas.Max(a => a.Bottom);

        var outsideRight = outsideAreas.Max(a => a.Right);

        var outsideBottom = outsideAreas.Max(a => a.Bottom);

        var highest = mainHeight - height;

        var best = (Cost: double.MaxValue, Shift: 0d, Move: 0d);

        var moves = outsideAreas.SelectMany(o => sideAreas.Select(s => s.Bottom + OutsideClearance - o.Top))
                                .Append(highest)
                                .Where(m => m >= highest && m < -Tolerance)
                                .Append(0)
                                .Distinct();

        foreach (var move in moves)
        {
            var shift = move < -Tolerance ? GetSideShift(sideAreas, outsideAreas, move, OutsideClearance + node.OutsideGap) : 0;

            var cost = Math.Max(mainRight, Math.Max(sideRight + shift, outsideRight))
                       * Math.Max(mainHeight, Math.Max(sideBottom, outsideBottom + move));

            if (cost < best.Cost - Tolerance
                || (Math.Abs(cost - best.Cost) <= Tolerance && (shift, move).CompareTo((best.Shift, best.Move)) < 0))
            {
                best = (cost, shift, move);
            }
        }

        node.OwnedTop = height + best.Move;

        node.SideShift = best.Shift;
    }

    private static void SetOwnedHeight(QueryTreeLayoutNode node, List<List<QueryTreeLayoutNode>> sets)
    {
        node.OwnedHeight = 0;

        var upper = node.Container;

        foreach (var child in node.GetOutside(sets))
        {
            var top = node.OwnedHeight;

            var bottom = top + child.GetDrop(false) + GetBranchGap(upper, child.Container) + child.Height - child.Rise;

            if (bottom > top)
            {
                node.OwnedHeight = bottom;

                upper = child.BottomContainer;
            }
        }
    }

    private static double GetColumnBottom(QueryTreeLayoutNode node)
        => Math.Max(Math.Max(node.MainHeight, GetOutputHeight(node)), node.OwnedHeight > 0 ? node.OwnedTop + node.OwnedHeight : 0);

    private void RaisePanels(QueryTreeLayoutNode node)
    {
        var sets = node.GetOwnedSets();

        var outside = node.GetOutside(sets);

        var isRaised = false;

        for (var index = 1; index < outside.Count; index++)
        {
            var (above, panel) = (outside[index - 1], outside[index]);

            if (panel.Node.Panel is null || panel.IsOnRight || above.GetSide() is not { Count: > 0 } side)
            {
                continue;
            }

            var rise = above.Height - GetColumnBottom(above)
                       + GetBranchGap(above.BottomContainer, panel.Container)
                       - GetBranchGap(above.Container, panel.Container);

            if (rise <= Tolerance)
            {
                continue;
            }

            var (sideAreas, panelAreas) = Placer.PlaceTrial(node, () => (GetAreas(side), GetAreas([panel])));

            above.SideShift += GetSideShift(sideAreas, panelAreas, -rise, OutsideClearance + above.OutsideGap);

            above.Width = Math.Max(above.Width, above.GetSideWidth(side) + above.SideShift + above.Inset);

            panel.Rise = rise;

            isRaised = true;
        }

        if (isRaised)
        {
            SetOwnedHeight(node, sets);

            node.OwnedWidth = Math.Max(node.OwnedWidth, outside.Max(c => node.NodeOffset + OwnedIndent + c.Before + c.Width));
        }
    }

    private List<QueryTreeArea> GetAreas(List<QueryTreeLayoutNode> roots)
    {
        var subtree = GetSubtree(roots);

        return [.. subtree.Select(n => GetBounds(n.Node)),
                .. subtree.Where(n => n.Container is not null)
                          .GroupBy(n => n.Container!.Value)
                          .Select(g => Scene.GetBounds([.. g.Select(n => n.Node)]))];
    }

    private bool IsRaisedInto(QueryTreeLayoutNode node)
        => Tree.IsLeftRight
           && node.Container == node.Node.Id
           && GetSubtree([node]).Any(n => n.GetSide() is [var first, ..] && n.GetRaisedContainer(first) == node);

    private static double GetSubtreeBottom(QueryTreeLayoutNode node)
        => GetSubtree([node]).Max(n => n.Node.Y + n.Node.Height) - node.Node.Y;

    private long? GetBottomContainer(QueryTreeLayoutNode node, QueryTreeLayoutNode? lowest, bool isSideLower)
    {
        if (Tree.IsLeftRight && node.GetOutside(node.GetOwnedSets()) is [.., var last])
        {
            return last.BottomContainer;
        }

        if (isSideLower && lowest is not null)
        {
            return lowest.BottomContainer;
        }

        return node.Container;
    }

    private double GetContainerInset(QueryTreeLayoutNode node)
    {
        if (!Tree.IsLeftRight
            || node.Container != node.Node.Id
            || (node.Placement == QueryTreePlacement.Split && IsFolded(node.Node)))
        {
            return 0;
        }

        var lanes = node.GetOwnedSets().Count(s => node.IsInside(s) && !s[0].IsOnRight && !IsFromBottom(s));

        var left = node.NodeOffset - lanes * OwnedLaneGap - PanelPadding;

        return Math.Max(0, ContainerMargin - LaneGap - left);
    }
}
