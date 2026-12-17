using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Definitions;

[Trait("Category", "Unit")]
[Collection(UserTreeFileTests.CollectionName)]
public sealed class LocalTreeFileTests : IDisposable
{
    private const string ClassName = "LocalTreeFileTestObject";

    private const string FieldName = "Test Key";

    private const string Definition = "Version|All\r\n"
                                      + "# Rules\r\n"
                                      + "Field|First|Alpha|Own\r\n"
                                      + "Field|First|Beta|Right\r\n"
                                      + "Field|Second|Gamma|Own,Container\r\n"
                                      + "Value|Second|Name\r\n"
                                      + "Shared|Third\r\n"
                                      + "Container|Fourth|{Value}|#FCF0F0|Database\r\n"
                                      + "\r\n";

    private string Folder { get; } = Path.Combine(Path.GetTempPath(), $"LocalTreeFileTests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        LocalTreeFile.Load(Path.Combine(Folder, "None"));

        UserTreeFile.Load(Path.Combine(Folder, "None"));

        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, true);
        }
    }

    [Fact]
    public void The_Local_File_Is_Named_After_The_Definition_File()
        => Assert.Equal("compilation_tree_all.local.definition.psv", LocalTreeFile.FileName);

    [Fact]
    public void A_Field_Line_Replaces_The_Line_For_The_Same_Class_And_Field_In_Place()
        => Assert.Equal(["Field|First|Alpha|Own", "Field|First|Beta|Right,Container", "Field|Second|Gamma|Own,Container"],
                        GetRuleLines(Merge("Field|First|Beta|Right,Container")).Take(3));

    [Fact]
    public void A_Field_Line_For_A_New_Field_Follows_The_Lines_Of_Its_Class()
        => Assert.Equal(["Field|First|Alpha|Own", "Field|First|Beta|Right", "Field|First|Delta|Embed", "Field|Second|Gamma|Own,Container"],
                        GetRuleLines(Merge("Field|First|Delta|Embed")).Take(4));

    [Fact]
    public void A_Line_For_A_New_Class_Follows_The_Lines_Of_Its_Kind()
        => Assert.Equal(["Shared|Third", "Shared|Fifth", "Container|Fourth|{Value}|#FCF0F0|Database"],
                        GetRuleLines(Merge("Shared|Fifth")).Skip(4));

    [Fact]
    public void A_Class_Rule_Replaces_The_Line_With_The_Same_Rule_And_Class()
        => Assert.Equal("Container|Fourth", GetRuleLines(Merge("Container|Fourth"))[^1]);

    [Fact]
    public void A_Rule_That_Can_Hold_Several_Lines_Is_Added_Rather_Than_Replaced()
        => Assert.Equal(["Value|Second|Name", "Value|Second|Title"],
                        GetRuleLines(Merge("Value|Second|Title")).Where(l => l.StartsWith("Value")));

    [Fact]
    public void A_Writer_Role_Line_Is_Added_Beside_The_Writer_Roles_Of_Its_Class()
        => Assert.Equal(["Writer Role|Second|Slot|Second::Fetch|Fetched Row", "Writer Role|Second|Slot|Second::Sort|Sort Output"],
                        GetRuleLines(LocalTreeFileHelper.Merge("Version|All\r\nWriter Role|Second|Slot|Second::Fetch|Fetched Row\r\n",
                                                               "Version|All\r\nWriter Role|Second|Slot|Second::Sort|Sort Output")));

    [Fact]
    public void A_Remove_Line_Takes_The_Line_It_Names_Out()
        => Assert.Equal(["Field|First|Alpha|Own",
                         "Field|Second|Gamma|Own,Container",
                         "Value|Second|Name",
                         "Container|Fourth|{Value}|#FCF0F0|Database"],
                        GetRuleLines(Merge("Remove|Field|First|Beta", "Remove|Shared|Third")));

    [Fact]
    public void The_Comments_And_Blank_Lines_Of_The_Definition_File_Are_Kept()
        => Assert.Equal(["Version|All", "# Rules"], Merge("Shared|Fifth").Split("\r\n").Take(2));

    [Fact]
    public void A_Remove_Line_For_A_Line_The_Definition_File_Lacks_Is_Refused_With_Its_File_And_Line()
    {
        var exception = Assert.Throws<DefinitionFileException>(() => Merge("Shared|Fifth", "Remove|Shared|Sixth"));

        Assert.Equal((LocalTreeFile.FileName, (int?)3), (exception.Path, exception.LineNumber));
    }

    [Fact]
    public void Saved_Lines_Apply_To_The_Tree_Until_The_File_Is_Cleared()
    {
        var errors = LocalTreeFile.Save(Folder, ["Version|All", $"Field|{ClassName}|{FieldName}|Embed"]);

        var saved = (errors.Count, TraceTreeDefinition.Default.IsEmbedded([ClassName], FieldName), ReadFile());

        LocalTreeFile.Clear(Folder);

        var cleared = (TraceTreeDefinition.Default.IsEmbedded([ClassName], FieldName), ReadFile(), LocalTreeFile.Lines.Count);

        Assert.Equal(((0, true, $"Version|All; Field|{ClassName}|{FieldName}|Embed"), (false, "Version|All", 1)), (saved, cleared));
    }

    [Fact]
    public void A_Local_Line_Overrides_A_Line_Of_The_Definition_File()
    {
        LocalTreeFile.Save(Folder, ["Version|All", "Remove|Shared|BUF"]);

        var removed = TraceTreeDefinition.Default.IsShared(["BUF"]);

        LocalTreeFile.Clear(Folder);

        Assert.Equal((false, true), (removed, TraceTreeDefinition.Default.IsShared(["BUF"])));
    }

    [Fact]
    public void A_File_It_Cannot_Merge_Is_Not_Applied_And_Keeps_Its_Lines()
    {
        var errors = LocalTreeFile.Save(Folder, ["Version|All", $"Field|{ClassName}|{FieldName}|Embed", $"Remove|Shared|{ClassName}"]);

        Assert.Equal((1, false, 3),
                     (errors.Count, TraceTreeDefinition.Default.IsEmbedded([ClassName], FieldName), LocalTreeFile.Lines.Count));
    }

    [Fact]
    public void The_User_File_Still_Applies_Over_The_Local_File()
    {
        LocalTreeFile.Save(Folder, ["Version|All", $"Field|{ClassName}|{FieldName}|Own"]);

        UserTreeFile.Add(Folder, UserTreeFile.GetEmbedLine(ClassName, FieldName));

        Assert.Equal((true, true),
                     (TraceTreeDefinition.Default.IsOwned([ClassName], FieldName),
                      TraceTreeDefinition.Default.IsEmbedded([ClassName], FieldName)));
    }

    [Fact]
    public void An_Error_Names_The_Line_Before_It_Is_Saved()
        => Assert.Contains($"Field|{ClassName}|{FieldName}|Owned",
                           LocalTreeFile.GetError(["Version|All", $"Field|{ClassName}|{FieldName}|Owned"]));

    private static string Merge(params string[] lines)
        => LocalTreeFileHelper.Merge(Definition, string.Join("\r\n", ["Version|All", .. lines]));

    private static List<string> GetRuleLines(string text)
        => [.. text.Split("\r\n").Where(l => l.Length > 0 && !l.StartsWith('#') && !DefinitionFile.IsVersion(l))];

    private string ReadFile() => string.Join("; ", File.ReadAllLines(LocalTreeFile.GetPath(Folder)));
}
