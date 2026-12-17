using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Tests.Definitions;

[Trait("Category", "Unit")]
public class DefinitionFileTests
{
    private const char ScopeSeparator = '_';

    private const char RangeSeparator = '-';

    private const string LayoutVersion = "Version|17.0.0.0-17.*.*.*";

    [Fact]
    public void Every_Definition_File_Starts_With_The_Version_Scope_Its_Name_Gives()
    {
        var names = DefinitionFile.GetFileNames().ToList();

        Assert.NotEmpty(names);

        Assert.All(names, n => Assert.True(IsScopeMatched(n, DefinitionFileHelper.GetScope(DefinitionFile.ReadText(n))), n));
    }

    [Fact]
    public void Every_Definition_File_Name_Is_Lower_Case()
        => Assert.All(DefinitionFile.GetFileNames().Concat(DefinitionFileHelper.GetPreviewFileNames()),
                      n => Assert.Equal(n.ToLowerInvariant(), n));

    [Fact]
    public void A_File_Type_Is_Named_In_Lower_Case_Words()
        => Assert.Equal("compilation_tree_all.definition.psv", DefinitionFile.GetFileName("CompilationTree"));

    [Fact]
    public void A_Missing_File_Reports_The_File_And_The_Folder()
    {
        var exception = Assert.Throws<DefinitionFileException>(() => DefinitionFile.ReadText("missing_all.definition.psv"));

        Assert.Equal((DefinitionFile.Folder, null, true),
                     (exception.Path, exception.LineNumber, exception.Message.Contains("missing_all.definition.psv")));
    }

    [Fact]
    public void A_Bad_Line_Reports_Its_File_And_Line()
    {
        using var reader = new DefinitionReader("test.definition.psv", $"{LayoutVersion}\n# A comment\nCXte|Node Id|0x0C|4|Number|\n");

        var exception = Assert.Throws<DefinitionFileException>(() => DefinitionFile.Read(() => EngineLayoutReader.Read("Test", reader),
                                                                                         reader));

        Assert.Equal(("test.definition.psv", 3), (exception.Path, exception.LineNumber));
    }

    [Fact]
    public void An_Error_Found_After_The_Last_Line_Reports_Only_The_File()
    {
        using var reader = new DefinitionReader("test.definition.psv", $"{LayoutVersion}\nWhen|CXte|Missing|Flag\n");

        var exception = Assert.Throws<DefinitionFileException>(() => DefinitionFile.Read(() => EngineLayoutReader.Read("Test", reader),
                                                                                         reader));

        Assert.Equal(("test.definition.psv", null), (exception.Path, exception.LineNumber));
    }

    [Fact]
    public void An_Error_Reading_Several_Files_Reports_The_File_Read_Last()
    {
        using var first = new DefinitionReader("first.definition.psv", "A\nB\n");

        using var second = new DefinitionReader("second.definition.psv", "C\nD\nE\n");

        var exception = Assert.Throws<DefinitionFileException>(() => DefinitionFile.Read(() => ReadTwoLines(first, second), first, second));

        Assert.Equal(("second.definition.psv", 2), (exception.Path, exception.LineNumber));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("# A comment", true)]
    [InlineData("  # An indented comment", true)]
    [InlineData("CXte|Node Id|0x0C|4|Number||", false)]
    public void Comment_And_Blank_Lines_Are_Skipped(string line, bool isSkipped)
        => Assert.Equal(isSkipped, DefinitionFile.IsSkipped(line));

    [Fact]
    public void A_Layout_Reads_Past_Its_Comments()
    {
        var text = DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"));

        var reader = new StringReader(text + "# A comment\n  # An indented comment\nBUF|Extra|0xB8|8|Number||\n");

        Assert.Equal(0xB8, EngineLayoutReader.Read("Test", reader).GetStructure("BUF").Get("Extra").Offset);
    }

    private static int ReadTwoLines(DefinitionReader first, DefinitionReader second)
    {
        first.ReadToEnd();

        second.ReadLine();

        second.ReadLine();

        throw new FormatException();
    }

    private static bool IsScopeMatched(string name, string? scope)
        => scope is not null
           && name.EndsWith($"{ScopeSeparator}{GetScopeName(scope)}{DefinitionFile.Extension}", StringComparison.Ordinal);

    private static string GetScopeName(string scope)
        => scope == DefinitionFile.AllVersions
            ? scope.ToLowerInvariant()
            : scope.Split(RangeSeparator)[0].Replace('.', ScopeSeparator);
}
