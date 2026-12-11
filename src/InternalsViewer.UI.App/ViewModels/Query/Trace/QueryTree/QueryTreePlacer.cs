using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayoutNode;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreePlacer(QueryTreeLayoutTree tree, QueryTreeSceneBuilder scene)
{
    private const double ContainerStagger = 30;

    private QueryTreeLayoutTree Tree { get; } = tree;

    private QueryTreeSceneBuilder Scene { get; } = scene;

    public void Place(QueryTreeLayoutNode node, double left, double top)
    {
        PlaceOutputs(node, left, top);

        left += node.Inset;

        if (node.Node.Align is { } name && Tree.AlignLefts.TryGetValue(name, out var column))
        {
            left = Math.Max(left, column - node.NodeOffset);
        }

        node.Node.X = left + node.NodeOffset;

        node.Node.Y = top;

        if (node.GetBelow() is { Count: > 0 } below)
        {
            if (Tree.IsLeftRight)
            {
                PlaceOwned(node, top + node.OwnedTop);
            }
            else
            {
                PlaceBelow(node.Node, below, left + (node.MainWidth - GetRowWidth(below)) / 2);
            }
        }

        if (node.GetNear() is { Count: > 0 } near)
        {
            PlaceSide(node, near, left + node.GetNearColumn(near));
        }

        foreach (var corner in node.GetCorners())
        {
            Place(corner, left + corner.CornerLeft, top + corner.CornerTop);
        }

        if (node.GetSplit() is { Count: > 0 } split)
        {
            PlaceSide(node, split, left + node.GetSplitColumn(split) + node.SideShift, IsRaised(split));
        }

        var side = node.GetSide();

        if (side.Count > 0)
        {
            PlaceSide(node, side, left + node.GetSideColumn(side) + node.SideShift);
        }

        if (node.GetLeftSide() is { Count: > 0 } leftSide)
        {
            PlaceLeftSide(node, leftSide, left - node.GetSideGap(leftSide));
        }
    }

    public T PlaceTrial<T>(QueryTreeLayoutNode node, Func<T> read)
    {
        var (lineCount, connectionCount) = (Scene.Lines.Count, Scene.Connections.Count);

        Place(node, 0, 0);

        var result = read();

        Scene.Lines.RemoveRange(lineCount, Scene.Lines.Count - lineCount);

        Scene.Connections.RemoveRange(connectionCount, Scene.Connections.Count - connectionCount);

        return result;
    }

    private void PlaceOutputs(QueryTreeLayoutNode node, double left, double top)
    {
        var y = top + node.OutputTop;

        foreach (var output in node.GetOutputs())
        {
            y += output.Above;

            Place(output, left + output.Before, y);

            y += output.Height + RowGap;
        }
    }

    private void PlaceOwned(QueryTreeLayoutNode node, double top)
    {
        var owner = node.Node;

        var sets = node.GetOwnedSets();

        var insideY = owner.Y + owner.Height;

        var y = top;

        var upper = node.Container;

        for (var index = 0; index < sets.Count; index++)
        {
            var members = sets[index];

            var isInside = node.IsInside(members);

            var isRight = members[0].IsOnRight;

            var row = members[0].Row;

            var isBottom = IsFromBottom(members);

            var edge = isRight ? owner.X + owner.Width : owner.X;

            var lane = isBottom
                ? owner.X + OwnedIndent / 2
                : isRight ? edge + node.GetOwnedLaneOffset(sets, index) : edge - node.GetOwnedLaneOffset(sets, index);

            var fromY = isBottom ? owner.Y + owner.Height : owner.Y + GetRowMiddle(owner, row);

            var stub = new QueryTreeLine(isBottom ? lane : edge, fromY, lane, fromY);

            double GetLeft(QueryTreeLayoutNode child) => owner.X + node.GetOwnedLeft(child, isRight);

            if (!isBottom)
            {
                Scene.Lines.Add(stub);
            }

            var bottom = fromY;

            var isStraight = false;

            foreach (var child in members)
            {
                if (isInside)
                {
                    insideY += child.GetDrop(true);

                    Place(child, GetLeft(child), insideY);

                    insideY += child.Height;
                }
                else
                {
                    var start = y;

                    y += child.GetDrop(false) + GetBranchGap(upper, child.Container) - child.Rise;

                    Place(child, GetLeft(child), y);

                    y += child.Height;

                    if (y > start)
                    {
                        upper = child.BottomContainer;
                    }
                    else
                    {
                        y = start;
                    }
                }

                var target = child.Node;

                if (target.Operator is not null)
                {
                    var titleY = target.Y + GetTitleMiddle(target);

                    var entry = new QueryTreeLine(lane, titleY, lane < target.X ? target.X : target.X + target.Width, titleY);

                    Scene.Lines.Add(entry);

                    AddConnection(owner, row, target, stub, new QueryTreeLine(lane, fromY, lane, titleY), entry);

                    bottom = titleY;

                    continue;
                }

                if (!isBottom
                    && child == members[^1]
                    && lane > target.X + OwnedIndent
                    && lane < target.X + target.Width - OwnedIndent)
                {
                    AddConnection(owner, row, target, stub, new QueryTreeLine(lane, fromY, lane, target.Y));

                    bottom = target.Y;

                    continue;
                }

                var aboveY = target.Y - (child.IsEntering(isInside) ? PanelPadding + ContainerMargin : Tree.EndLead);

                var centre = target.X + target.Width / 2;

                var isUnder = centre > owner.X && centre < owner.X + owner.Width;

                if (isBottom && isInside && index == 0 && members.Count == 1 && isUnder)
                {
                    var straight = new QueryTreeLine(centre, fromY, centre, target.Y);

                    Scene.Lines.Add(straight);

                    AddConnection(owner, row, target, straight);

                    isStraight = true;

                    continue;
                }

                var branch = new QueryTreeLine(lane, aboveY, centre, aboveY);

                var drop = new QueryTreeLine(centre, aboveY, centre, target.Y);

                Scene.Lines.Add(branch);

                Scene.Lines.Add(drop);

                AddConnection(owner, row, target, stub, new QueryTreeLine(lane, fromY, lane, aboveY), branch, drop);

                bottom = aboveY;
            }

            if (!isStraight)
            {
                Scene.Lines.Add(new QueryTreeLine(lane, fromY, lane, bottom));
            }
        }
    }

    private void PlaceBelow(QueryTreeNode parent, List<QueryTreeLayoutNode> below, double rowLeft)
    {
        var trunk = parent.X + parent.Width / 2;

        var gap = GetLevelGap(below);

        var bus = parent.Y + parent.Height + gap / 2;

        var rowTop = parent.Y + parent.Height + gap;

        var stem = new QueryTreeLine(trunk, parent.Y + parent.Height, trunk, bus);

        var ends = new List<double> { trunk };

        var x = rowLeft;

        foreach (var child in below)
        {
            x += child.Before;

            Place(child, x, rowTop);

            var target = child.Node;

            var centre = target.X + target.Width / 2;

            ends.Add(centre);

            var drop = new QueryTreeLine(centre, bus, centre, rowTop);

            Scene.Lines.Add(drop);

            AddConnection(parent, -1, target, stem, new QueryTreeLine(trunk, bus, centre, bus), drop);

            x += child.Width + ColumnGap;
        }

        Scene.Lines.Add(stem);

        Scene.Lines.Add(new QueryTreeLine(ends.Min(), bus, ends.Max(), bus));
    }

    private void PlaceSide(QueryTreeLayoutNode node, List<QueryTreeLayoutNode> side, double column, bool isRaised = true)
    {
        var parent = node.Node;

        var tops = node.GetSideTops(side);

        if (isRaised)
        {
            tops[0] = GetRaisedTop(node, side[0], column, parent.Y + tops[0]) - parent.Y;
        }

        for (var index = 0; index < side.Count; index++)
        {
            Place(side[index], column, parent.Y + tops[index]);
        }

        var lanes = 0;

        foreach (var members in GetRowSets(side))
        {
            var row = members[0].Row;

            lanes++;

            var lane = column - node.GetFirstLane() - (lanes - 1) * LinkGap;

            var fromY = parent.Y + GetRowMiddle(parent, row);

            if (members is [var only] && Math.Abs(only.Node.Y + GetTitleMiddle(only.Node) - fromY) <= Tolerance)
            {
                var straight = new QueryTreeLine(parent.X + parent.Width, fromY, only.Node.X, fromY);

                Scene.Lines.Add(straight);

                AddConnection(parent, row, only.Node, straight);

                continue;
            }

            var stub = new QueryTreeLine(parent.X + parent.Width, fromY, lane, fromY);

            var top = Math.Min(fromY, members.Min(m => m.Node.Y + GetTitleMiddle(m.Node)));

            var bottom = Math.Max(fromY, members.Max(m => m.Node.Y + GetTitleMiddle(m.Node)));

            Scene.Lines.Add(stub);

            if (bottom - top > Tolerance)
            {
                var trunk = new QueryTreeLine(lane, top, lane, bottom);

                Scene.Lines.Add(trunk);
            }

            foreach (var member in members)
            {
                var target = member.Node;

                var toY = target.Y + GetTitleMiddle(target);

                var branch = new QueryTreeLine(lane, toY, target.X, toY);

                Scene.Lines.Add(branch);

                AddConnection(parent, row, target, stub, new QueryTreeLine(lane, fromY, lane, toY), branch);
            }
        }
    }

    private void PlaceLeftSide(QueryTreeLayoutNode node, List<QueryTreeLayoutNode> side, double column)
    {
        var parent = node.Node;

        var tops = node.GetSideTops(side);

        for (var index = 0; index < side.Count; index++)
        {
            Place(side[index], column - side[index].Width, parent.Y + tops[index]);
        }

        var lanes = 0;

        foreach (var members in GetRowSets(side))
        {
            var row = members[0].Row;

            lanes++;

            var lane = column + node.GetFirstLane() + (lanes - 1) * LinkGap;

            var fromY = parent.Y + GetRowMiddle(parent, row);

            if (members is [var only] && Math.Abs(only.Node.Y + GetTitleMiddle(only.Node) - fromY) <= Tolerance)
            {
                var straight = new QueryTreeLine(parent.X, fromY, only.Node.X + only.Node.Width, fromY);

                Scene.Lines.Add(straight);

                AddConnection(parent, row, only.Node, straight);

                continue;
            }

            var stub = new QueryTreeLine(parent.X, fromY, lane, fromY);

            var top = Math.Min(fromY, members.Min(m => m.Node.Y + GetTitleMiddle(m.Node)));

            var bottom = Math.Max(fromY, members.Max(m => m.Node.Y + GetTitleMiddle(m.Node)));

            Scene.Lines.Add(stub);

            if (bottom - top > Tolerance)
            {
                Scene.Lines.Add(new QueryTreeLine(lane, top, lane, bottom));
            }

            foreach (var member in members)
            {
                var target = member.Node;

                var toY = target.Y + GetTitleMiddle(target);

                var branch = new QueryTreeLine(lane, toY, target.X + target.Width, toY);

                Scene.Lines.Add(branch);

                AddConnection(parent, row, target, stub, new QueryTreeLine(lane, fromY, lane, toY), branch);
            }
        }
    }

    private double GetRaisedTop(QueryTreeLayoutNode node, QueryTreeLayoutNode child, double column, double top)
    {
        if (node.GetRaisedContainer(child) is not { } root)
        {
            return top;
        }

        var box = root.Node;

        var stagger = child.Placement != QueryTreePlacement.Split ? ContainerStagger
            : box.Operator is null ? 0
            : QueryTreeNode.OperatorHeight;

        var raised = box.Y + stagger + child.Above;

        if (child.Placement == QueryTreePlacement.Split)
        {
            raised = Math.Max(raised, GetSplitFloor(node, root, child));
        }

        if (column < box.X + box.Width + ColumnGap && column + child.Width > box.X - ColumnGap)
        {
            raised = Math.Max(raised, box.Y + box.Height + RowGap + child.Above);
        }

        return Math.Min(top, raised);
    }

    private static double GetSplitFloor(QueryTreeLayoutNode node, QueryTreeLayoutNode root, QueryTreeLayoutNode child)
    {
        var lines = node.GetSide().Where(s => s.Row < child.Row).Select(s => node.Node.Y + GetRowMiddle(node.Node, s.Row));

        if (root != node)
        {
            lines = lines.Concat(root.GetSide().Select(s => root.Node.Y + GetRowMiddle(root.Node, s.Row)));
        }

        var reserved = child.Node.Operator is null ? 0 : QueryTreeNode.OperatorHeight;

        return lines.Select(y => y + RowGap / 2 - reserved).DefaultIfEmpty(double.MinValue).Max();
    }

    private void AddConnection(QueryTreeNode source, int row, QueryTreeNode target, params QueryTreeLine[] lines)
        => Scene.Connections.Add(new QueryTreeConnection(source.Id,
                                                         row,
                                                         target.Id,
                                                         lines.Where(l => l.X1 != l.X2 || l.Y1 != l.Y2).ToList(),
                                                         source.Rows.ElementAtOrDefault(row)?.IsOutput == true,
                                                         IsCopy: source.Rows.ElementAtOrDefault(row)?.IsCopy == true));
}
