using System.Text;
using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace.Export;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;

namespace InternalsViewer.Query.FullTrace.Tests;

public class ScratchVariableRowTests
{
    [Theory]
    [InlineData("stream aggregate latest")]
    [InlineData("stream aggregate group by")]
    public async Task Dump(string name)
    {
        await using var stream = File.OpenRead($@"C:\Temp\Traces\{name}.ivtrace");

        var content = await new QueryExport([new TraceExportSection()]).ReadAsync(stream, _ => null, @"C:\Symbols", CancellationToken.None);

        var result = content.ExtraOf<TraceResult>()!;

        var tree = result.GetCompileTrees().First(t => t.Stages.Any(s => s.Role == TraceStageRole.Run));

        var root = tree.Stages.ToList().FindIndex(s => s.Role == TraceStageRole.Run);

        var span = tree.Stages[root].Span;

        var text = new StringBuilder();

        text.AppendLine(content.SqlText);

        foreach (var fraction in new[] { 0.0, 0.3, 0.6, 1.0 })
        {
            var sequence = span.From.Position.Sequence + (ulong)((span.To.Position.Sequence - span.From.Position.Sequence) * fraction);

            var snapshot = tree.GetSnapshot(new TracePosition(sequence, 0), root);

            text.AppendLine($"== {fraction}");

            foreach (var row in snapshot.Nodes.Where(n => n.LayoutClass == "VariableRow"))
            {
                text.AppendLine($"  VariableRow key={row.Key} title='{row.Title}' detail='{row.Detail}' max={row.MaximumTitleLength}/{row.MaximumDetailLength} headings=[{string.Join(",", row.Headings)}]");

                foreach (var child in snapshot.Nodes.Where(n => n.Parent == row.Key))
                {
                    text.AppendLine($"    [{child.Index}] key={child.Key} class={child.LayoutClass} embedded={child.IsEmbedded} empty={child.IsEmpty} title='{child.Title}' detail='{child.Detail}' value='{child.Value}' max={child.MaximumTitleLength}/{child.MaximumDetailLength} headings=[{string.Join(",", child.Headings)}]");

                    foreach (var cell in child.Cells)
                    {
                        text.AppendLine($"        cell {cell.Name}[{cell.Index}] '{cell.Value}' max={cell.MaximumLength} type={cell.ValueType}");
                    }

                    foreach (var property in child.Properties)
                    {
                        text.AppendLine($"        property {property.Name}[{property.Index}] '{property.Value}' max={property.MaximumLength}");
                    }
                }
            }
        }

        await File.WriteAllTextAsync($@"C:\Users\danny_irma8r7\AppData\Local\Temp\claude\s\318049558793\scratchpad\variablerow {name}.txt", text.ToString());
    }
}
