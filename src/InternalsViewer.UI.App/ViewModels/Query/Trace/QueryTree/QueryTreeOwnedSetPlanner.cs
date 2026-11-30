using System;
using System.Collections.Generic;
using System.Linq;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayoutNode;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeOwnedSetPlanner(QueryTreeLayoutTree tree, IReadOnlyList<QueryTreeLink> links)
{
    private const int MaximumOrderedSets = 7;

    private const double TreeCrossingWeight = 400;

    private const double LaneCrossingWeight = 400;

    private const double LinkCrossingWeight = 600;

    private QueryTreeLayoutTree Tree { get; } = tree;

    private IReadOnlyList<QueryTreeLink> Links { get; } = links;

    public void SetRightPlaced()
    {
        if (!Tree.IsLeftRight)
        {
            return;
        }

        foreach (var node in Tree.Nodes)
        {
            if (node.Hat is not null || node.GetBelow().Count == 0)
            {
                continue;
            }

            var side = GetSubtree(node.GetSide());

            var lastSideRow = node.GetSide().Select(c => c.Row).DefaultIfEmpty(-1).Max();

            foreach (var members in node.GetOwnedSets().Where(s => s[0].IsRight
                                                                   && s[0].Row > lastSideRow
                                                                   && s.TrueForAll(c => c.Children.Count == 0)))
            {
                var area = GetSubtree(members);

                var isRightBound = Links.Any(l => Tree.ById.TryGetValue(l.Source, out var source)
                                                  && area.Contains(source)
                                                  && Tree.ById.TryGetValue(l.Target, out var target)
                                                  && side.Contains(target));

                if (isRightBound)
                {
                    members.ForEach(c => c.IsRightPlaced = true);
                }
            }
        }
    }

    public bool Order()
    {
        if (!Tree.IsLeftRight)
        {
            return false;
        }

        var isChanged = false;

        foreach (var node in Tree.Nodes)
        {
            if (node.Hat is not null || node.GetBelow().Count == 0)
            {
                continue;
            }

            var sets = node.GetOwnedSets();

            if (sets.Count < 2)
            {
                continue;
            }

            var tops = sets.Select(s => GetLinkTop(GetSubtree(s), node)).ToList();

            var order = sets.Count <= MaximumOrderedSets
                ? GetCheapestOrder(node, sets, tops)
                : [.. Enumerable.Range(0, sets.Count).OrderBy(i => tops[i] is null).ThenBy(i => tops[i] ?? 0)];

            if (order.SequenceEqual(Enumerable.Range(0, sets.Count)))
            {
                continue;
            }

            node.OwnedOrder = [.. order.Select(i => sets[i][0].Row)];

            isChanged = true;
        }

        return isChanged;
    }

    private static List<int> GetCheapestOrder(QueryTreeLayoutNode node,
                                              List<List<QueryTreeLayoutNode>> sets,
                                              List<double?> tops)
    {
        List<int> best = [.. Enumerable.Range(0, sets.Count)];

        var lowest = GetOrderCost(node, sets, tops, best);

        foreach (var order in GetPermutations(sets.Count))
        {
            if (!IsInsideFirst(node, sets, order))
            {
                continue;
            }

            var cost = GetOrderCost(node, sets, tops, order);

            if (cost < lowest - Tolerance)
            {
                (best, lowest) = ([.. order], cost);
            }
        }

        return best;
    }

    private static double GetOrderCost(QueryTreeLayoutNode node,
                                       List<List<QueryTreeLayoutNode>> sets,
                                       List<double?> tops,
                                       IReadOnlyList<int> order)
    {
        var cost = 0d;

        var y = node.Node.Y + node.Node.Height;

        for (var upper = 0; upper < order.Count; upper++)
        {
            var above = sets[order[upper]];

            var top = y + RowGap + above[0].GetDropLift(false) + above[0].Above;

            cost += tops[order[upper]] is { } target ? Math.Abs(top - target) : 0;

            y += above.Sum(c => RowGap + c.GetDropLift(false) + c.Above + c.Height);

            for (var lower = upper + 1; lower < order.Count; lower++)
            {
                var below = sets[order[lower]];

                if (above[0].IsRight == below[0].IsRight && above[0].Row < below[0].Row)
                {
                    cost += TreeCrossingWeight;
                }

                if (tops[order[upper]] is not { } upperTop)
                {
                    continue;
                }

                cost += below[0].IsRight ? LaneCrossingWeight : 0;

                cost += tops[order[lower]] is { } lowerTop && upperTop > lowerTop ? LinkCrossingWeight : 0;
            }
        }

        return cost;
    }

    private static bool IsInsideFirst(QueryTreeLayoutNode node,
                                      List<List<QueryTreeLayoutNode>> sets,
                                      IReadOnlyList<int> order)
        => order.Select(i => node.IsInside(sets[i])).SkipWhile(i => i).All(i => !i);

    private static IEnumerable<int[]> GetPermutations(int count)
    {
        var order = Enumerable.Range(0, count).ToArray();

        var states = new int[count];

        yield return [.. order];

        for (var index = 1; index < count;)
        {
            if (states[index] < index)
            {
                var other = index % 2 == 0 ? 0 : states[index];

                (order[other], order[index]) = (order[index], order[other]);

                yield return [.. order];

                states[index]++;

                index = 1;
            }
            else
            {
                states[index] = 0;

                index++;
            }
        }
    }

    private double? GetLinkTop(HashSet<QueryTreeLayoutNode> area, QueryTreeLayoutNode owner)
    {
        double? top = null;

        foreach (var link in Links)
        {
            if (Tree.ById.TryGetValue(link.Source, out var source)
                && area.Contains(source)
                && Tree.ById.TryGetValue(link.Target, out var target)
                && target != owner
                && !area.Contains(target))
            {
                top = Math.Min(top ?? double.MaxValue, target.Node.Y);
            }
        }

        return top;
    }
}
