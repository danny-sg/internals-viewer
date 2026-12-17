using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using InternalsViewer.UI.Graph.Layout.Enums;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;
using static InternalsViewer.UI.Graph.Layout.GraphLayout;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed class GraphLayoutNode(GraphLayoutTree tree, GraphItem item)
{
    private const double LevelGap = 40;

    private const double ContainerSideGap = 4 * LinkGap;

    public GraphNode Node { get; } = item.Node;

    public int Row { get; set; } = item.Row;

    public bool IsOwned { get; } = item.IsOwned;

    public bool IsRight { get; } = item.IsRight;

    public GraphBoxPosition BoxPosition { get; } = item.BoxPosition;

    public bool IsShared { get; set; }

    public bool IsRightRow { get; set; }

    public GraphLink? DroppedLink { get; set; }

    public bool IsDropped => DroppedLink is not null;

    public bool IsOnRight => IsRight || IsRightRow || (IsShared && Row >= 0);

    public bool HasOutsideRight => Container is not null && HasOutsideRightSide();

    public GraphPlacement Placement { get; set; }

    public List<int>? OwnedOrder { get; set; }

    public List<GraphLayoutNode> Children { get; } = [];

    public long? Container => Node.Container ?? Node.Panel;

    public double OutputTop => Node.HasContainerHeader ? GraphNode.ContainerHeaderHeight : 0;

    public double Above { get; set; }

    public double Before { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }

    public double MainWidth { get; set; }

    public double MainHeight { get; set; }

    public double ContainedWidth { get; set; }

    public double OwnedWidth { get; set; }

    public double OwnedHeight { get; set; }

    public double OwnedTop { get; set; }

    public double NodeOffset { get; set; }

    public double Inset { get; set; }

    public double SideShift { get; set; }

    public double OutsideGap { get; set; }

    public double Rise { get; set; }

    public double CornerLeft { get; set; }

    public double CornerTop { get; set; }

    public long? BottomContainer { get; set; }

    private GraphLayoutTree Tree { get; } = tree;

    public static HashSet<GraphLayoutNode> GetSubtree(IEnumerable<GraphLayoutNode> roots)
    {
        var subtree = new HashSet<GraphLayoutNode>();

        foreach (var root in roots)
        {
            root.AddSubtree(subtree);
        }

        return subtree;
    }

    public static List<List<GraphLayoutNode>> GetRowSets(List<GraphLayoutNode> side)
    {
        var sets = new List<List<GraphLayoutNode>>();

        foreach (var child in side)
        {
            AddToRowSet(sets, child);
        }

        return sets;
    }

    public static bool IsFromBottom(List<GraphLayoutNode> members)
        => !members[0].IsOnRight && members[0].Row < 0;

    public static double GetLevelGap(List<GraphLayoutNode> below) => LevelGap + below.Max(c => c.Above);

    public static double GetRowWidth(List<GraphLayoutNode> below)
        => below.Sum(c => c.Before + c.Width) + (below.Count - 1) * ColumnGap;

    public static double GetBranchGap(long? upper, long? lower) => GetEdges(upper, lower) * (PanelPadding + ContainerMargin - RowGap / 2);

    public List<GraphLayoutNode> GetBelow() => GetPlaced(GraphPlacement.Below, false);

    public List<GraphLayoutNode> GetSide() => GetPlaced(GraphPlacement.Side, true);

    public List<GraphLayoutNode> GetLeftSide() => GetPlaced(GraphPlacement.Left, true);

    public List<GraphLayoutNode> GetNear() => GetPlaced(GraphPlacement.Near, true);

    public List<GraphLayoutNode> GetOutputs() => GetPlaced(GraphPlacement.Output, false);

    public List<GraphLayoutNode> GetCorners() => GetPlaced(GraphPlacement.Corner, false);

    public List<GraphLayoutNode> GetSplit() => GetPlaced(GraphPlacement.Split, true);

    public List<List<GraphLayoutNode>> GetOwnedSets()
    {
        var sets = new List<List<GraphLayoutNode>>();

        foreach (var child in Children)
        {
            if (child.Placement == GraphPlacement.Below)
            {
                AddToRowSet(sets, child);
            }
        }

        SortSets(sets, s => -s[0].Row);

        if (OwnedOrder is { } order)
        {
            SortSets(sets, s => order.IndexOf(s[0].Row));
        }

        SortSets(sets, GetSetRank);

        return sets;
    }

    public List<GraphLayoutNode> GetOutside(List<List<GraphLayoutNode>> sets)
        => [.. sets.Where(s => !IsInside(s)).SelectMany(s => s)];

    public bool IsInside(List<GraphLayoutNode> members)
        => Container is { } container && members[0].Container == container;

    public int GetSetRank(List<GraphLayoutNode> members)
        => IsInside(members) ? 0 : members[0].Node.Panel is not null ? 2 : 1;

    public double GetOwnedLaneOffset(List<List<GraphLayoutNode>> sets, int index)
    {
        var isRight = sets[index][0].IsOnRight;

        var offset = 0d;

        for (var i = 0; i <= index; i++)
        {
            if (IsFromBottom(sets[i]) || sets[i][0].IsOnRight != isRight)
            {
                continue;
            }

            offset += OwnedLaneGap;

            if (isRight)
            {
                offset = Math.Max(offset, GetPassedRight(sets, i) - Node.Width + OwnedLaneGap);

                offset = Math.Max(offset, sets[i][0].Row < Node.Rows.Count - 1 ? GraphRouter.ArrowLead : 0);
            }
        }

        return offset + (Container is not null && !IsInside(sets[index]) ? PanelPadding : 0);
    }

    public bool IsPassedByLane(List<List<GraphLayoutNode>> sets, GraphLayoutNode child)
    {
        for (var index = 0; index < sets.Count; index++)
        {
            if (sets[index][0].IsOnRight && IsPassed(sets, index, child))
            {
                return true;
            }
        }

        return false;
    }

    public double GetLaneSpace(List<List<GraphLayoutNode>> sets, bool isRight)
        => sets.FindLastIndex(s => !IsFromBottom(s) && s[0].IsOnRight == isRight) is >= 0 and var last
            ? GetOwnedLaneOffset(sets, last)
            : 0;

    public bool IsEntering(bool isInside) 
        => !isInside && Container is not null;

    public double GetDropLift(bool isInside) 
        => IsEntering(isInside) ? 0 : Tree.EndLead - RowGap / 2;

    public double GetDrop(bool isInside) => RowGap + GetDropLift(isInside) + Above;

    public double GetFirstLane() 
        => Math.Max(LinkGap, Tree.EndLead);

    public double GetInsideLeft(GraphLayoutNode child)
        => NodeOffset + GetOwnedLeft(child, child.IsOnRight);

    public double GetOwnedLeft(GraphLayoutNode child, bool isRight)
        => (isRight ? Math.Max(OwnedIndent, Node.Width - OwnedIndent - child.Width) : OwnedIndent) + child.Before;

    public List<double> GetSideTops(List<GraphLayoutNode> side)
    {
        var tops = new List<double>();

        var bottom = double.MinValue;

        GraphLayoutNode? previous = null;

        foreach (var child in side)
        {
            var gap = previous is not null ? GetStackGap(previous.BottomContainer, child.Container) : 0;

            var middle = GetRowMiddle(Node, child.Row);

            var top = Math.Max(Math.Max(0, middle - GetTitleMiddle(child.Node)), bottom + RowGap + child.Above + gap);

            tops.Add(top);

            bottom = top + child.Height;

            previous = child;
        }

        return tops;
    }

    public double GetSideGap(List<GraphLayoutNode> side)
    {
        var lanes = GetRowSets(side).Count;

        var laneSpace = lanes > 0 ? GetFirstLane() + (lanes - 1) * LinkGap : 0;

        var isOtherContainer = side.Exists(c => c.Container is { } other && other != Container);

        var containerGap = isOtherContainer ? ContainerSideGap : 0;

        return ColumnGap + laneSpace + containerGap;
    }

    public double GetSideColumn(List<GraphLayoutNode> side) => GetSplitRight() + GetSideGap(side) + side.Max(c => c.Before);

    public double GetSideWidth(List<GraphLayoutNode> side) => GetSideColumn(side) + side.Max(c => c.Width);

    public double GetSplitColumn(List<GraphLayoutNode> split)
        => GetSplitLeft() + 2 * PanelPadding + (IsRaised(split) ? GetFirstLane() : 0);

    public static bool IsRaised(List<GraphLayoutNode> split) => !IsFolded(split[0].Node);

    public double GetRightWidth()
        => GetSide() is { Count: > 0 } side ? GetSideWidth(side) : GetSplitRight();

    private double GetSplitLeft() => Container == Node.Id ? ContainedWidth : MainWidth;

    private double GetSplitRight() => GetSplit() is { Count: > 0 } split ? GetSplitColumn(split) + split.Max(c => c.Width) : MainWidth;

    public double GetNearColumn(List<GraphLayoutNode> near)
        => NodeOffset + Node.Width + GetLaneSpace(GetOwnedSets(), true) + GetSideGap(near) + near.Max(c => c.Before);

    public GraphLayoutNode? GetRaisedContainer(GraphLayoutNode side)
        => Tree.IsLeftRight && side.Container is { } own && own == side.Node.Id && Container is { } container && container != own
            ? Tree.ById.GetValueOrDefault(container)
            : null;

    private static int GetEdges(long? upper, long? lower)
        => upper is not null && upper == lower ? 0 : (upper is null ? 0 : 1) + (lower is null ? 0 : 1);

    private static double GetStackGap(long? upper, long? lower)
        => GetEdges(upper, lower) is > 0 and var edges ? Math.Max(0, edges * PanelPadding + ContainerMargin - RowGap) : 0;

    private static bool IsPassed(List<List<GraphLayoutNode>> sets, int index, GraphLayoutNode child)
    {
        var last = sets[index][^1];

        for (var set = 0; set <= index && set < sets.Count; set++)
        {
            foreach (var member in sets[set])
            {
                if (member == child && (member != last || member.Node.HasContainerHeader))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private double GetPassedRight(List<List<GraphLayoutNode>> sets, int index)
    {
        var last = sets[index][^1];

        var right = 0d;

        var isFound = false;

        for (var set = 0; set <= index && set < sets.Count; set++)
        {
            foreach (var member in sets[set])
            {
                if (member == last && !member.Node.HasContainerHeader)
                {
                    continue;
                }

                var value = GetOwnedLeft(member, member.IsOnRight) + GetPassedWidth(member);

                if (!isFound || value > right)
                {
                    right = value;
                }

                isFound = true;
            }
        }

        return right;
    }

    private static void AddToRowSet(List<List<GraphLayoutNode>> sets, GraphLayoutNode child)
    {
        foreach (var set in sets)
        {
            if (set[0].Row == child.Row && set[0].IsDropped == child.IsDropped)
            {
                set.Add(child);

                return;
            }
        }

        sets.Add([child]);
    }

    private static void SortSets(List<List<GraphLayoutNode>> sets, Func<List<GraphLayoutNode>, int> getKey)
    {
        for (var index = 1; index < sets.Count; index++)
        {
            var set = sets[index];

            var key = getKey(set);

            var position = index;

            while (position > 0 && getKey(sets[position - 1]) > key)
            {
                sets[position] = sets[position - 1];

                position--;
            }

            sets[position] = set;
        }
    }

    private List<GraphLayoutNode> GetPlaced(GraphPlacement placement, bool isByRow)
    {
        var count = 0;

        foreach (var child in Children)
        {
            if (child.Placement == placement)
            {
                count++;
            }
        }

        var placed = new List<GraphLayoutNode>(count);

        foreach (var child in Children)
        {
            if (child.Placement != placement)
            {
                continue;
            }

            var position = placed.Count;

            while (isByRow && position > 0 && placed[position - 1].Row > child.Row)
            {
                position--;
            }

            placed.Insert(position, child);
        }

        return placed;
    }

    private bool HasOutsideRightSide()
    {
        foreach (var child in Children)
        {
            if (child is { Placement: GraphPlacement.Side, BoxPosition: GraphBoxPosition.Right, Container: null })
            {
                return true;
            }
        }

        return false;
    }

    private static double GetPassedWidth(GraphLayoutNode child)
        => child.HasOutsideRight ? child.Inset + child.ContainedWidth : child.Width;

    private void AddSubtree(HashSet<GraphLayoutNode> subtree)
    {
        if (subtree.Add(this))
        {
            foreach (var child in Children)
            {
                child.AddSubtree(subtree);
            }
        }
    }
}
