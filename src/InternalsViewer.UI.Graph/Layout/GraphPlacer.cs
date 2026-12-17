using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Layout.Enums;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;
using static InternalsViewer.UI.Graph.Layout.GraphLayout;
using static InternalsViewer.UI.Graph.Layout.GraphLayoutNode;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed class GraphPlacer(GraphLayoutTree tree, GraphSceneBuilder scene)
{
    private const double ContainerStagger = 30;

    private GraphLayoutTree Tree { get; } = tree;

    private GraphSceneBuilder Scene { get; } = scene;

    public void Place(GraphLayoutNode node, double left, double top)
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

    public T PlaceTrial<T>(GraphLayoutNode node, Func<T> read)
    {
        var (lineCount, connectionCount) = (Scene.Lines.Count, Scene.Connections.Count);

        Place(node, 0, 0);

        var result = read();

        Scene.Lines.RemoveRange(lineCount, Scene.Lines.Count - lineCount);

        Scene.Connections.RemoveRange(connectionCount, Scene.Connections.Count - connectionCount);

        return result;
    }

    private void PlaceOutputs(GraphLayoutNode node, double left, double top)
    {
        var y = top + node.OutputTop;

        foreach (var output in node.GetOutputs())
        {
            y += output.Above;

            Place(output, left + output.Before, y);

            y += output.Height + RowGap;
        }
    }

    private void PlaceOwned(GraphLayoutNode node, double top)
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

            var stub = new GraphLine(isBottom ? lane : edge, fromY, lane, fromY);

            double GetLeft(GraphLayoutNode child) => owner.X + node.GetOwnedLeft(child, isRight);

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

                if (child.IsDropped)
                {
                    continue;
                }

                var target = child.Node;

                if (target.HasContainerHeader)
                {
                    var titleY = target.Y + GetTitleMiddle(target);

                    var entry = new GraphLine(lane, titleY, lane < target.X ? target.X : target.X + target.Width, titleY);

                    Scene.Lines.Add(entry);

                    AddConnection(owner, row, target, stub, new GraphLine(lane, fromY, lane, titleY), entry);

                    bottom = titleY;

                    continue;
                }

                if (!isBottom
                    && child == members[^1]
                    && lane > target.X + OwnedIndent
                    && lane < target.X + target.Width - OwnedIndent)
                {
                    AddConnection(owner, row, target, stub, new GraphLine(lane, fromY, lane, target.Y));

                    bottom = target.Y;

                    continue;
                }

                var aboveY = target.Y - (child.IsEntering(isInside) ? PanelPadding + ContainerMargin : Tree.EndLead);

                var centre = target.X + target.Width / 2;

                var isUnder = centre > owner.X && centre < owner.X + owner.Width;

                if (isBottom && isInside && index == 0 && members.Count == 1 && isUnder)
                {
                    var straight = new GraphLine(centre, fromY, centre, target.Y);

                    Scene.Lines.Add(straight);

                    AddConnection(owner, row, target, straight);

                    isStraight = true;

                    continue;
                }

                var branch = new GraphLine(lane, aboveY, centre, aboveY);

                var drop = new GraphLine(centre, aboveY, centre, target.Y);

                Scene.Lines.Add(branch);

                Scene.Lines.Add(drop);

                AddConnection(owner, row, target, stub, new GraphLine(lane, fromY, lane, aboveY), branch, drop);

                bottom = aboveY;
            }

            if (!isStraight && !members[0].IsDropped)
            {
                Scene.Lines.Add(new GraphLine(lane, fromY, lane, bottom));
            }
        }
    }

    private void PlaceBelow(GraphNode parent, List<GraphLayoutNode> below, double rowLeft)
    {
        var trunk = parent.X + parent.Width / 2;

        var gap = GetLevelGap(below);

        var bus = parent.Y + parent.Height + gap / 2;

        var rowTop = parent.Y + parent.Height + gap;

        var stem = new GraphLine(trunk, parent.Y + parent.Height, trunk, bus);

        var ends = new List<double> { trunk };

        var x = rowLeft;

        foreach (var child in below)
        {
            x += child.Before;

            Place(child, x, rowTop);

            var target = child.Node;

            var centre = target.X + target.Width / 2;

            ends.Add(centre);

            var drop = new GraphLine(centre, bus, centre, rowTop);

            Scene.Lines.Add(drop);

            AddConnection(parent, -1, target, stem, new GraphLine(trunk, bus, centre, bus), drop);

            x += child.Width + ColumnGap;
        }

        Scene.Lines.Add(stem);

        Scene.Lines.Add(new GraphLine(ends.Min(), bus, ends.Max(), bus));
    }

    private void PlaceSide(GraphLayoutNode node, List<GraphLayoutNode> side, double column, bool isRaised = true)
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
                var straight = new GraphLine(parent.X + parent.Width, fromY, only.Node.X, fromY);

                Scene.Lines.Add(straight);

                AddConnection(parent, row, only.Node, straight);

                continue;
            }

            var stub = new GraphLine(parent.X + parent.Width, fromY, lane, fromY);

            var top = Math.Min(fromY, members.Min(m => m.Node.Y + GetTitleMiddle(m.Node)));

            var bottom = Math.Max(fromY, members.Max(m => m.Node.Y + GetTitleMiddle(m.Node)));

            Scene.Lines.Add(stub);

            if (bottom - top > Tolerance)
            {
                var trunk = new GraphLine(lane, top, lane, bottom);

                Scene.Lines.Add(trunk);
            }

            foreach (var member in members)
            {
                var target = member.Node;

                var toY = target.Y + GetTitleMiddle(target);

                var branch = new GraphLine(lane, toY, target.X, toY);

                Scene.Lines.Add(branch);

                AddConnection(parent, row, target, stub, new GraphLine(lane, fromY, lane, toY), branch);
            }
        }
    }

    private void PlaceLeftSide(GraphLayoutNode node, List<GraphLayoutNode> side, double column)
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
                var straight = new GraphLine(parent.X, fromY, only.Node.X + only.Node.Width, fromY);

                Scene.Lines.Add(straight);

                AddConnection(parent, row, only.Node, straight);

                continue;
            }

            var stub = new GraphLine(parent.X, fromY, lane, fromY);

            var top = Math.Min(fromY, members.Min(m => m.Node.Y + GetTitleMiddle(m.Node)));

            var bottom = Math.Max(fromY, members.Max(m => m.Node.Y + GetTitleMiddle(m.Node)));

            Scene.Lines.Add(stub);

            if (bottom - top > Tolerance)
            {
                Scene.Lines.Add(new GraphLine(lane, top, lane, bottom));
            }

            foreach (var member in members)
            {
                var target = member.Node;

                var toY = target.Y + GetTitleMiddle(target);

                var branch = new GraphLine(lane, toY, target.X + target.Width, toY);

                Scene.Lines.Add(branch);

                AddConnection(parent, row, target, stub, new GraphLine(lane, fromY, lane, toY), branch);
            }
        }
    }

    private static double GetRaisedTop(GraphLayoutNode node, GraphLayoutNode child, double column, double top)
    {
        if (node.GetRaisedContainer(child) is not { } root)
        {
            return top;
        }

        var box = root.Node;

        var stagger = child.Placement != GraphPlacement.Split ? ContainerStagger
                      : !box.HasContainerHeader ? 0
                      : GraphNode.ContainerHeaderHeight;

        var raised = box.Y + stagger + child.Above;

        if (child.Placement == GraphPlacement.Split)
        {
            raised = Math.Max(raised, GetSplitFloor(node, root, child));
        }

        if (column < box.X + box.Width + ColumnGap && column + child.Width > box.X - ColumnGap)
        {
            raised = Math.Max(raised, box.Y + box.Height + RowGap + child.Above);
        }

        return Math.Min(top, raised);
    }

    private static double GetSplitFloor(GraphLayoutNode node, GraphLayoutNode root, GraphLayoutNode child)
    {
        var lines = node.GetSide().Where(s => s.Row < child.Row).Select(s => node.Node.Y + GetRowMiddle(node.Node, s.Row));

        if (root != node)
        {
            lines = lines.Concat(root.GetSide().Select(s => root.Node.Y + GetRowMiddle(root.Node, s.Row)));
        }

        var reserved = !child.Node.HasContainerHeader ? 0 : GraphNode.ContainerHeaderHeight;

        return lines.Select(y => y + RowGap / 2 - reserved).DefaultIfEmpty(double.MinValue).Max();
    }

    private void AddConnection(GraphNode source, int row, GraphNode target, params GraphLine[] lines)
        => Scene.Connections.Add(new GraphConnection(source.Id,
                                                     row,
                                                     target.Id,
                                                     lines.Where(l => l.X1 != l.X2 || l.Y1 != l.Y2).ToList(),
                                                     source.Rows.ElementAtOrDefault(row).IsOutput,
                                                     IsCopy: source.Rows.ElementAtOrDefault(row).IsCopy));
}
