using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeCopiedLayoutTests
{
    private const string Folder = "ViewModels/Query/Trace/QueryTree/Test Data/Layouts";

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

    private static QueryTreeScene Build(string name)
        => QueryTreeLayoutInput.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Folder, name + ".json"))).Build();

    private static long GetId(QueryTreeScene scene, string name) => scene.Nodes.First(n => n.Name == name).Id;
}
