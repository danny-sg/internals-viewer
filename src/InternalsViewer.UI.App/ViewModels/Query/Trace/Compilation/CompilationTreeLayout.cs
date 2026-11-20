using System;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeLayout
{
    public const double BoxWidth = 190;

    public const double BoxHeight = 44;

    public const double Indent = 20;

    public const double RowGap = 8;

    public const double ColumnGap = 20;

    public const double LevelGap = 32;

    public const double Margin = 16;

    private CompilationTreeLayout(IReadOnlyList<CompilationTreeLayoutItem> items)
    {
        Items = items;

        Children = new List<int>[items.Count];

        Widths = new double[items.Count];

        Heights = new double[items.Count];

        var indexOfNode = new Dictionary<long, int>();

        for (var index = 0; index < items.Count; index++)
        {
            indexOfNode[items[index].Box.Node] = index;

            Children[index] = [];
        }

        for (var index = 0; index < items.Count; index++)
        {
            if (indexOfNode.TryGetValue(items[index].Parent, out var parent) && parent != index)
            {
                Children[parent].Add(index);
            }
            else
            {
                Roots.Add(index);
            }
        }
    }

    private IReadOnlyList<CompilationTreeLayoutItem> Items { get; }

    private List<int>[] Children { get; }

    private List<int> Roots { get; } = [];

    private double[] Widths { get; }

    private double[] Heights { get; }

    private List<CompilationTreeLine> Lines { get; } = [];

    public static CompilationTreeScene Build(IReadOnlyList<CompilationTreeLayoutItem> items, int focus = -1)
    {
        if (items.Count == 0)
        {
            return CompilationTreeScene.Empty;
        }

        var layout = new CompilationTreeLayout(items);

        var left = Margin;

        var height = 0d;

        foreach (var root in layout.Roots)
        {
            layout.Measure(root);

            layout.Place(root, left, Margin);

            left += layout.Widths[root] + ColumnGap;

            height = Math.Max(height, layout.Heights[root]);
        }

        return new CompilationTreeScene([.. items.Select(i => i.Box)],
                                        layout.Lines,
                                        BoxWidth,
                                        BoxHeight,
                                        left - ColumnGap + Margin,
                                        height + Margin * 2,
                                        focus);
    }

    private void Measure(int item)
    {
        var children = Children[item];

        if (children.Count == 0)
        {
            Widths[item] = BoxWidth;

            Heights[item] = BoxHeight;

            return;
        }

        foreach (var child in children)
        {
            Measure(child);
        }

        var leaves = children.Count(IsLeaf);

        var branches = children.Where(c => !IsLeaf(c)).ToList();

        var leafWidth = leaves > 0 ? Indent + BoxWidth : 0;

        var leafHeight = leaves > 0 ? leaves * (BoxHeight + RowGap) - RowGap : 0;

        var branchWidth = branches.Sum(b => Widths[b]) + Math.Max(0, branches.Count - 1) * ColumnGap;

        var rowWidth = leafWidth + branchWidth + (leaves > 0 && branches.Count > 0 ? ColumnGap : 0);

        Widths[item] = Math.Max(BoxWidth, rowWidth);

        Heights[item] = BoxHeight + LevelGap + Math.Max(leafHeight, branches.Count > 0 ? branches.Max(b => Heights[b]) : 0);
    }

    private void Place(int item, double left, double top)
    {
        var box = Items[item].Box;

        box.X = left;

        box.Y = top;

        var children = Children[item];

        if (children.Count == 0)
        {
            return;
        }

        var trunk = box.X + BoxWidth / 2;

        var bus = top + BoxHeight + LevelGap / 2;

        var rowTop = top + BoxHeight + LevelGap;

        var x = left;

        var ends = new List<double> { trunk };

        var leaves = children.Where(IsLeaf).ToList();

        if (leaves.Count > 0)
        {
            var spine = x + Indent / 2;

            ends.Add(spine);

            for (var index = 0; index < leaves.Count; index++)
            {
                var leaf = Items[leaves[index]].Box;

                leaf.X = x + Indent;

                leaf.Y = rowTop + index * (BoxHeight + RowGap);

                var middle = leaf.Y + BoxHeight / 2;

                var above = index == 0 ? bus : middle - BoxHeight - RowGap;

                Lines.Add(new CompilationTreeLine(spine, above, spine, middle, IsNew(leaves[index])));

                Lines.Add(new CompilationTreeLine(spine, middle, leaf.X, middle, IsNew(leaves[index])));
            }

            x += Indent + BoxWidth + ColumnGap;
        }

        foreach (var branch in children.Where(c => !IsLeaf(c)))
        {
            Place(branch, x, rowTop);

            var centre = Items[branch].Box.X + BoxWidth / 2;

            ends.Add(centre);

            Lines.Add(new CompilationTreeLine(centre, bus, centre, rowTop, IsNew(branch)));

            x += Widths[branch] + ColumnGap;
        }

        Lines.Add(new CompilationTreeLine(trunk, top + BoxHeight, trunk, bus, false));

        Lines.Add(new CompilationTreeLine(ends.Min(), bus, ends.Max(), bus, false));
    }

    private bool IsLeaf(int item) => Children[item].Count == 0 && !Items[item].Box.IsStage;

    private bool IsNew(int item) => Items[item].IsNewLink || Items[item].Box.IsNew;
}
