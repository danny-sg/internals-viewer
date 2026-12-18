using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts;

[Trait("Category", "Unit")]
public sealed class UserLayoutFileTests : IDisposable
{
    private const string LayoutName = "layout_17_0_0_0";

    private string Folder { get; } = Path.Combine(Path.GetTempPath(), $"UserLayoutFileTests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, true);
        }
    }

    [Fact]
    public void A_Saved_Field_Is_Written_In_The_Layout_File_Format()
    {
        var layout = ReadLayout();

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("RowsetNewSS", "Flags", 0x78, 4, "Hex"));

        Assert.Equal(["Version|17.0.0.0-17.*.*.*", "Type|Name|Offset|Length|Field Type|Count|Writers", "RowsetNewSS|Flags|0x78|4|Hex||"],
                     File.ReadAllLines(UserLayoutFile.GetPath(Folder, layout)));
    }

    [Fact]
    public void A_Saved_Field_Joins_The_Fields_Of_Its_Type()
    {
        var layout = ReadLayout();

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("RowsetNewSS", "Flags", 0x78, 4, "Hex"));

        Assert.Contains(layout.GetFields("RowsetNewSS"), f => f is { Name: "Flags", Offset: 0x78, Length: 4, IsHex: true });
    }

    [Fact]
    public void A_Saved_Field_Joins_The_Fields_Of_Its_Type_After_They_Were_Read()
    {
        var layout = ReadLayout();

        layout.GetFields("RowsetNewSS");

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("RowsetNewSS", "Flags", 0x78, 4, "Hex"));

        Assert.Contains(layout.GetFields("RowsetNewSS"), f => f is { Name: "Flags", Offset: 0x78 });
    }

    [Fact]
    public void Saving_The_Same_Offset_Again_Replaces_The_Field()
    {
        var layout = ReadLayout();

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("RowsetNewSS", "Flags", 0x78, 4, "Hex"));

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("RowsetNewSS", "Status", 0x78, 4, "Number"));

        var lines = File.ReadAllLines(UserLayoutFile.GetPath(Folder, layout));

        var names = string.Join(", ", layout.GetFields("RowsetNewSS").Where(f => f.Offset == 0x78).Select(f => f.Name));

        Assert.Equal(("RowsetNewSS|Status|0x78|4|Number||", 3, "Status"), (lines[^1], lines.Length, names));
    }

    [Fact]
    public void A_User_Field_Renames_A_Built_In_Field_In_The_List_But_Keeps_Its_Name_For_The_Code()
    {
        var layout = ReadLayout();

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("RowsetNewSS", "Current Row", 0xB8, 8, "Pointer"));

        var listed = layout.GetFields("RowsetNewSS").Single(f => f.Offset == 0xB8).Name;

        Assert.Equal(("Current Row", 0xB8), (listed, layout.GetStructure("RowsetNewSS").Get("Row").Offset));
    }

    [Fact]
    public void A_Field_On_An_Unknown_Type_Adds_The_Type()
    {
        var layout = ReadLayout();

        UserLayoutFile.Save(Folder, layout, new UserLayoutField("CMadeUpClass", "Count", 0x10, 4, "Number"));

        var names = string.Join(", ", layout.GetFields("CMadeUpClass").Select(f => f.Name));

        Assert.Equal("Count", names);
    }

    [Fact]
    public void Loading_Applies_The_Saved_Fields_To_Another_Layout()
    {
        UserLayoutFile.Save(Folder, ReadLayout(), new UserLayoutField("RowsetNewSS", "Flags", 0x78, 4, "Hex"));

        var layout = ReadLayout();

        var errors = UserLayoutFile.Load(Folder, [layout]);

        Assert.Equal((0, true), (errors.Count, layout.GetFields("RowsetNewSS").Any(f => f.Name == "Flags")));
    }

    [Fact]
    public void A_Broken_Line_Is_Reported_And_The_Rest_Still_Load()
    {
        Directory.CreateDirectory(Folder);

        File.WriteAllLines(Path.Combine(Folder, LayoutName + DefinitionFile.Extension),
                           ["RowsetNewSS|Broken|0x10|8", "RowsetNewSS|Flags|0x78|4|Hex||"]);

        var layout = ReadLayout();

        var errors = UserLayoutFile.Load(Folder, [layout]);

        Assert.Equal((1, true), (errors.Count, layout.GetFields("RowsetNewSS").Any(f => f.Name == "Flags")));
    }

    [Theory]
    [InlineData("Pointer", true)]
    [InlineData("{0:int}", true)]
    [InlineData("{0:word}", false)]
    [InlineData("*RowsetNewSS", true)]
    [InlineData("RowContext", true)]
    [InlineData("*CMadeUpClass", false)]
    [InlineData("Text", false)]
    public void A_Field_Type_Must_Be_Known_Or_A_Structure(string fieldType, bool isValid)
        => Assert.Equal(isValid,
                        UserLayoutFile.GetError(ReadLayout(), new UserLayoutField("RowsetNewSS", "Field", 0x10, 8, fieldType)) is null);

    [Fact]
    public void A_Name_Cannot_Contain_The_Separator()
        => Assert.NotNull(UserLayoutFile.GetError(ReadLayout(), new UserLayoutField("RowsetNewSS", "A|B", 0x10, 8, "Pointer")));

    [Fact]
    public void A_Built_In_Field_Gives_The_Field_Type_Written_In_Its_File()
    {
        var layout = ReadLayout();

        Assert.Equal(("*CXCodeInst[]", "{0:int}", "Pointer"),
                     (UserLayoutFile.GetFieldType(layout.GetStructure("CEsComp").Get("Instructions")),
                      UserLayoutFile.GetFieldType(layout.GetStructure("CXCodeInst").Get("Stack Change")),
                      UserLayoutFile.GetFieldType(layout.GetStructure("RowsetNewSS").Get("Memory Object"))));
    }

    private static EngineLayout ReadLayout()
        => EngineLayoutReader.Read(LayoutName, new StringReader(DefinitionFile.ReadText(LayoutName + DefinitionFile.Extension)));
}
