using System;
using System.Collections.Generic;
using System.Linq;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayoutNode;
using Area = (double Left, double Top, double Right, double Bottom);

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeMeasurer(QueryTreeLayoutTree tree,
                                        QueryTreePlacer placer,
                                        QueryTreeSceneBuilder scene)
{
    private const double OutsideClearance = 2 * LinkGap;

    private QueryTreeLayoutTree Tree { get; } = tree;

    private QueryTreePlacer Placer { get; } = placer;

    private QueryTreeSceneBuilder Scene { get; } = scene;

    public void Measure(QueryTreeLayoutNode node)
    {
        foreach (var child in node.Children)
        {
            Measure(child);
        }

        var hat = node.Hat;

        var below = node.GetBelow();

        var side = node.GetSide();

        var (main, mainHeight) = hat is not null ? MeasureHat(node, hat) : MeasureMain(node, below);

        if (hat is null && node.GetNear() is { Count: > 0 } near)
        {
            var tops = node.GetSideTops(near);

            main = Math.Max(main, node.GetNearColumn(near) + near.Max(c => c.Width));

            mainHeight = Math.Max(mainHeight, tops[^1] + near[^1].Height);
        }

        node.MainWidth = main;

        var width = main;

        var height = mainHeight;

        if (side.Count > 0)
        {
            var tops = node.GetSideTops(side);

            width = main + node.GetSideGap(side) + side.Max(c => c.Before) + side.Max(c => c.Width);

            height = Math.Max(mainHeight, tops[^1] + side[^1].Height);
        }

        node.OwnedTop = height;

        node.SideShift = 0;

        node.Inset = GetContainerInset(node) + GetOutputSpace(node);

        if (Tree.IsLeftRight && hat is null && side.Count > 0 && below.Count > 0
            && node.GetOutside(node.GetOwnedSets()) is { Count: > 0 } outside)
        {
            FitOutside(node, side, outside, mainHeight, height);
        }

        if (Tree.IsLeftRight && hat is not null && side.Count > 0)
        {
            FitHatSide(node, hat, side);
        }

        node.Width = Math.Max(Math.Max(main, width + node.SideShift), node.OwnedWidth) + node.Inset;

        node.Height = Math.Max(Math.Max(height, node.OwnedTop + node.OwnedHeight), GetOutputHeight(node));

        node.BottomContainer = node.OwnedTop + node.OwnedHeight < height
            ? side[^1].BottomContainer
            : GetBottomContainer(node, hat, side, height > mainHeight);
    }

    private static (double Width, double Height) MeasureHat(QueryTreeLayoutNode node, QueryTreeLayoutNode hat)
    {
        var wrapper = node.Node;

        var centre = hat.NodeOffset + hat.Node.Width / 2;

        var offset = Math.Max(0, wrapper.Width / 2 - centre);

        node.NodeOffset = offset + centre - wrapper.Width / 2;

        return (Math.Max(offset + hat.Width, offset + centre + wrapper.Width / 2), wrapper.Height + HatGap + hat.Height);
    }

    private static double GetOutputSpace(QueryTreeLayoutNode node)
        => node.GetOutputs() is { Count: > 0 } outputs ? outputs.Max(c => c.Before + c.Width) + ColumnGap : 0;

    private static double GetOutputHeight(QueryTreeLayoutNode node)
        => node.GetOutputs() is { Count: > 0 } outputs
            ? node.OutputTop + outputs.Sum(c => c.Above + c.Height) + (outputs.Count - 1) * RowGap
            : 0;

    private static double GetSideShift(List<Area> sideAreas, List<Area> outsideAreas, double move)
    {
        var blocked = new List<(double Low, double High)>();

        foreach (var outside in outsideAreas)
        {
            foreach (var side in sideAreas)
            {
                if (outside.Top + move < side.Bottom + OutsideClearance - Tolerance
                    && side.Top < outside.Bottom + move + OutsideClearance - Tolerance)
                {
                    blocked.Add((outside.Left - OutsideClearance - side.Right, outside.Right + OutsideClearance - side.Left));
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

        if (below.Count == 0)
        {
            node.NodeOffset = 0;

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

        node.OwnedWidth = node.NodeOffset + Math.Max(below.Max(c => OwnedIndent + c.Before + c.Width), owner.Width + rightSpace);

        List<QueryTreeLayoutNode> inside = [.. sets.Where(node.IsInside).SelectMany(s => s)];

        var upper = node.Container;

        foreach (var child in node.GetOutside(sets))
        {
            var gap = RowGap + child.GetDropLift(false) + GetBranchGap(upper, child.Container);

            node.OwnedHeight += gap + child.Above + child.Height;

            upper = child.BottomContainer;
        }

        var insideWidth = inside.Count > 0 ? node.NodeOffset + inside.Max(c => OwnedIndent + c.Before + c.Width) : 0;

        return (Math.Max(node.NodeOffset + owner.Width + rightSpace, insideWidth),
                owner.Height + inside.Sum(c => RowGap + c.GetDropLift(true) + c.Above + c.Height));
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
            var shift = move < -Tolerance ? GetSideShift(sideAreas, outsideAreas, move) : 0;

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

    private void FitHatSide(QueryTreeLayoutNode node, QueryTreeLayoutNode hat, List<QueryTreeLayoutNode> side)
    {
        var shift = node.NodeOffset + node.Node.Width - node.MainWidth;

        if (shift > -Tolerance)
        {
            return;
        }

        var (sideAreas, hatAreas) = Placer.PlaceTrial(node, () => (GetAreas(side, false), GetAreas([hat], false)));

        var isClear = !sideAreas.Exists(s => hatAreas.Exists(h => s.Left + shift < h.Right + OutsideClearance
                                                                  && h.Left < s.Right + shift + OutsideClearance
                                                                  && s.Top < h.Bottom + OutsideClearance
                                                                  && h.Top < s.Bottom + OutsideClearance));

        if (isClear)
        {
            node.SideShift = shift;
        }
    }

    private List<Area> GetAreas(List<QueryTreeLayoutNode> roots, bool hasContainers = true)
    {
        var subtree = GetSubtree(roots);

        return [.. subtree.Select(n => (n.Node.X, n.Node.Y, n.Node.X + n.Node.Width, n.Node.Y + n.Node.Height)),
                .. subtree.Where(n => hasContainers && n.Container is not null)
                          .GroupBy(n => n.Container!.Value)
                          .Select(g => Scene.GetBounds([.. g.Select(n => n.Node)]))];
    }

    private long? GetBottomContainer(QueryTreeLayoutNode node,
                                     QueryTreeLayoutNode? hat,
                                     List<QueryTreeLayoutNode> side,
                                     bool isSideLower)
    {
        if (Tree.IsLeftRight && node.GetOutside(node.GetOwnedSets()) is [.., var last])
        {
            return last.BottomContainer;
        }

        if (isSideLower)
        {
            return side[^1].BottomContainer;
        }

        return hat is not null ? hat.BottomContainer : node.Container;
    }

    private double GetContainerInset(QueryTreeLayoutNode node)
    {
        if (!Tree.IsLeftRight || node.Container != node.Node.Id)
        {
            return 0;
        }

        var inner = node.Hat ?? node;

        var lanes = inner.GetOwnedSets().Count(s => inner.IsInside(s) && !s[0].IsRight);

        var left = inner.NodeOffset - lanes * OwnedLaneGap - PanelPadding;

        return Math.Max(0, ContainerMargin - LaneGap - left);
    }
}
