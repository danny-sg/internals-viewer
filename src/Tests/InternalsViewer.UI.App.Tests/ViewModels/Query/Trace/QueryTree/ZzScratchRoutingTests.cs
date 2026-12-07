using System.Text;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Interfaces.Connections;
using InternalsViewer.Internals.Interfaces.Readers;
using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using Microsoft.Extensions.DependencyInjection;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class ZzScratchRoutingTests
{
    private const string Folder = "C:/Users/DANNY_~1/AppData/Local/Temp/claude/s/860375203374/scratchpad/";

    [Fact]
    public async Task Dump()
    {
        var services = new ServiceCollection();

        services.RegisterTraceServices();

        var sections = services.BuildServiceProvider().GetServices<IQueryExportSection>();

        await using var stream = File.OpenRead("C:/Temp/Traces/Top n sort.ivtrace");

        var content = await new QueryExport(sections).ReadAsync(stream, _ => null, "C:/Symbols", CancellationToken.None);

        var trace = content.ExtraOf<TraceResult>()!;

        var history = new MemoryHistoryViewModel((_, _) => { });

        history.SetTrace(trace, content.Result.EngineEvents, new DatabaseSource(new Connection()), _ => null);

        var compileTree = trace.GetCompileTrees().Single();

        var stage = compileTree.Stages.First(t => t.Role == InternalsViewer.Query.FullTrace.Timeline.Stages.Enums.TraceStageRole.Run);

        var (from, to) = (stage.Span.From.Position.Sequence, stage.Span.To.Position.Sequence);

        var view = new ExecutionTraceViewModel(history, new Navigator(), (_, _, _) => { });

        view.SetPlayhead(new TracePosition(from + (ulong)((to - from) * 0.8), 0));

        await view.WaitForLoadAsync();

        for (var pass = 0; pass < 10; pass++)
        {
            var toggles = view.Scene.Nodes.Where(n => n.IsContainerCollapsed && n.ToggleContainer is not null).ToList();

            if (toggles.Count == 0)
            {
                break;
            }

            toggles[0].ToggleContainer!();

            await view.WaitForLoadAsync();
        }

        var sortNode = view.Scene.Nodes.Single(n => n.Name == "CQScanTopSortNew");

        File.WriteAllText(Folder + "choices.txt", string.Join(" ; ", sortNode.FieldMenu!.GetChoices().Select(c => $"{c.Name} {c.IsShown} {c.IsDefault}")));

        foreach (var name in Array.Empty<string>())
        {
            view.Scene.Nodes.Single(n => n.Name == "CQScanTopSortNew").FieldMenu!.Toggle(name);

            await view.WaitForLoadAsync();
        }

        var scene = view.Scene;

        var text = new StringBuilder();

        foreach (var node in scene.Nodes)
        {
            text.AppendLine($"N {node.Id} {node.Name} x={node.X:0.#} y={node.Y:0.#} w={node.Width:0.#} h={node.Height:0.#} c={node.Container} p={node.Panel} rows={string.Join("|", node.Rows.Select((r, i) => i + ":" + r.Name + (r.IsRight ? "(R)" : "")))}");
        }

        foreach (var c in scene.Containers)
        {
            text.AppendLine($"C {c.Operator} x={c.X:0.#} y={c.Y:0.#} w={c.Width:0.#} h={c.Height:0.#} panel={c.IsPanel}");
        }

        foreach (var c in scene.Connections)
        {
            text.AppendLine($"L {c.Source}:{c.Row} > {c.Target}:{c.TargetRow} " + string.Join(" ", c.Lines.Select(l => $"({l.X1:0.#},{l.Y1:0.#})-({l.X2:0.#},{l.Y2:0.#})")));
        }

        File.WriteAllText(Folder + "scene.txt", text.ToString());
    }

    private sealed class Connection : IConnectionType
    {
        public IPageReader PageReader => null!;

        public string Name { get; set; } = "Test";

        public string GetConnectionString() => string.Empty;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Navigator : ITraceNavigator
    {
        public void MovePlayhead(TracePoint point) { }

        public void SelectMemoryWrite(int write) { }

        public void SetPlaying(bool isPlaying) { }

        public void ZoomToCall(CallTreeNode node, int callIndex) { }

        public void ShowCallStackBelow(SnapshotTreeViewModel tree) { }

        public void ShowCallStack(TracePoint point) { }

        public void FindInCallTree(CallTreeNode node, int callIndex) { }

        public void FindReferences(ulong value) { }

        public void Search(string text) { }

        public void OpenBufferPage(TraceBufferReference reference) { }

        public void OpenPage(PageAddress pageAddress) { }

        public void OpenMemory(int block, ulong address, TracePosition position, int length = 1) { }

        public void OpenHashTable(ulong group, TraceHashPart? part) { }

        public void OpenSortTable(ulong iterator, TraceSortPart? part) { }

        public void HighlightMemory(int? block) { }
    }
}
