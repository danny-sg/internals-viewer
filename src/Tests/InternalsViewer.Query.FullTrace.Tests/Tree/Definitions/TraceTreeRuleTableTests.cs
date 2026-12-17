using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Definitions;

[Trait("Category", "Unit")]
public sealed class TraceTreeRuleTableTests
{
    private const string Definition = "Version|All\r\n"
                                      + "Field|First|Alpha|Own,Right\r\n"
                                      + "Shared|Second\r\n"
                                      + "Container|Third|{Value}|#FCF0F0|Database\r\n";

    private const string VersionLine = "Version|All";

    [Fact]
    public void Setting_The_Rules_Of_A_Field_Writes_A_Field_Line()
        => Assert.Equal([VersionLine, "Field|First|Alpha|Own,Right,Container"],
                        Create().SetFieldRules("First", "Alpha", ["Own", "Right", "Container"]));

    [Fact]
    public void Setting_The_Rules_Of_A_Field_Replaces_Its_Local_Line()
        => Assert.Equal([VersionLine, "Shared|Fourth", "Field|First|Alpha|Embed"],
                        Create(VersionLine, "Shared|Fourth", "Field|First|Alpha|Own").SetFieldRules("First", "Alpha", ["Embed"]));

    [Fact]
    public void Setting_The_Rules_The_Definition_File_Has_Removes_The_Local_Line()
        => Assert.Equal([VersionLine],
                        Create(VersionLine, "Field|First|Alpha|Own").SetFieldRules("First", "Alpha", ["Right", "Own"]));

    [Fact]
    public void Clearing_The_Rules_Of_A_Defined_Field_Writes_A_Remove_Line()
        => Assert.Equal([VersionLine, "Remove|Field|First|Alpha"], Create().SetFieldRules("First", "Alpha", []));

    [Fact]
    public void Clearing_The_Rules_Of_A_New_Field_Removes_Its_Local_Line()
        => Assert.Equal([VersionLine], Create(VersionLine, "Field|First|Beta|Own").SetFieldRules("First", "Beta", []));

    [Fact]
    public void Turning_Off_A_Class_Rule_Of_The_Definition_File_Writes_A_Remove_Line()
        => Assert.Equal([VersionLine, "Remove|Container|Third"], Create().SetClassRule("Container", "Third", false));

    [Fact]
    public void Turning_On_A_Class_Rule_The_Definition_File_Has_Removes_The_Local_Line()
        => Assert.Equal([VersionLine], Create(VersionLine, "Remove|Shared|Second").SetClassRule("Shared", "Second", true));

    [Fact]
    public void Turning_On_A_New_Class_Rule_Writes_Its_Line()
        => Assert.Equal([VersionLine, "Container Fields|Second"], Create().SetClassRule("Container Fields", "Second", true));

    [Fact]
    public void The_Rules_Read_The_Local_Lines_Over_The_Definition_File()
    {
        var table = Create(VersionLine, "Field|First|Alpha|Embed", "Remove|Shared|Second", "Detach|Third");

        Assert.Equal(("Embed", false, true, true, true, false),
                     (string.Join(',', table.GetFieldRules("First", "Alpha") ?? []),
                      table.HasClassRule("Shared", "Second"),
                      table.HasClassRule("Detach", "Third"),
                      table.HasClassRule("Container", "Third"),
                      table.IsLocalClassRule("Shared", "Second"),
                      table.IsLocalClassRule("Container", "Third")));
    }

    [Fact]
    public void A_Field_Without_A_Line_Has_No_Rules()
        => Assert.Null(Create().GetFieldRules("First", "Beta"));

    [Fact]
    public void Removing_A_Local_Line_Keeps_The_Others()
        => Assert.Equal([VersionLine, "Detach|Third"],
                        Create(VersionLine, "Shared|Fourth", "Detach|Third").RemoveLocalLine("Shared|Fourth"));

    [Fact]
    public void Every_Field_Option_Is_A_Rule_The_Definition_Reads()
        => Assert.All(TraceTreeRuleTable.FieldOptions,
                      o => Assert.Null(LocalTreeFile.GetError([VersionLine, $"Field|RuleTableTestObject|Test Key|{o}"])));

    [Fact]
    public void Every_Class_Rule_Is_A_Rule_The_Definition_Reads()
        => Assert.All(TraceTreeRuleTable.ClassRules,
                      r => Assert.Null(LocalTreeFile.GetError([VersionLine, $"{r}|RuleTableTestObject"])));

    [Fact]
    public void Every_Position_Is_A_Rule_The_Definition_Reads()
        => Assert.All(TraceTreeRuleTable.Positions,
                      p => Assert.Equal(p, TraceTreeRuleTable.GetPosition(TraceTreeRuleTable.GetPositionRule(p))));

    [Fact]
    public void A_Rule_That_Is_Not_A_Position_Has_No_Position()
        => Assert.Equal((TraceTreeNodePosition?)null, TraceTreeRuleTable.GetPosition("Own"));

    private static TraceTreeRuleTable Create(params string[] local)
        => new(TraceTreeRuleTable.GetDefinitionRules(DefinitionReader.GetLines(string.Empty, Definition)), [.. local]);
}
