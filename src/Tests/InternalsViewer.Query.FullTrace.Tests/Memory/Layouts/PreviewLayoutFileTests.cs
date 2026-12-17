using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts;

[Trait("Category", "Unit")]
public class PreviewLayoutFileTests
{
    private const string Preview = "Version|17.0.0.0-17.*.*.*\nType|Name|Offset|Length|Field Type|Count|Writers\n";

    private const string Range = "CQScanRangeNew";

    private static string Layout { get; } = DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"));

    [Fact]
    public void A_Preview_Field_With_The_Same_Name_Moves_The_Field()
    {
        var fields = Read("CQScanRangeNew|Range Enumerator|0x1D8|8|*CRangeEnumerator||").GetFields(Range);

        Assert.Equal(0x1D8, Assert.Single(fields, f => f.Name == "Range Enumerator").Offset);
    }

    [Fact]
    public void A_Preview_Field_At_The_Same_Offset_Renames_The_Field()
    {
        var fields = Read("CQScanRangeNew|Range Ready|0x224|4|Number||").GetFields(Range);

        Assert.Equal(("Range Ready", false),
                     (Assert.Single(fields, f => f.Offset == 0x224).Name, fields.Any(f => f.Name == "Range Is Set")));
    }

    [Fact]
    public void A_New_Preview_Field_Follows_The_Other_Fields_Of_Its_Class()
    {
        const string added = "CQScanRangeNew|Range Started|0x248|1|Number||";

        var lines = PreviewLayoutFileHelper.Merge(Layout, Preview + added).Split('\n');

        var index = Array.IndexOf(lines, added);

        Assert.Equal((Range, false),
                     (lines[index - 1].Split('|')[0], lines[index + 1].StartsWith($"{Range}|", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_New_Preview_Class_Is_Added()
        => Assert.Equal(0x08, Read("CMadeUpClass|Made Up Field|0x08|4|Number||").GetStructure("CMadeUpClass")
                                                                                  .Get("Made Up Field")
                                                                                  .Offset);

    [Fact]
    public void A_Preview_Base_Line_Replaces_The_Base_Of_Its_Class()
    {
        const string added = "Base|CQScanRangeNew|CQScanRowsetDynaNew";

        var lines = PreviewLayoutFileHelper.Merge(Layout, Preview + added).Split('\n');

        Assert.Equal([added], lines.Where(l => l.StartsWith($"Base|{Range}|", StringComparison.Ordinal)));
    }

    [Fact]
    public void Comments_And_The_Version_And_Header_Lines_Of_A_Preview_File_Change_Nothing()
        => Assert.Equal(Layout.ReplaceLineEndings("\n"), PreviewLayoutFileHelper.Merge(Layout, Preview + "# A comment\n"));

    [Fact]
    public void Every_Preview_File_Is_Named_After_A_Layout_File()
    {
        var layouts = DefinitionFile.GetFileNames()
                                    .Where(n => n.StartsWith("layout_", StringComparison.Ordinal))
                                    .Select(n => DefinitionFile.GetPreviewFileName(n[..^DefinitionFile.Extension.Length]))
                                    .ToList();

        Assert.All(DefinitionFileHelper.GetPreviewFileNames(), n => Assert.Contains(n, layouts));
    }

    [Fact]
    public void A_Bad_Preview_Line_Reports_The_Preview_File_And_Its_Line()
    {
        var layout = DefinitionReader.GetLines("layout.definition.psv", Layout);

        var preview = DefinitionReader.GetLines("layout.preview.definition.psv", $"{Preview}# A comment\n{Range}|Range Count|0x248|4|Number|");

        using var reader = new DefinitionReader("layout.definition.psv", PreviewLayoutFile.Merge(layout, preview));

        var exception = Assert.Throws<DefinitionFileException>(() => DefinitionFile.Read(() => EngineLayoutReader.Read("Test", reader),
                                                                                         reader));

        Assert.Equal(("layout.preview.definition.psv", 4), (exception.Path, exception.LineNumber));
    }

    [Fact]
    public void A_Preview_File_Is_Not_Read_As_A_Layout_Of_Its_Own()
        => Assert.DoesNotContain(EngineLayoutReader.ReadAll(), l => l.Name.EndsWith(".preview", StringComparison.Ordinal));

    private static EngineLayout Read(string line)
        => EngineLayoutReader.Read("Test", new StringReader(PreviewLayoutFileHelper.Merge(Layout, Preview + line)));
}
