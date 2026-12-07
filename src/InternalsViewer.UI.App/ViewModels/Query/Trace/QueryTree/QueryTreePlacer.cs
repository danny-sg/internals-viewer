using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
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

        var side = node.GetSide();

        if (side.Count > 0)
        {
            PlaceSide(node, side, left + node.MainWidth + node.GetSideGap(side) + side.Max(c => c.Before) + node.SideShift);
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

            var isNew = members.All(m => m.IsNew);

            var stub = new QueryTreeLine(isBottom ? lane : edge, fromY, lane, fromY, isNew);

            double GetLeft(QueryTreeLayoutNode child)
                => isRight
                    ? Math.Max(owner.X + OwnedIndent, owner.X + owner.Width - OwnedIndent - child.Width) + child.Before
                    : owner.X + OwnedIndent + child.Before;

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
                    insideY += RowGap + child.GetDropLift(true) + child.Above;

                    Place(child, GetLeft(child), insideY);

                    insideY += child.Height;
                }
                else
                {
                    var start = y;

                    y += RowGap + child.GetDropLift(false) + child.Above + GetBranchGap(upper, child.Container) - child.Rise;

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

                    var entry = new QueryTreeLine(lane, titleY, lane < target.X ? target.X : target.X + target.Width, titleY, child.IsNew);

                    Scene.Lines.Add(entry);

                    AddConnection(owner, row, target, stub, new QueryTreeLine(lane, fromY, lane, titleY, child.IsNew), entry);

                    bottom = titleY;

                    continue;
                }

                if (!isBottom
                    && child == members[^1]
                    && lane > target.X + OwnedIndent
                    && lane < target.X + target.Width - OwnedIndent)
                {
                    AddConnection(owner, row, target, stub, new QueryTreeLine(lane, fromY, lane, target.Y, child.IsNew));

                    bottom = target.Y;

                    continue;
                }

                var aboveY = target.Y - (child.IsEntering(isInside) ? PanelPadding + ContainerMargin : Tree.EndLead);

                var centre = target.X + target.Width / 2;

                var isUnder = centre > owner.X && centre < owner.X + owner.Width;

                if (isBottom && (isInside || target.IsOutside) && index == 0 && members.Count == 1 && isUnder)
                {
                    var straight = new QueryTreeLine(centre, fromY, centre, target.Y, child.IsNew);

                    Scene.Lines.Add(straight);

                    AddConnection(owner, row, target, straight);

                    isStraight = true;

                    continue;
                }

                var branch = new QueryTreeLine(lane, aboveY, centre, aboveY, child.IsNew);

                var drop = new QueryTreeLine(centre, aboveY, centre, target.Y, child.IsNew);

                Scene.Lines.Add(branch);

                Scene.Lines.Add(drop);

                AddConnection(owner, row, target, stub, new QueryTreeLine(lane, fromY, lane, aboveY, child.IsNew), branch, drop);

                bottom = aboveY;
            }

            if (!isStraight)
            {
                Scene.Lines.Add(new QueryTreeLine(lane, fromY, lane, bottom, isNew));
            }
        }
    }

    private void PlaceBelow(QueryTreeNode parent, List<QueryTreeLayoutNode> below, double rowLeft)
    {
        var trunk = parent.X + parent.Width / 2;

        var gap = GetLevelGap(below);

        var bus = parent.Y + parent.Height + gap / 2;

        var rowTop = parent.Y + parent.Height + gap;

        var stem = new QueryTreeLine(trunk, parent.Y + parent.Height, trunk, bus, false);

        var ends = new List<double> { trunk };

        var x = rowLeft;

        foreach (var child in below)
        {
            x += child.Before;

            Place(child, x, rowTop);

            var target = child.Node;

            var centre = target.X + target.Width / 2;

            ends.Add(centre);

            var drop = new QueryTreeLine(centre, bus, centre, rowTop, child.IsNew);

            Scene.Lines.Add(drop);

            AddConnection(parent, -1, target, stem, new QueryTreeLine(trunk, bus, centre, bus, false), drop);

            x += child.Width + ColumnGap;
        }

        Scene.Lines.Add(stem);

        Scene.Lines.Add(new QueryTreeLine(ends.Min(), bus, ends.Max(), bus, false));
    }

    private void PlaceSide(QueryTreeLayoutNode node, List<QueryTreeLayoutNode> side, double column)
    {
        var parent = node.Node;

        var tops = node.GetSideTops(side);

        tops[0] = GetRaisedTop(node, side[0], column, parent.Y + tops[0]) - parent.Y;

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

            var isNew = members.All(m => m.IsNew);

            if (members is [var only] && Math.Abs(only.Node.Y + GetTitleMiddle(only.Node) - fromY) <= Tolerance)
            {
                var straight = new QueryTreeLine(parent.X + parent.Width, fromY, only.Node.X, fromY, isNew);

                Scene.Lines.Add(straight);

                AddConnection(parent, row, only.Node, straight);

                continue;
            }

            var stub = new QueryTreeLine(parent.X + parent.Width, fromY, lane, fromY, isNew);

            var top = Math.Min(fromY, members.Min(m => m.Node.Y + GetTitleMiddle(m.Node)));

            var bottom = Math.Max(fromY, members.Max(m => m.Node.Y + GetTitleMiddle(m.Node)));

            Scene.Lines.Add(stub);

            if (bottom - top > Tolerance)
            {
                var trunk = new QueryTreeLine(lane, top, lane, bottom, isNew);

                Scene.Lines.Add(trunk);
            }

            foreach (var member in members)
            {
                var target = member.Node;

                var toY = target.Y + GetTitleMiddle(target);

                var branch = new QueryTreeLine(lane, toY, target.X, toY, member.IsNew);

                Scene.Lines.Add(branch);

                AddConnection(parent, row, target, stub, new QueryTreeLine(lane, fromY, lane, toY, isNew), branch);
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

        var raised = box.Y + ContainerStagger + child.Above;

        if (column < box.X + box.Width + ColumnGap && column + child.Width > box.X - ColumnGap)
        {
            raised = Math.Max(raised, box.Y + box.Height + RowGap + child.Above);
        }

        return Math.Min(top, raised);
    }

    private void AddConnection(QueryTreeNode source, int row, QueryTreeNode target, params QueryTreeLine[] lines)
        => Scene.Connections.Add(new QueryTreeConnection(source.Id,
                                                         row,
                                                         target.Id,
                                                         lines.Where(l => l.X1 != l.X2 || l.Y1 != l.Y2).ToList(),
                                                         source.Rows.ElementAtOrDefault(row)?.IsOutput == true,
                                                         HasArrow: target.IsOutside));
}
