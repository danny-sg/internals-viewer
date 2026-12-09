using InternalsViewer.Mcp.Interfaces.Definitions;
using InternalsViewer.Mcp.Models.Definitions;
using InternalsViewer.Mcp.Tools;

namespace InternalsViewer.Mcp.Tests.Tools;

[Trait("Category", "Unit")]
public class DefinitionToolsTests
{
    private const string FilePath = @"C:\Layouts\compilation_tree_all.local.definition.psv";

    [Fact]
    public void The_Local_Lines_Are_Listed_After_The_Path()
    {
        var source = new StubDefinitionSource(new McpLocalDefinition(FilePath, ["Version|All", "Field|CXte|m_pNext|Own"], null));

        var lines = new DefinitionTools([source]).LocalTreeDefinition().Split(Environment.NewLine);

        Assert.Equal($"Path: {FilePath}", lines[0]);
        Assert.Equal("Applied", lines[1]);
        Assert.Equal("Lines:", lines[2]);
        Assert.Equal("Version|All", lines[3]);
        Assert.Equal("Field|CXte|m_pNext|Own", lines[4]);
    }

    [Fact]
    public void A_File_That_Does_Not_Apply_Gives_The_Reason()
    {
        var definition = new McpLocalDefinition(FilePath, ["Remove|Shared|Missing"], "Shared|Missing is not in the definition file");

        var source = new StubDefinitionSource(definition);

        var text = new DefinitionTools([source]).LocalTreeDefinition();

        Assert.Contains("Not applied: Shared|Missing is not in the definition file", text);
        Assert.Contains("Remove|Shared|Missing", text);
    }

    [Fact]
    public void An_Empty_File_Says_So()
    {
        var source = new StubDefinitionSource(new McpLocalDefinition(FilePath, [], null));

        var text = new DefinitionTools([source]).LocalTreeDefinition();

        Assert.Contains("No lines.", text);
    }

    [Fact]
    public void Without_A_Source_The_Tool_Says_There_Is_No_File()
    {
        var text = new DefinitionTools([]).LocalTreeDefinition();

        Assert.Equal("The app has no local tree definition file.", text);
    }

    private sealed class StubDefinitionSource(McpLocalDefinition definition) : IMcpDefinitionSource
    {
        public McpLocalDefinition GetLocalTreeDefinition() => definition;
    }
}
