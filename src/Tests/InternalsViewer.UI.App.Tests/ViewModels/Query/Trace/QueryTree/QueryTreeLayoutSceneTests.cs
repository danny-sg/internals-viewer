using System.Text.Json;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeLayoutSceneTests
{
    private const string Folder = "ViewModels/Query/Trace/QueryTree/Test Data";

    private const double Tolerance = 0.5;

    public static TheoryData<string, TraceCompileDirection> Scenes
    {
        get
        {
            var scenes = new TheoryData<string, TraceCompileDirection>();

            foreach (var name in GetNames())
            {
                scenes.Add(name, TraceCompileDirection.TopDown);

                scenes.Add(name, TraceCompileDirection.LeftRight);
            }

            return scenes;
        }
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Lines_Never_Pass_Through_A_Node_They_Do_Not_Connect(string name, TraceCompileDirection direction)
    {
        var scene = Build(name, direction);

        var through = scene.Connections
                           .SelectMany(c => c.Lines.Where(l => scene.Nodes.Any(n => n.Id != c.Source
                                                                                    && n.Id != c.Target
                                                                                    && IsThrough(l, n))))
                           .Count();

        Assert.Equal(0, through);
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Hops_Mark_Crossings_But_Never_A_Junction(string name, TraceCompileDirection direction)
    {
        var scene = Build(name, direction);

        var ends = scene.Lines.SelectMany(l => new[] { (l.X1, l.Y1), (l.X2, l.Y2) }).ToList();

        Assert.DoesNotContain(scene.Hops,
                              h => ends.Exists(e => e.Item1 > h.Left && e.Item1 < h.Right && Math.Abs(e.Item2 - h.Y) < Tolerance));
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Each_Crossing_Has_A_Hop_Of_Its_Own(string name, TraceCompileDirection direction)
        => Assert.All(Build(name, direction).Hops, h => Assert.Equal(2 * QueryTreeHop.Radius, h.Right - h.Left, Tolerance));

    [Theory]
    [InlineData(TraceCompileDirection.TopDown, 2)]
    [InlineData(TraceCompileDirection.LeftRight, 3)]
    public void Hops_On_One_Line_Rarely_Come_Closer_Than_A_Radius(TraceCompileDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => CountTight(Build(n, direction).Hops)), 0, budget);

    [Theory]
    [InlineData(TraceCompileDirection.TopDown, 385)]
    [InlineData(TraceCompileDirection.LeftRight, 445)]
    public void Crossings_Across_The_Recorded_Scenes_Stay_Within_Their_Budget(TraceCompileDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => Build(n, direction).Hops.Length), 0, budget);

    private static int CountTight(QueryTreeHop[] hops)
        => hops.Zip(hops.Skip(1)).Count(p => Math.Abs(p.First.Y - p.Second.Y) < Tolerance
                                             && p.Second.Left - p.First.Right < QueryTreeHop.Radius - Tolerance);

    private static IEnumerable<string> GetNames()
        => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, Folder), "*.json")
                    .Select(Path.GetFileNameWithoutExtension)
                    .OfType<string>()
                    .Order();

    private static QueryTreeScene Build(string name, TraceCompileDirection direction)
    {
        var path = Path.Combine(AppContext.BaseDirectory, Folder, name + ".json");

        var recorded = JsonSerializer.Deserialize<RecordedScene>(File.ReadAllText(path)) ?? throw new InvalidDataException(path);

        var items = recorded.Items.Select(i => new QueryTreeLayoutItem(GetNode(i), i.Parent, false, i.Row)).ToList();

        var links = recorded.Links.Select(l => new QueryTreeLink(l.Source, l.Row, l.Target)).ToList();

        return QueryTreeLayout.Build(items, recorded.Focus, links, direction);
    }

    private static QueryTreeNode GetNode(RecordedItem item) => new()
    {
        Id = item.Node,
        Name = item.Name,
        Detail = item.Detail,
        IsStage = item.IsStage,
        Badges = [.. item.Badges.Select(b => new QueryTreeBadge(b, default))],
        Rows = [.. item.Rows.Select(r => new QueryTreeRow { Name = r.Name, Detail = r.Detail, Depth = r.Depth })]
    };

    private static bool IsThrough(QueryTreeLine line, QueryTreeNode node)
    {
        var (left, right) = (node.X + 1, node.X + node.Width - 1);

        var (top, bottom) = (node.Y + 1, node.Y + node.Height - 1);

        return Math.Abs(line.Y1 - line.Y2) < Tolerance
            ? line.Y1 > top && line.Y1 < bottom && Shares(line.X1, line.X2, left, right)
            : line.X1 > left && line.X1 < right && Shares(line.Y1, line.Y2, top, bottom);
    }

    private static bool Shares(double first, double second, double low, double high)
        => Math.Min(Math.Max(first, second), high) - Math.Max(Math.Min(first, second), low) > 0;

    private sealed record RecordedScene(int Focus, List<RecordedItem> Items, List<RecordedLink> Links);

    private sealed record RecordedItem(long Node,
                                       long Parent,
                                       int Row,
                                       string Name,
                                       string Detail,
                                       bool IsStage,
                                       List<string> Badges,
                                       List<RecordedRow> Rows);

    private sealed record RecordedRow(string Name, string Detail, int Depth);

    private sealed record RecordedLink(long Source, int Row, long Target);
}
