using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.Graph.Tests.Layout;

public class GraphCopiedLayoutTests
{
    private const string Folder = "Layout/Test Data/Layouts";

    [Fact]
    public void Rows_Running_Just_Below_A_Container_To_Their_Columns_Are_Drawn_As_A_Staircase_Without_Hops()
    {
        var scene = Build("Top Query Execution Trace");

        var (executor, buffer) = (GetId(scene, "Output Executor"), GetId(scene, "Prefetch Buffer"));

        var staircase = scene.Connections.Where(c => c.Source == executor && c.Target == buffer).OrderBy(c => c.Row).ToList();

        var lanes = staircase.Select(c => c.Lines[1].X1).ToList();

        Assert.Equal((10, true, true, 0),
                     (staircase.Count,
                      staircase.TrueForAll(c => c.Lines.Count == 3),
                      lanes.Zip(lanes.Skip(1)).All(p => p.First > p.Second),
                      staircase.Sum(c => c.Lines.Sum(l => scene.GetHops(l).Length))));
    }

    [Fact]
    public void Lines_Below_A_Box_Take_Its_Bottom_Ends_In_The_Order_They_Head_Away_Without_Crossing()
    {
        var scene = Build("Top Query Execution Trace");

        var (buffer, output, scanner) = (GetId(scene, "Prefetch Buffer"), GetId(scene, "TDS Buffer"), GetId(scene, "IndexRowScanner"));

        var leaving = scene.Connections.Single(c => c.Source == buffer && c.Target == output);

        var arriving = scene.Connections.Single(c => c.Source == scanner && c.Target == buffer);

        Assert.Equal((true, 0),
                     (leaving.Lines[0].X1 < arriving.Lines[^1].X2, leaving.Lines.Sum(l => scene.GetHops(l).Length)));
    }

    [Fact]
    public void A_Line_Into_The_Output_Lane_Joins_It_Where_It_First_Heads_That_Way_Without_A_Jog()
    {
        var scene = Build("Heap Table Scan Execution Trace");

        var (buffer, output) = (GetId(scene, "Prefetch Buffer"), GetId(scene, "TDS Buffer"));

        var lines = scene.Connections.Single(c => c.Source == buffer && c.Target == output).Lines;

        Assert.Equal((3, 0), (lines.Count, scene.Connections.Sum(c => c.Lines.Sum(l => scene.GetHops(l).Length))));
    }

    [Fact]
    public void A_Line_Label_Stays_Inside_The_Scene_When_Its_Longest_Line_Runs_Along_The_Left_Edge()
    {
        var scene = Build("Seek Execution Trace");

        var label = scene.Labels.Single(l => l.Text == "Direct Select");

        Assert.Equal((true, true), (label.X >= 0, label.Y >= 0));
    }

    [Fact]
    public void Boxes_In_No_Container_Hanging_From_A_Split_Box_Go_Below_It_With_Their_Line_Kept_Out_Of_The_Other_Half()
    {
        var scene = Build("Seek Parameters Execution Trace");

        var areas = scene.Containers.Select(GraphGeometry.GetBounds).ToList();

        var covered = scene.Nodes.Where(n => n is { Container: null, Panel: null })
                                 .Where(n => areas.Exists(a => a.Intersects(GraphGeometry.GetBounds(n))))
                                 .Select(n => n.Name);

        var (enumerator, parameter) = (GetId(scene, "CRangeEnumeratorSingle"), GetId(scene, "CValParamNth"));

        var storage = GraphGeometry.GetBounds(scene.Containers.Single(c => c.IsSubHeader));

        var lines = scene.Connections.Single(c => c.Source == enumerator && c.Target == parameter).Lines;

        Assert.Equal((string.Empty, false),
                     (string.Join(", ", covered), lines.Any(l => storage.Intersects(GraphGeometry.GetBounds(l)))));
    }

    private static GraphScene Build(string name)
        => GraphLayout.Build(GraphLayoutInput.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Folder, name + ".json"))));

    private static long GetId(GraphScene scene, string name) => scene.Nodes.First(n => n.Name == name).Id;
}
