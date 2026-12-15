using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Tests.Layout;

public class GraphLayoutTests
{
    private const string RoutedLayout = "Layouts/Top Query Execution Trace";

    [Fact]
    public void Laying_Out_A_Graph_Leaves_Its_Input_As_It_Was()
    {
        var root = new GraphNode { Id = 1, Width = 190, Height = 42, Rows = [new()] };

        var child = new GraphNode { Id = 2, Width = 190, Height = 62, Rows = [new(), new()] };

        var input = new GraphLayoutInput([new(root, -1), new(child, 1, 0)], [], GraphDirection.TopDown, GraphFlow.Empty);

        var before = input.ToJson();

        var scene = GraphLayout.Build(input);

        Assert.Equal((before, true), (input.ToJson(), scene.Nodes.Single(n => n.Id == 2).Y > 0));
    }

    [Fact]
    public void A_Search_Buffer_Used_By_Another_Graph_Lays_Out_The_Same_As_A_New_One()
    {
        var buffer = new GraphSearchBuffer();

        GraphLayout.Build(Read("Top Query Tokenization"), buffer: buffer);

        var reused = GraphLayout.Build(Read(RoutedLayout), buffer: buffer);

        var fresh = GraphLayout.Build(Read(RoutedLayout));

        Assert.Equal((Describe(fresh), true), (Describe(reused), buffer.States.Count > 0));
    }

    [Fact]
    public void Reusing_A_Search_Buffer_Allocates_Less_Than_A_New_One()
    {
        var input = Read(RoutedLayout);

        var buffer = new GraphSearchBuffer();

        GraphLayout.Build(input);

        GraphLayout.Build(input, buffer: buffer);

        var fresh = GetAllocatedBytes(() => GraphLayout.Build(input));

        var reused = GetAllocatedBytes(() => GraphLayout.Build(input, buffer: buffer));

        Assert.True(reused < fresh, $"Reused {reused} bytes, new {fresh} bytes");
    }

    [Fact]
    public void A_Search_Buffer_In_Use_Is_Left_Alone()
    {
        var input = Read(RoutedLayout);

        var buffer = new GraphSearchBuffer();

        buffer.Gate.Enter();

        GraphScene? scene = null;

        try
        {
            var other = new Thread(() => scene = GraphLayout.Build(input, buffer: buffer));

            other.Start();

            other.Join();
        }
        finally
        {
            buffer.Gate.Exit();
        }

        Assert.Equal((Describe(GraphLayout.Build(input)), 0), (Describe(scene!), buffer.States.Count));
    }

    private static GraphLayoutInput Read(string name)
        => GraphLayoutInput.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Layout", "Test Data", name + ".json")));

    private static long GetAllocatedBytes(Action action)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();

        action();

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static string Describe(GraphScene scene)
        => string.Join(";", scene.Connections.SelectMany(c => c.Lines).Select(l => $"{l.X1},{l.Y1},{l.X2},{l.Y2}"))
           + "|"
           + string.Join(";", scene.Nodes.Select(n => $"{n.Id},{n.X},{n.Y},{n.Width},{n.Height}"));
}
