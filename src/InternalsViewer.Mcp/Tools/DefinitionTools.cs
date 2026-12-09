using System.ComponentModel;
using System.Text;
using InternalsViewer.Mcp.Interfaces.Definitions;
using ModelContextProtocol.Server;

namespace InternalsViewer.Mcp.Tools;

[McpServerToolType]
public sealed class DefinitionTools(IEnumerable<IMcpDefinitionSource> sources)
{
    private IEnumerable<IMcpDefinitionSource> Sources { get; } = sources;

    [McpServerTool(Name = "query_tree_local_definition", ReadOnly = true, Idempotent = true)]
    [Description("Read the local tree definition file: the lines the Configuration panel of the Compilation Tree and Execution " +
                 "Trace saved over the tree definition shipped with the app, where the file is and whether it applies")]
    public string LocalTreeDefinition()
    {
        if (Sources.FirstOrDefault() is not { } source)
        {
            return "The app has no local tree definition file.";
        }

        var definition = source.GetLocalTreeDefinition();

        var text = new StringBuilder();

        text.AppendLine($"Path: {definition.Path}");

        text.AppendLine(definition.Error is { } error ? $"Not applied: {error}" : "Applied");

        if (definition.Lines.Count == 0)
        {
            text.AppendLine("No lines.");

            return text.ToString();
        }

        text.AppendLine("Lines:");

        foreach (var line in definition.Lines)
        {
            text.AppendLine(line);
        }

        return text.ToString();
    }
}
