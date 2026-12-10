using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Templates;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Templates;

[Trait("Category", "Unit")]
public class TraceTreeTemplateFileTests
{
    private const string FileName = "test_templates.definition.psv";

    [Fact]
    public void Reads_Each_Template_With_Its_Rules()
    {
        var templates = TraceTreeTemplateFile.Read(FileName,
                                                   """
                                                   Version|All
                                                   # Comment
                                                   Template|Expressions
                                                   Show Class|CEsExec
                                                   Expand|CEsExec

                                                   Template|Iterator Get Row
                                                   Current Call|CQScan*
                                                   Show|CQScan*::GetRow|Return Value
                                                   Hide Current Call|CQScanTopNew
                                                   Hide|CQScanTopNew|Top Count
                                                   """);

        Assert.Equal("Expressions: Show Class|CEsExec, Expand|CEsExec / Iterator Get Row: Current Call|CQScan*, "
                     + "Show|CQScan*::GetRow|Return Value, Hide Current Call|CQScanTopNew, Hide|CQScanTopNew|Top Count",
                     string.Join(" / ", templates.Select(t => $"{t.Name}: {string.Join(", ", t.Rules.Select(r => r.Line))}")));
    }

    [Theory]
    [InlineData("Template|Locks\nShow|LockOwner")]
    [InlineData("Template|Locks\nExpand|LockOwner|Lock")]
    [InlineData("Template|Locks\nFold|LockOwner")]
    [InlineData("Template|Locks\nShow||Lock")]
    [InlineData("Show Class|LockOwner")]
    public void A_Line_That_Is_Not_A_Rule_Of_A_Template_Stops_The_Read(string text)
        => Assert.Throws<DefinitionFileException>(() => TraceTreeTemplateFile.Read(FileName, text));

    [Fact]
    public void Saving_A_Template_Replaces_The_User_Template_Of_The_Same_Name_And_Keeps_The_Others()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"TraceTreeTemplateFileTests_{Guid.NewGuid():N}");

        try
        {
            TraceTreeTemplateFile.Save(folder, new TraceTreeTemplate("Locks", [Rule("Show Class|LockOwner")]));

            TraceTreeTemplateFile.Save(folder, new TraceTreeTemplate("Sorts", [Rule("Expand|CQScanSortNew")]));

            TraceTreeTemplateFile.Save(folder, new TraceTreeTemplate("locks", [Rule("Expand|LockOwner")]));

            var templates = TraceTreeTemplateFile.ReadUser(folder);

            var text = templates.Select(t => $"{t.Name}: {string.Join(", ", t.Rules.Select(r => r.Line))}, {t.IsUser}");

            Assert.Equal("Sorts: Expand|CQScanSortNew, True / locks: Expand|LockOwner, True", string.Join(" / ", text));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void The_Shipped_Template_File_Reads_And_Every_Template_Has_Rules()
        => Assert.All(TraceTreeTemplateFile.ReadShipped(), t => Assert.NotEmpty(t.Rules));

    private static TraceTreeTemplateRule Rule(string line) => TraceTreeTemplateFile.ReadRule(line)!;
}
