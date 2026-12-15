using System.Diagnostics;
using System.Text;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using Xunit.Abstractions;

namespace InternalsViewer.UI.Graph.Tests.Layout;

public class ScratchRouterTime1215Tests(ITestOutputHelper output)
{
    private const string Scratch = @"C:\Users\danny_irma8r7\AppData\Local\Temp\claude\s\906900200279\scratchpad";

    [Fact]
    public void Scratch_Time_Layouts()
    {
        var inputs = GetInputs();

        var buffer = new GraphSearchBuffer();

        foreach (var input in inputs)
        {
            GraphLayout.Build(input, buffer: buffer);
        }

        ScratchCounters.Reset();

        var watch = Stopwatch.StartNew();

        var text = new StringBuilder();

        foreach (var input in inputs)
        {
            text.AppendLine(Describe(GraphLayout.Build(input, buffer: buffer)));
        }

        var elapsed = watch.Elapsed.TotalMilliseconds;

        var mode = Environment.GetEnvironmentVariable("SCRATCH_MODE") ?? "current";

        File.WriteAllText(Path.Combine(Scratch, $"scenes-{mode}.txt"), text.ToString());

        output.WriteLine($"{inputs.Count} layouts in {elapsed:0} ms");

        output.WriteLine(ScratchCounters.Report());
    }

    private static List<GraphLayoutInput> GetInputs()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Layout", "Test Data");

        var inputs = new List<GraphLayoutInput>();

        foreach (var file in Directory.GetFiles(folder, "*.json").Order())
        {
            var input = GraphLayoutInput.FromJson(File.ReadAllText(file));

            inputs.Add(input with { Direction = GraphDirection.TopDown });

            inputs.Add(input with { Direction = GraphDirection.LeftRight });
        }

        foreach (var file in Directory.GetFiles(Path.Combine(folder, "Layouts"), "*.json").Order())
        {
            inputs.Add(GraphLayoutInput.FromJson(File.ReadAllText(file)));
        }

        return inputs;
    }

    private static string Describe(GraphScene scene)
        => string.Join(";", scene.Connections.SelectMany(c => c.Lines).Select(l => $"{l.X1},{l.Y1},{l.X2},{l.Y2}"))
           + "|"
           + string.Join(";", scene.Nodes.Select(n => $"{n.Id},{n.X},{n.Y},{n.Width},{n.Height}"))
           + "|"
           + string.Join(";", scene.Hops.Select(h => $"{h.Left},{h.Right},{h.Y}"));
}
