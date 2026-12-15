using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Tests.Layout;

public class GraphLayoutSceneTests
{
    private const string Folder = "Layout/Test Data";

    private const double Tolerance = 0.5;

    private const double EndLead = GraphLayout.RowGap / 2;

    private const double SideClearance = EndLead + GraphHop.Lead;

    public static TheoryData<string, GraphDirection> Scenes
    {
        get
        {
            var scenes = new TheoryData<string, GraphDirection>();

            foreach (var name in GetNames())
            {
                scenes.Add(name, GraphDirection.TopDown);

                scenes.Add(name, GraphDirection.LeftRight);
            }

            return scenes;
        }
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Lines_Never_Pass_Through_A_Node_They_Do_Not_Connect(string name, GraphDirection direction)
    {
        var scene = Build(name, direction);

        var connections = scene.Connections.Select(c => (c.Source, c.Row, c.Target)).ToHashSet();

        Assert.Empty(ReadLinks(name).Except(connections));

        var through = scene.Connections
                           .SelectMany(c => c.Lines.Where(l => scene.Nodes.Any(n => n.Id != c.Source
                                                                                    && n.Id != c.Target
                                                                                    && IsThrough(l, n))))
                           .Count();

        Assert.Equal(0, through);
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Hops_Mark_Crossings_But_Never_A_Junction(string name, GraphDirection direction)
    {
        var scene = Build(name, direction);

        var ends = scene.Lines.SelectMany(l => new[] { (l.X1, l.Y1), (l.X2, l.Y2) }).ToList();

        Assert.DoesNotContain(scene.Hops,
                              h => ends.Exists(e => e.Item1 > h.Left && e.Item1 < h.Right && Math.Abs(e.Item2 - h.Y) < Tolerance));
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Each_Crossing_Has_A_Hop_Of_Its_Own_Unless_It_Is_In_A_Run(string name, GraphDirection direction)
        => Assert.All(Build(name, direction).Hops,
                      h => Assert.True(h.IsStep || Math.Abs(h.Right - h.Left - 2 * GraphHop.Radius) < Tolerance));

    [Theory]
    [MemberData(nameof(Scenes))]
    public void A_Hop_Never_Starts_Within_The_End_Lead_Of_A_Line_At_The_Side_Of_A_Node(string name, GraphDirection direction)
    {
        var scene = Build(name, direction);

        var ends = scene.Connections.SelectMany(c => GetSideEnds(scene, c)).Distinct().ToList();

        Assert.DoesNotContain(scene.Hops,
                              h => ends.Exists(e => Math.Abs(e.Y - h.Y) < Tolerance
                                                    && (e.Direction > 0 ? h.Left - e.X : e.X - h.Right) is > -Tolerance
                                                                                                         and < EndLead - Tolerance));
    }

    [Theory]
    [InlineData(GraphDirection.TopDown, 2)]
    [InlineData(GraphDirection.LeftRight, 3)]
    public void Links_Rarely_Pass_A_Node_They_Do_Not_Connect_Within_The_Side_Clearance(GraphDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => CountBeside(Build(n, direction), ReadLinks(n))), 0, budget);

    [Theory]
    [InlineData(GraphDirection.TopDown, 2)]
    [InlineData(GraphDirection.LeftRight, 3)]
    public void Hops_On_One_Line_Rarely_Come_Closer_Than_A_Radius(GraphDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => CountTight(Build(n, direction).Hops)), 0, budget);

    [Theory]
    [InlineData(GraphDirection.TopDown, 365)]
    [InlineData(GraphDirection.LeftRight, 445)]
    public void Crossings_Across_The_Recorded_Scenes_Stay_Within_Their_Budget(GraphDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => Build(n, direction).Hops.Sum(h => h.CrossingCount)), 0, budget);

    [Theory]
    [InlineData(GraphDirection.TopDown, 373)]
    [InlineData(GraphDirection.LeftRight, 205)]
    public void Steps_In_Links_Across_The_Recorded_Scenes_Stay_Within_Their_Budget(GraphDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => CountSteps(Build(n, direction), ReadLinks(n))), 0, budget);

    [Theory]
    [InlineData(GraphDirection.TopDown, 49_500)]
    [InlineData(GraphDirection.LeftRight, 55_000)]
    public void Detours_In_Links_Across_The_Recorded_Scenes_Stay_Within_Their_Budget(GraphDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => GetDetour(Build(n, direction), ReadLinks(n))), 0, budget);

    [Theory]
    [InlineData(GraphDirection.TopDown, 1)]
    [InlineData(GraphDirection.LeftRight, 0)]
    public void Different_Routes_Rarely_Run_Closer_Together_Than_A_Lane(GraphDirection direction, int budget)
        => Assert.InRange(GetNames().Sum(n => CountClose(Build(n, direction), ReadLinks(n))), 0, budget);

    private static int CountTight(GraphHop[] hops)
        => hops.Zip(hops.Skip(1)).Count(p => Math.Abs(p.First.Y - p.Second.Y) < Tolerance
                                             && p.Second.Left - p.First.Right < GraphHop.Radius - Tolerance);

    [Theory]
    [MemberData(nameof(Scenes))]
    public void A_Link_Never_Stops_Short_Of_Another_Link_Closer_Than_A_Lane(string name, GraphDirection direction)
    {
        var links = ReadLinks(name);

        var lines = Build(name, direction).Connections
                                          .Where(c => links.Contains((c.Source, c.Row, c.Target)))
                                          .SelectMany(c => c.Lines.Where(l => GetLength(l) > Tolerance)
                                                                  .Select(l => (Line: l, Connection: c)))
                                          .ToList();

        var stopping = lines.SelectMany((a, index) => lines.Skip(index + 1).Select(b => (A: a, B: b)))
                            .Count(p => !ReferenceEquals(p.A.Connection, p.B.Connection)
                                        && !p.A.Connection.IsSameTarget(p.B.Connection)
                                        && !IsDrawnBy(p.A.Line, p.B.Connection)
                                        && !IsDrawnBy(p.B.Line, p.A.Connection)
                                        && IsStoppingShort(p.A.Line, p.B.Line));

        Assert.Equal(0, stopping);
    }

    private static int CountClose(GraphScene scene, HashSet<(long Source, int Row, long Target)> links)
    {
        var lines = scene.Connections.SelectMany(c => c.Lines.Where(l => GetLength(l) > Tolerance).Select(l => (Line: l, Connection: c)))
                                     .ToList();

        bool IsLink(GraphConnection connection) => links.Contains((connection.Source, connection.Row, connection.Target));

        bool IsSameRoute(GraphConnection first, GraphConnection second)
            => ReferenceEquals(first, second)
               || first.IsSameTarget(second)
               || (first.Source == second.Source && first.Row == second.Row && !IsLink(first) && !IsLink(second));

        return lines.SelectMany((a, index) => lines.Skip(index + 1).Select(b => (A: a, B: b)))
                    .Count(p => !IsSameRoute(p.A.Connection, p.B.Connection) && IsClose(p.A.Line, p.B.Line));
    }

    private static bool IsClose(GraphLine first, GraphLine second)
    {
        var isHorizontal = IsHorizontal(first);

        if (isHorizontal != IsHorizontal(second))
        {
            return false;
        }

        var distance = isHorizontal ? Math.Abs(first.Y1 - second.Y1) : Math.Abs(first.X1 - second.X1);

        var (low, high) = isHorizontal ? GetSpan(first.X1, first.X2) : GetSpan(first.Y1, first.Y2);

        var (start, end) = isHorizontal ? GetSpan(second.X1, second.X2) : GetSpan(second.Y1, second.Y2);

        var shared = Math.Min(high, end) - Math.Max(low, start);

        return distance > Tolerance && distance < GraphLayout.LinkGap - Tolerance && shared > GraphLayout.LinkGap;
    }

    private static bool IsStoppingShort(GraphLine first, GraphLine second)
    {
        var isHorizontal = IsHorizontal(first);

        if (isHorizontal != IsHorizontal(second))
        {
            return false;
        }

        var distance = isHorizontal ? Math.Abs(first.Y1 - second.Y1) : Math.Abs(first.X1 - second.X1);

        var (low, high) = isHorizontal ? GetSpan(first.X1, first.X2) : GetSpan(first.Y1, first.Y2);

        var (start, end) = isHorizontal ? GetSpan(second.X1, second.X2) : GetSpan(second.Y1, second.Y2);

        var shared = Math.Min(high, end) - Math.Max(low, start);

        var isClose = distance > Tolerance && distance < GraphLayout.LinkGap - Tolerance;

        return isClose && shared > -GraphLayout.LinkGap && shared <= Tolerance;
    }

    private static bool IsDrawnBy(GraphLine line, GraphConnection connection)
    {
        var isHorizontal = IsHorizontal(line);

        var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

        return connection.Lines.Any(l => IsHorizontal(l) == isHorizontal
                                         && Math.Abs(isHorizontal ? l.Y1 - line.Y1 : l.X1 - line.X1) < Tolerance
                                         && (isHorizontal ? GetSpan(l.X1, l.X2) : GetSpan(l.Y1, l.Y2)) is var (start, end)
                                         && start <= low + Tolerance
                                         && end >= high - Tolerance);
    }

    private static int CountSteps(GraphScene scene, HashSet<(long Source, int Row, long Target)> links)
    {
        var steps = 0;

        foreach (var connection in scene.Connections.Where(c => links.Contains((c.Source, c.Row, c.Target))))
        {
            var lines = connection.Lines.Where(l => GetLength(l) > Tolerance).ToList();

            for (var index = 1; index + 3 < lines.Count; index++)
            {
                if (IsStep(lines, index))
                {
                    steps++;
                }
            }
        }

        return steps;
    }

    private static bool IsStep(List<GraphLine> lines, int index)
    {
        var isHorizontal = IsHorizontal(lines[index]);

        return IsHorizontal(lines[index + 2]) == isHorizontal
               && IsHorizontal(lines[index - 1]) != isHorizontal
               && IsHorizontal(lines[index + 1]) != isHorizontal
               && IsHorizontal(lines[index + 3]) != isHorizontal
               && Math.Sign(GetDelta(lines[index])) == Math.Sign(GetDelta(lines[index + 2]));
    }

    private static double GetDetour(GraphScene scene, HashSet<(long Source, int Row, long Target)> links)
        => scene.Connections.Where(c => links.Contains((c.Source, c.Row, c.Target))).Sum(GetDetour);

    private static double GetDetour(GraphConnection connection)
    {
        var (start, end) = (connection.Lines[0], connection.Lines[^1]);

        return connection.Lines.Sum(GetLength) - Math.Abs(end.X2 - start.X1) - Math.Abs(end.Y2 - start.Y1);
    }

    private static double GetDelta(GraphLine line) => IsHorizontal(line) ? line.X2 - line.X1 : line.Y2 - line.Y1;

    private static bool IsHorizontal(GraphLine line) => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    private static double GetLength(GraphLine line) => Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1);

    private static (double Low, double High) GetSpan(double first, double second) => (Math.Min(first, second), Math.Max(first, second));

    private static HashSet<(long Source, int Row, long Target)> ReadLinks(string name)
        => [.. Read(name).Links.Select(l => (l.Source, l.Row, l.Target))];

    private static IEnumerable<string> GetNames()
        => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, Folder), "*.json")
                    .Select(Path.GetFileNameWithoutExtension)
                    .OfType<string>()
                    .Order();

    private static GraphScene Build(string name, GraphDirection direction) => GraphLayout.Build(Read(name) with { Direction = direction });

    private static GraphLayoutInput Read(string name)
        => GraphLayoutInput.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Folder, name + ".json")));

    private static bool IsThrough(GraphLine line, GraphNode node)
    {
        var (left, right) = (node.X + 1, node.X + node.Width - 1);

        var (top, bottom) = (node.Y + 1, node.Y + node.Height - 1);

        return Math.Abs(line.Y1 - line.Y2) < Tolerance
            ? line.Y1 > top && line.Y1 < bottom && Shares(line.X1, line.X2, left, right)
            : line.X1 > left && line.X1 < right && Shares(line.Y1, line.Y2, top, bottom);
    }

    private static bool Shares(double first, double second, double low, double high)
        => Math.Min(Math.Max(first, second), high) - Math.Max(Math.Min(first, second), low) > 0;

    private static IEnumerable<(double X, double Y, int Direction)> GetSideEnds(GraphScene scene, GraphConnection connection)
    {
        if (connection.Lines.Count == 0)
        {
            yield break;
        }

        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        if (IsHorizontal(first) && IsOnSide(scene, first.X1, first.Y1))
        {
            yield return (first.X1, first.Y1, Math.Sign(first.X2 - first.X1));
        }

        if (IsHorizontal(last) && IsOnSide(scene, last.X2, last.Y2))
        {
            yield return (last.X2, last.Y2, Math.Sign(last.X1 - last.X2));
        }
    }

    private static bool IsOnSide(GraphScene scene, double x, double y)
        => scene.Nodes.Any(n => y > n.Y
                                && y < n.Y + n.Height
                                && (Math.Abs(x - n.X) < Tolerance || Math.Abs(x - n.X - n.Width) < Tolerance));

    private static int CountBeside(GraphScene scene, HashSet<(long Source, int Row, long Target)> links)
    {
        bool IsOwnedBy(GraphLine line, GraphNode node)
            => scene.Connections.Any(c => (c.Source == node.Id || c.Target == node.Id) && IsDrawnBy(line, c));

        return scene.Connections
                    .Where(c => links.Contains((c.Source, c.Row, c.Target)))
                    .SelectMany(c => c.Lines.Where(l => !IsHorizontal(l)
                                                        && scene.Nodes.Any(n => n.Id != c.Source
                                                                                && n.Id != c.Target
                                                                                && IsBeside(l, n)
                                                                                && !IsOwnedBy(l, n))))
                    .Count();
    }

    private static bool IsBeside(GraphLine line, GraphNode node)
    {
        var (top, bottom) = GetSpan(line.Y1, line.Y2);

        if (top >= node.Y + node.Height + GraphRouter.Clearance || bottom <= node.Y - GraphRouter.Clearance)
        {
            return false;
        }

        var distance = Math.Max(line.X1 - node.X - node.Width, node.X - line.X1);

        return distance > -Tolerance && distance < SideClearance - Tolerance;
    }
}
