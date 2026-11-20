using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Tests.Helpers;

[Trait("Category", "Unit")]
public class DefinitionFileTests
{
    private const char ScopeSeparator = '_';

    [Fact]
    public void Every_Definition_File_Starts_With_The_Version_Scope_Its_Name_Gives()
    {
        var names = DefinitionFile.GetFileNames().ToList();

        Assert.NotEmpty(names);

        Assert.All(names, n => Assert.True(IsScopeMatched(n, DefinitionFile.GetScope(DefinitionFile.ReadText(n))), n));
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
        var text = DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_1"));

        var reader = new StringReader(text + "# A comment\n  # An indented comment\nBUF|Extra|0xB8|8|Number||\n");

        Assert.Equal(0xB8, EngineLayoutReader.Read("Test", reader).GetStructure("BUF").Get("Extra").Offset);
    }

    private static bool IsScopeMatched(string name, string? scope)
    {
        var part = name[(name.IndexOf(ScopeSeparator) + 1)..^DefinitionFile.Extension.Length];

        return part == DefinitionFile.AllVersions
            ? scope == DefinitionFile.AllVersions
            : scope is not null && scope.StartsWith($"{part.Split(ScopeSeparator)[0]}.", StringComparison.Ordinal);
    }
}
