using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLayoutNode(QueryTreeLayoutTree tree, QueryTreeLayoutItem item)
{
    private const double LevelGap = 40;

    private const double ContainerSideGap = 4 * LinkGap;

    public QueryTreeNode Node { get; } = item.Node;

    public int Row { get; } = item.Row;

    public bool IsOwned { get; } = item.IsOwned;

    public bool IsRight { get; } = item.IsRight;

    public QueryTreeBoxPosition BoxPosition { get; } = item.BoxPosition;

    public bool IsShared { get; set; }

    public bool IsRightRow { get; set; }

    public bool IsOnRight => IsRight || IsRightRow || (IsShared && Row >= 0);

    public bool HasOutsideRight
        => Container is not null && GetSide().Exists(c => c is { BoxPosition: QueryTreeBoxPosition.Right, Container: null });

    public QueryTreePlacement Placement { get; set; }

    public List<int>? OwnedOrder { get; set; }

    public List<QueryTreeLayoutNode> Children { get; } = [];

    public long? Container => Node.Container ?? Node.Panel;

    public double OutputTop => Node.Operator is not null ? QueryTreeNode.OperatorHeight : 0;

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

    private QueryTreeLayoutTree Tree { get; } = tree;

    public static HashSet<QueryTreeLayoutNode> GetSubtree(IEnumerable<QueryTreeLayoutNode> roots)
    {
        var subtree = new HashSet<QueryTreeLayoutNode>();

        foreach (var root in roots)
        {
            root.AddSubtree(subtree);
        }

        return subtree;
    }

    public static List<List<QueryTreeLayoutNode>> GetRowSets(List<QueryTreeLayoutNode> side)
        => [.. side.GroupBy(c => c.Row).Select(g => g.ToList())];

    public static bool IsFromBottom(List<QueryTreeLayoutNode> members)
        => !members[0].IsOnRight && members[0].Row < 0;

    public static double GetLevelGap(List<QueryTreeLayoutNode> below) => LevelGap + below.Max(c => c.Above);

    public static double GetRowWidth(List<QueryTreeLayoutNode> below)
        => below.Sum(c => c.Before + c.Width) + (below.Count - 1) * ColumnGap;

    public static double GetBranchGap(long? upper, long? lower) => GetEdges(upper, lower) * (PanelPadding + ContainerMargin - RowGap / 2);

    public List<QueryTreeLayoutNode> GetBelow() => [.. Children.Where(c => c.Placement == QueryTreePlacement.Below)];

    public List<QueryTreeLayoutNode> GetSide() => [.. Children.Where(c => c.Placement == QueryTreePlacement.Side).OrderBy(c => c.Row)];

    public List<QueryTreeLayoutNode> GetLeftSide()
        => [.. Children.Where(c => c.Placement == QueryTreePlacement.Left).OrderBy(c => c.Row)];

    public List<QueryTreeLayoutNode> GetNear() => [.. Children.Where(c => c.Placement == QueryTreePlacement.Near).OrderBy(c => c.Row)];

    public List<QueryTreeLayoutNode> GetOutputs() => [.. Children.Where(c => c.Placement == QueryTreePlacement.Output)];

    public List<QueryTreeLayoutNode> GetCorners() => [.. Children.Where(c => c.Placement == QueryTreePlacement.Corner)];

    public List<QueryTreeLayoutNode> GetSplit()
        => [.. Children.Where(c => c.Placement == QueryTreePlacement.Split).OrderBy(c => c.Row)];

    public List<List<QueryTreeLayoutNode>> GetOwnedSets()
    {
        var sets = GetBelow().GroupBy(c => c.Row).OrderByDescending(g => g.Key).Select(g => g.ToList()).ToList();

        List<List<QueryTreeLayoutNode>> ordered = OwnedOrder is { } order
            ? [.. sets.OrderBy(s => order.IndexOf(s[0].Row))]
            : sets;

        return [.. ordered.OrderBy(GetSetRank)];
    }

    public List<QueryTreeLayoutNode> GetOutside(List<List<QueryTreeLayoutNode>> sets)
        => [.. sets.Where(s => !IsInside(s)).SelectMany(s => s)];

    public bool IsInside(List<QueryTreeLayoutNode> members)
        => Container is { } container && members[0].Container == container;

    public int GetSetRank(List<QueryTreeLayoutNode> members)
        => IsInside(members) ? 0 : members[0].Node.Panel is not null ? 2 : 1;

    public double GetOwnedLaneOffset(List<List<QueryTreeLayoutNode>> sets, int index)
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

                offset = Math.Max(offset, sets[i][0].Row < Node.Rows.Count - 1 ? QueryTreeRouter.ArrowLead : 0);
            }
        }

        return offset + (Container is not null && !IsInside(sets[index]) ? PanelPadding : 0);
    }

    public bool IsPassedByLane(List<List<QueryTreeLayoutNode>> sets, QueryTreeLayoutNode child)
        => Enumerable.Range(0, sets.Count).Any(i => sets[i][0].IsOnRight && GetPassed(sets, i).Contains(child));

    public double GetLaneSpace(List<List<QueryTreeLayoutNode>> sets, bool isRight)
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

    public double GetInsideLeft(QueryTreeLayoutNode child)
        => NodeOffset + GetOwnedLeft(child, child.IsOnRight);

    public double GetOwnedLeft(QueryTreeLayoutNode child, bool isRight)
        => (isRight ? Math.Max(OwnedIndent, Node.Width - OwnedIndent - child.Width) : OwnedIndent) + child.Before;

    public List<double> GetSideTops(List<QueryTreeLayoutNode> side)
    {
        var tops = new List<double>();

        var bottom = double.MinValue;

        QueryTreeLayoutNode? previous = null;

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

    public double GetSideGap(List<QueryTreeLayoutNode> side)
    {
        var lanes = GetRowSets(side).Count;

        var laneSpace = lanes > 0 ? GetFirstLane() + (lanes - 1) * LinkGap : 0;

        var isOtherContainer = side.Exists(c => c.Container is { } other && other != Container);

        var containerGap = isOtherContainer ? ContainerSideGap : 0;

        return ColumnGap + laneSpace + containerGap;
    }

    public double GetSideColumn(List<QueryTreeLayoutNode> side) => GetSplitRight() + GetSideGap(side) + side.Max(c => c.Before);

    public double GetSideWidth(List<QueryTreeLayoutNode> side) => GetSideColumn(side) + side.Max(c => c.Width);

    public double GetSplitColumn(List<QueryTreeLayoutNode> split)
        => GetSplitLeft() + 2 * PanelPadding + (IsRaised(split) ? GetFirstLane() : 0);

    public static bool IsRaised(List<QueryTreeLayoutNode> split) => !IsFolded(split[0].Node);

    public double GetRightWidth()
        => GetSide() is { Count: > 0 } side ? GetSideWidth(side) : GetSplitRight();

    private double GetSplitLeft() => Container == Node.Id ? ContainedWidth : MainWidth;

    private double GetSplitRight() => GetSplit() is { Count: > 0 } split ? GetSplitColumn(split) + split.Max(c => c.Width) : MainWidth;

    public double GetNearColumn(List<QueryTreeLayoutNode> near)
        => NodeOffset + Node.Width + GetLaneSpace(GetOwnedSets(), true) + GetSideGap(near) + near.Max(c => c.Before);

    public QueryTreeLayoutNode? GetRaisedContainer(QueryTreeLayoutNode side)
        => Tree.IsLeftRight && side.Container is { } own && own == side.Node.Id && Container is { } container && container != own
            ? Tree.ById.GetValueOrDefault(container)
            : null;

    private static int GetEdges(long? upper, long? lower)
        => upper is not null && upper == lower ? 0 : (upper is null ? 0 : 1) + (lower is null ? 0 : 1);

    private static double GetStackGap(long? upper, long? lower)
        => GetEdges(upper, lower) is > 0 and var edges ? Math.Max(0, edges * PanelPadding + ContainerMargin - RowGap) : 0;

    private static IEnumerable<QueryTreeLayoutNode> GetPassed(List<List<QueryTreeLayoutNode>> sets, int index)
        => sets.Take(index + 1).SelectMany(s => s).Where(c => c != sets[index][^1] || c.Node.Operator is not null);

    private double GetPassedRight(List<List<QueryTreeLayoutNode>> sets, int index)
        => GetPassed(sets, index).Select(c => GetOwnedLeft(c, c.IsOnRight) + GetPassedWidth(c)).DefaultIfEmpty(0).Max();

    private static double GetPassedWidth(QueryTreeLayoutNode child)
        => child.HasOutsideRight ? child.Inset + child.ContainedWidth : child.Width;

    private void AddSubtree(HashSet<QueryTreeLayoutNode> subtree)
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
