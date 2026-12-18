using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using static InternalsViewer.Query.FullTrace.Tests.Tree.TreeScenarioHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Definitions;

[Trait("Category", "Unit")]
public class TraceTreeDefinitionTests
{
    private const int MaximumParameterCount = 16;

    private static string[] ClassKeys { get; } =
    [
        "Embed", "Own", "Collapse", "Named Value", "Container", "Detach", "Holds", "Sends To", "Class Text", "Align", "List",
        "Reference Value", "Loaded Value", "Read", "Written By", "Hash Table", "Sort Table", "Sort Insert", "Headings", "Record",
        "Hash Row", "Value", "Cached Value", "Type", "HoBt Name", "Object Name", "Jump", "Match", "No Result", "Run Values",
        "Evaluation Stack", "Column Name", "Same Column", "Key Value", "Owner Name", "Value From", "Reference", "Fill Values",
        "Interface", "Shared", "Container Fields", "Bottom Right", "Current Call", "Summary", "Role", "Row Value", "Writer Role",
        "Probe", "Nest"
    ];

    private static HashSet<string> TreeOnlyClasses { get; } =
        ["Prefetch Buffer", "Prefetch Buffer Slot", "Evaluation Stack Slot", "Hash Table Page", "Sort Table Page", "Sort Table Entry"];

    private static HashSet<(string Class, string Field)> TreeOnlyFields { get; } =
        [("CHashWorkfilePartitionGroup", "Partitions"), ("CXCodeInst", "Operands")];

    [Fact]
    public void Every_Shipped_Rule_Names_A_Class_And_Field_Of_The_Layouts()
    {
        var text = DefinitionFile.ReadText(TraceTreeDefinition.FileName);

        var definition = TraceTreeDefinition.Read(new StringReader(text));

        Assert.NotNull(definition);

        var names = EngineLayout.All.SelectMany(l => l.GetStructureNames()).ToHashSet();

        var unknown = new List<string>();

        using var reader = new StringReader(text);

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            var isKnown = columns[0] switch
            {
                "Field" => IsKnownField(names, columns[1], columns[2])
                           || definition.GetLocal([columns[1]], columns[2]) is not null
                           || definition.Calls.Exists(c => c.OwnerClass == columns[1] && c.Field == columns[2])
                           || definition.GetRowValue([columns[1]])?.Label == columns[2]
                           || IsKnownParameter(names, definition, columns[1], columns[2]),
                "Hide" or "Path" => IsKnownClass(names, columns[2]),
                "Local" => IsKnownClass(names, columns[1]) && IsKnownClass(names, columns[3]),
                "Call" => IsKnownClass(names, columns[1]),
                "Parameter" => IsKnownMethod(names, columns[1]) || definition.IsCallerCall(columns[1]),
                var key when ClassKeys.Contains(key) => IsKnownClass(names, columns[1]),
                _ => true
            };

            if (!isKnown)
            {
                unknown.Add(line);
            }
        }

        Assert.Empty(unknown);
    }

    [Fact]
    public void Every_Shipped_Rule_Line_Has_A_Merge_Key_Of_Its_Own()
    {
        var text = DefinitionFile.ReadText(TraceTreeDefinition.FileName);

        var shared = text.Split(["\r\n", "\n"], StringSplitOptions.None)
                         .Where(LocalTreeFile.IsRule)
                         .GroupBy(l => TraceTreeDefinition.GetKey(l))
                         .Where(g => g.Count() > 1)
                         .Select(g => g.Key);

        Assert.Empty(shared);
    }

    [Fact]
    public void A_Parameter_Line_For_A_Function_Pattern_Names_The_Parameter_Of_Every_Function_It_Matches()
    {
        var definition = Rules("Parameter|CQScan*::GetRow|Return|Status|{0:int:names[0=Row;265926=End Of Rowset]}",
                               "Parameter|CQScanTopNew::GetRow|Return|Top Status");

        var sort = definition.GetParameter("CQScanSortNew::GetRow", "Return");

        Assert.Equal(("Status", "End Of Rowset", "Top Status", true),
                     (sort?.Name,
                      sort?.Format?.GetText(EngineLayout.Latest, 265926),
                      definition.GetParameter("CQScanTopNew::GetRow", "Return")?.Name,
                      definition.GetParameter("RowsetNewSS::GetRow", "Return") is null));
    }

    [Fact]
    public void The_Most_Specific_Function_Pattern_Names_A_Parameter()
    {
        var definition = Rules("Parameter|*::GetRow|Return|Any Status", "Parameter|CQScan*::GetRow|Return|Iterator Status");

        Assert.Equal(("Iterator Status", "Any Status"),
                     (definition.GetParameter("CQScanSortNew::GetRow", "Return")?.Name,
                      definition.GetParameter("RowsetNewSS::GetRow", "Return")?.Name));
    }

    [Theory]
    [InlineData("Own")]
    [InlineData("Input")]
    [InlineData("Right")]
    [InlineData("Bottom Right")]
    [InlineData("Collapse")]
    [InlineData("Optional")]
    [InlineData("Embed")]
    [InlineData("Object Link")]
    [InlineData("Copy")]
    [InlineData("Link")]
    [InlineData("No Row")]
    [InlineData("No Fill Line")]
    [InlineData("Origin")]
    public void A_Field_Option_Applies_To_Its_Field_On_Its_Class_And_The_Classes_Derived_From_It(string option)
    {
        var definition = Rules($"Field|TestObject|Test Field|{option}");

        Assert.Equal((true, true, false, false),
                     (HasFieldOption(definition, option, ["TestObject"], "Test Field"),
                      HasFieldOption(definition, option, ["TestDerived", "TestObject"], "Test Field"),
                      HasFieldOption(definition, option, ["TestObject"], "Other Field"),
                      HasFieldOption(definition, option, ["TestOtherObject"], "Test Field")));
    }

    [Theory]
    [InlineData("Own,Right,Origin", "Own", true)]
    [InlineData("Own,Right,Origin", "Right", true)]
    [InlineData("Own,Right,Origin", "Origin", true)]
    [InlineData("Own,Right,Origin", "Collapse", false)]
    [InlineData("Embed,Optional", "Embed", true)]
    [InlineData("Embed,Optional", "Optional", true)]
    [InlineData("Embed,Optional", "Own", false)]
    [InlineData("Own, Collapse", "Collapse", true)]
    public void A_Field_Line_Gives_The_Field_Every_Option_It_Lists_And_No_Other(string options, string option, bool expected)
        => Assert.Equal(expected,
                        HasFieldOption(Rules($"Field|TestObject|Test Field|{options}"), option, ["TestObject"], "Test Field"));

    [Fact]
    public void Two_Lines_For_One_Field_Give_It_The_Options_Of_Both()
    {
        var definition = Rules("Field|TestObject|Test Field|Own", "Field|TestObject|Test Field|Collapse");

        Assert.Equal((true, true),
                     (definition.IsOwned(["TestObject"], "Test Field"), definition.IsCollapsed(["TestObject"], "Test Field")));
    }

    [Theory]
    [InlineData("Position:Left", TraceTreeNodePosition.Left)]
    [InlineData("Position:Right", TraceTreeNodePosition.Right)]
    [InlineData("Position:Split", TraceTreeNodePosition.Split)]
    [InlineData("Position:Bottom", TraceTreeNodePosition.Bottom)]
    [InlineData("Own,Collapse", TraceTreeNodePosition.Bottom)]
    public void A_Position_Rule_Puts_What_Its_Field_Leads_To_On_That_Side_For_Its_Class_And_Derived_Classes(
        string rule,
        TraceTreeNodePosition expected)
    {
        var definition = Rules($"Field|TestObject|Test Field|{rule}");

        Assert.Equal((expected, expected, TraceTreeNodePosition.Bottom),
                     (definition.GetNodePosition(["TestObject"], "Test Field"),
                      definition.GetNodePosition(["TestDerived", "TestObject"], "Test Field"),
                      definition.GetNodePosition(["TestObject"], "Other Field")));
    }

    [Fact]
    public void An_Ordinal_Rule_Gives_The_Row_Of_Its_Field_Its_Number_For_Its_Class_And_Derived_Classes()
    {
        var definition = Rules("Field|TestObject|Test Field|Embed,Ordinal:2");

        Assert.Equal(((int?)2, (int?)2, (int?)null),
                     (definition.GetOrdinal(["TestObject"], "Test Field"),
                      definition.GetOrdinal(["TestDerived", "TestObject"], "Test Field"),
                      definition.GetOrdinal(["TestObject"], "Other Field")));
    }

    [Theory]
    [InlineData("Embed")]
    [InlineData("Own")]
    [InlineData("Collapse")]
    [InlineData("List")]
    [InlineData("Detach")]
    [InlineData("Holds")]
    [InlineData("Reference Value")]
    [InlineData("Loaded Value")]
    [InlineData("Hash Table")]
    [InlineData("Sort Table")]
    [InlineData("Sort Insert")]
    [InlineData("Named Value")]
    [InlineData("Nest")]
    public void A_Class_Option_Applies_To_Its_Class_And_The_Classes_Derived_From_It(string option)
    {
        var definition = Rules($"{option}|TestObject");

        Assert.Equal((true, true, false),
                     (HasClassOption(definition, option, ["TestObject"]),
                      HasClassOption(definition, option, ["TestDerived", "TestObject"]),
                      HasClassOption(definition, option, ["TestOtherObject"])));
    }

    [Theory]
    [InlineData("Skip", "Query Run", true)]
    [InlineData("Skip", null, true)]
    [InlineData("Skip:Query Run", "Query Run", true)]
    [InlineData("Skip:Query Run", "Execution Setup", false)]
    [InlineData("Skip:Query Run", null, false)]
    [InlineData("Collapse Unused", "Query Run", true)]
    [InlineData("Collapse Unused:Query Run", "Query Run", true)]
    [InlineData("Collapse Unused:Query Run", "Execution Setup", false)]
    public void A_Stage_Option_Applies_In_Every_Stage_Or_Only_The_Stage_It_Names(string rule, string? stage, bool expected)
        => Assert.Equal(expected, HasStageOption(Rules($"Field|TestObject|Test Field|{rule}"), rule.Split(':')[0], stage));

    [Theory]
    [InlineData("Execution Setup", true)]
    [InlineData("Query Run", true)]
    [InlineData("Iterator Build", false)]
    public void A_Field_Can_Be_Skipped_In_Several_Named_Stages(string stage, bool expected)
        => Assert.Equal(expected,
                        Rules("Field|TestObject|Test Field|Skip:Execution Setup,Skip:Query Run")
                            .IsSkipped(stage, ["TestObject"], "Test Field"));

    [Theory]
    [InlineData("Field|TestObject|Test Field|On", false)]
    [InlineData("Field|TestObject|Test Field|Value", false)]
    [InlineData("Field|TestObject|Test Field|Own", false)]
    [InlineData("Field|TestObject|Test Field|Position:Right", false)]
    [InlineData("Field|TestObject|Test Field|Optional", true)]
    [InlineData("Field|TestObject|Test Field|Skip:Execution Setup", true)]
    [InlineData("Field|TestObject|Other Field|On", true)]
    [InlineData("Record|TestObject|Test Field", false)]
    [InlineData("Hash Row|TestObject|Test Field", false)]
    [InlineData("Run Values|TestObject|Test Field|Values|Operands", false)]
    [InlineData("Reference|TestObject|Test Field|Operands|Handler|*|All", false)]
    public void In_A_Listed_Stage_A_Field_Starts_Off_Unless_A_Line_Names_It(string line, bool expected)
        => Assert.Equal(expected, Rules("Listed Fields|Query Run", line).IsStartedOff("Query Run", ["TestObject"], "Test Field"));

    [Theory]
    [InlineData("Execution Setup")]
    [InlineData(null)]
    public void Outside_A_Listed_Stage_No_Field_Starts_Off(string? stage)
        => Assert.False(Rules("Listed Fields|Query Run").IsStartedOff(stage, ["TestObject"], "Test Field"));

    [Theory]
    [InlineData("Derived", TraceTreeFieldDisplayType.Table)]
    [InlineData("Base", TraceTreeFieldDisplayType.Embed)]
    [InlineData("Other", null)]
    public void A_Field_Takes_The_Display_Type_Of_Its_Most_Derived_Line(string className, TraceTreeFieldDisplayType? expected)
    {
        var definition = Rules("Field|Base|Test Field|Embed", "Field|Derived|Test Field|Table");

        List<string> classes = className == "Derived" ? ["Derived", "Base"] : [className];

        Assert.Equal(expected, definition.GetDisplayType(classes, "Test Field"));
    }

    [Theory]
    [InlineData("Left", TraceTreeFieldDirection.Left)]
    [InlineData("Right", TraceTreeFieldDirection.Right)]
    [InlineData("Own", null)]
    public void A_Field_Takes_The_Direction_Its_Line_Gives(string rule, TraceTreeFieldDirection? expected)
        => Assert.Equal(expected, Rules($"Field|TestObject|Test Field|{rule}").GetFieldDirection(["TestObject"], "Test Field"));

    [Fact]
    public void A_Class_Lists_Its_Properties_In_The_Order_Of_Their_Lines()
        => Assert.Equal(["Second", "First"],
                        Rules("Field|TestObject|Second|Value", "Field|TestObject|First|Value").GetProperties(["TestObject"]));

    [Fact]
    public void A_Property_Can_Stand_In_For_The_Field_It_Replaces()
    {
        var definition = Rules("Field|TestObject|Count|Value:Count Expression");

        Assert.Equal(("Count", "Count Expression", "Count"),
                     (string.Join(",", definition.GetProperties(["TestObject"])),
                      definition.GetReplaced(["TestObject"], "Count"),
                      definition.GetReplacement(["TestObject"], "Count Expression")));
    }

    [Fact]
    public void A_Field_Marked_Name_From_Names_Its_Object()
        => Assert.Equal("Test Field", Rules("Field|TestObject|Test Field|Name From").GetNameSource(["TestDerived", "TestObject"]));

    [Fact]
    public void A_Nested_Field_Draws_What_It_Leads_To_Inside_Its_Object_Under_Its_Label()
    {
        var definition = Rules("Field|TestObject|Test Field|Nest:Test Label");

        Assert.Equal(("Test Label", (string?)null),
                     (definition.GetNest(["TestObject"], "Test Field"), definition.GetNest(["TestObject"], "Other Field")));
    }

    [Theory]
    [InlineData("Current", null)]
    [InlineData("Current:Values", "Values")]
    public void A_Current_Field_Marks_What_It_Points_At_And_Can_Name_The_List_It_Picks_From(string rule, string? list)
    {
        var definition = Rules($"Field|TestObject|Test Field|{rule}");

        Assert.Equal(("Test Field", list), (definition.GetCurrentField(["TestObject"]), definition.GetCurrentList(["TestObject"])));
    }

    [Fact]
    public void A_Current_Field_Can_Reach_Its_List_Through_Another_Object_And_Name_Where_Each_Element_Starts()
    {
        var definition = Rules("Field|TestObject|Test Field|Current:Test Owner.Values:Test Start");

        var rule = definition.GetCurrentRule(["TestObject"]);

        Assert.Equal(("Test Owner,Values", "Test Start"), (string.Join(",", rule!.ListPath), rule.StartField));
    }

    [Theory]
    [InlineData("Step", null)]
    [InlineData("Step:Other Field", "Other Field")]
    public void A_Step_Field_Steps_Its_Object_And_Can_Name_A_Field_It_Turns_On(string rule, string? turnedOn)
        => Assert.Equal(new TraceTreeDefinition.StepRule("Test Field", turnedOn),
                        Rules($"Field|TestObject|Test Field|{rule}").GetStep(["TestObject"]));

    [Fact]
    public void A_Stack_Field_Gives_The_Stack_Change_Of_Each_Instruction()
        => Assert.Equal("Test Field", Rules("Field|TestObject|Test Field|Stack").GetStackField(["TestObject"]));

    [Fact]
    public void A_Variant_Field_Holds_The_Value_Of_Its_Object()
        => Assert.Equal("Test Field", Rules("Field|TestObject|Test Field|Variant").GetVariantField(["TestObject"]));

    [Fact]
    public void A_Panel_Field_Draws_A_Panel_Named_By_Its_Line_That_Ends_At_The_Field_It_Names()
        => Assert.Equal(new TraceTreeDefinition.PanelRule("Test Output", "Operands"),
                        Rules("Field|TestObject|Test Field|Panel:Test Output:Operands").GetPanel(["TestObject"], "Test Field"));

    [Theory]
    [InlineData("SetValue", true)]
    [InlineData("Copy", true)]
    [InlineData("LoadValue", false)]
    public void An_Output_Field_Marks_An_Output_Where_Its_Value_Matches_A_Pattern(string handler, bool expected)
        => Assert.Equal(expected,
                        Rules("Field|TestObject|Handler|Output:Set*,Output:Copy")
                            .GetOutputs(["TestObject"])
                            .Any(r => r.Field == "Handler" && r.Condition.Matches(handler)));

    [Theory]
    [InlineData("Field|TestObject|Test Field|Embed", "TestTarget")]
    [InlineData("Field|TestObject|Test Field|Nest:Test Label", "TestTarget")]
    [InlineData("Field|TestObject|Test Field|Panel:Test Output:Operands", "TestTarget")]
    [InlineData("Field|TestObject|Test Field|Variant", null)]
    [InlineData("Field|TestObject|Other Field|Embed", null)]
    public void A_Field_Is_Followed_To_Its_Structure_Only_When_A_Line_Names_What_It_Leads_To(string line, string? expected)
    {
        var field = new MemoryField("Test Field", 0x30, 0x290) { Structure = "TestTarget" };

        Assert.Equal(expected, Rules(line).GetLinkField(["TestObject"], field).Target);
    }

    [Fact]
    public void An_Idle_Field_Sits_Idle_On_The_Path_Its_Line_Names()
    {
        var definition = Rules("Field|TestObject|Test Field|Idle:Test Path", "Path|Test Path|TestStatement|Scan.Context.Flag|Yes");

        var path = definition.Paths.Single();

        Assert.Equal(("Test Path", "TestStatement", "Scan.Context.Flag", "Yes"),
                     (definition.GetIdlePath(["TestObject"], "Test Field"), path.Class, string.Join('.', path.FieldPath), path.Value));
    }

    [Fact]
    public void A_Container_Line_Without_A_Style_Starts_A_Plain_Container()
    {
        var definition = Rules("Container|TestObject");

        Assert.Equal((true, new TraceTreeDefinition.ContainerRule(null, null, null), false),
                     (definition.IsContainer(["TestDerived", "TestObject"]),
                      definition.GetContainer(["TestObject"]),
                      definition.IsContainer(["TestOtherObject"])));
    }

    [Theory]
    [InlineData("Container|TestObject|{Value?'Title'}|#FCF0F0|Database", "{Value?'Title'}", "#FCF0F0", "Database")]
    [InlineData("Container|TestObject||#FCF0F0|", null, "#FCF0F0", null)]
    [InlineData("Container|TestObject|Title||", "Title", null, null)]
    public void A_Container_Line_Gives_The_Container_Its_Title_Colour_And_Icon(string line, string? title, string? colour, string? icon)
        => Assert.Equal(new TraceTreeDefinition.ContainerRule(title, colour, icon), Rules(line).GetContainer(["TestObject"]));

    [Fact]
    public void A_Container_Line_With_A_Badge_Gives_The_Container_That_Badge_In_Its_Stage()
    {
        var container = Rules("Container|TestObject|Title|||Test Badge|Execution").GetContainer(["TestObject"]);

        Assert.Equal(("Title", "Test Badge", ObjectStage.Execution),
                     container is { Badge: { } badge } ? (container.Title, badge.Name, badge.Stage) : default);
    }

    [Fact]
    public void A_Hide_Badge_Line_Hides_That_Badge_Only()
    {
        var definition = Rules("Hide Badge|Test Badge");

        Assert.Equal((true, false), (definition.IsBadgeHidden("Test Badge"), definition.IsBadgeHidden("Other Badge")));
    }

    [Theory]
    [InlineData("Hide Badge|")]
    [InlineData("Hide Badge|Test Badge|Execution")]
    public void A_Hide_Badge_Line_It_Cannot_Read_Is_Refused(string line)
        => Assert.Contains(line,
                           Assert.Throws<InvalidDataException>(() => Read($"Version|All\n{line}\n")).Message);

    [Theory]
    [InlineData("Container|TestObject|Title|FCF0F0|Database")]
    [InlineData("Container|TestObject|Title|#FCF0F|Database")]
    [InlineData("Container|TestObject|Title|#FCF0FG|Database")]
    [InlineData("Container|TestObject|Title|#FCF0F0")]
    [InlineData("Container|TestObject|Title")]
    [InlineData("Container|TestObject|Title|||Test Badge")]
    [InlineData("Container|TestObject|Title|||Test Badge|")]
    [InlineData("Container|TestObject|Title|||Test Badge|Nowhere")]
    [InlineData("Container|TestObject|Title||||Execution")]
    public void A_Container_Line_It_Cannot_Read_Is_Refused(string line)
        => Assert.Contains(line,
                           Assert.Throws<InvalidDataException>(() => Read($"Version|All\n{line}\n")).Message);

    [Theory]
    [InlineData("Left Right", "Test Stage", TraceTreeDirection.LeftRight)]
    [InlineData("Top Down", "Test Stage", TraceTreeDirection.TopDown)]
    [InlineData("Left Right", "Other Stage", TraceTreeDirection.TopDown)]
    [InlineData("Left Right", null, TraceTreeDirection.TopDown)]
    public void A_Stage_Is_Laid_Out_In_The_Direction_Its_Line_Names_Or_Top_Down(string direction,
                                                                              string? stage,
                                                                              TraceTreeDirection expected)
        => Assert.Equal(expected, Rules($"Direction|Test Stage|{direction}").GetDirection(stage));

    [Theory]
    [InlineData("Test Stage", TraceTreeNodeType.Iterator, true)]
    [InlineData("Test Stage", TraceTreeNodeType.Statement, false)]
    [InlineData("Other Stage", TraceTreeNodeType.Statement, true)]
    [InlineData(null, TraceTreeNodeType.Statement, true)]
    public void A_Stage_With_Show_Lines_Shows_Only_The_Node_Types_They_Name(string? stage, TraceTreeNodeType nodeType, bool expected)
        => Assert.Equal(expected, Rules("Show|Test Stage|Iterator").IsShown(stage, nodeType));

    [Theory]
    [InlineData("Test Stage", TraceTreeNodeType.Iterator, true)]
    [InlineData("Test Stage", TraceTreeNodeType.Stage, true)]
    [InlineData("Test Stage", TraceTreeNodeType.PlanObject, false)]
    [InlineData("Other Stage", TraceTreeNodeType.PlanObject, true)]
    [InlineData(null, TraceTreeNodeType.PlanObject, true)]
    public void A_Stage_With_Root_Lines_Starts_Only_From_Its_Own_Node_And_The_Node_Types_They_Name(string? stage,
                                                                                                TraceTreeNodeType nodeType,
                                                                                                bool expected)
        => Assert.Equal(expected, Rules("Root|Test Stage|Iterator").IsRoot(stage, nodeType));

    [Fact]
    public void A_Stage_Starts_At_The_Node_Type_Its_Start_Line_Names()
    {
        var definition = Rules("Start|Test Stage|Statement");

        Assert.Equal((TraceTreeNodeType.Statement, (TraceTreeNodeType?)null),
                     (definition.GetStart("Test Stage"), definition.GetStart("Other Stage")));
    }

    [Fact]
    public void A_Level_Line_Sets_The_Level_Of_Its_Node_Type()
        => Assert.Equal(7, Rules("Level|Iterator|7").GetLevel(TraceTreeNodeType.Iterator));

    [Fact]
    public void An_Evaluation_Stack_Line_Names_The_Stack_Program_And_Depth_Fields()
        => Assert.Equal(new TraceTreeDefinition.EvaluationStackRule("Stack", "Program", "Depth"),
                        Rules("Evaluation Stack|TestObject|Stack|Program|Depth").GetEvaluationStack(["TestObject"]));

    [Theory]
    [InlineData("Columns|TestObject|Handler|Operand|Stack", "Handler,Operand,Stack", null)]
    [InlineData("Columns|TestObject|Status|Value|Type|{Value Type}", "Status,Value,Type", "{Value Type}")]
    public void A_Headings_Line_Names_The_Columns_And_Can_Give_The_Third_Its_Text(string line, string headings, string? text)
    {
        var definition = Rules(line);

        Assert.Equal((headings, text),
                     (string.Join(",", definition.GetHeadings(["TestObject"])), definition.GetThirdText(["TestObject"])));
    }

    [Theory]
    [InlineData("Run Values|TestObject|Program|Values|Operands|Direct", "Direct")]
    [InlineData("Run Values|TestObject|Program|Values|Operands", null)]
    public void A_Run_Values_Line_Names_The_Program_Values_And_Operands_Of_An_Executor(string line, string? direct)
        => Assert.Equal(new TraceTreeDefinition.RunValuesRule("Program", "Values", "Operands", direct),
                        Rules(line).GetRunValues(["TestDerived", "TestObject"]));

    [Fact]
    public void A_Cached_Value_Line_Names_The_Status_Reference_And_Value_Fields()
        => Assert.Equal(new TraceTreeDefinition.CachedValueRule("Status", "Reference", "Value"),
                        Rules("Cached Value|TestObject|Status|Reference|Value").GetCachedValue(["TestObject"]));

    [Fact]
    public void A_Same_Column_Line_Names_The_Ordinal_And_Where_The_HoBt_Comes_From()
        => Assert.Equal(new TraceTreeDefinition.ColumnNameRule("Ordinal", "TestBindings", "HoBt Id"),
                        Rules("Same Column|TestBinding|Ordinal|TestBindings|HoBt Id").GetSameColumn(["TestBinding"]));

    [Fact]
    public void A_Type_Line_Names_The_Type_And_Type_Details_Fields()
        => Assert.Equal(("Type", "Type Details"), Rules("Type|TestObject|Type|Type Details").GetTypeFields(["TestObject"]));

    [Fact]
    public void An_Owner_Name_And_A_Value_From_Line_Each_Name_A_Path_Of_Fields()
    {
        var definition = Rules("Owner Name|TestObject|Plan Object.Alias", "Value From|TestObject|Range.Executor.Program");

        Assert.Equal(("Plan Object,Alias", "Range,Executor,Program"),
                     (string.Join(",", definition.GetOwnerName(["TestObject"]) ?? []),
                      string.Join(",", definition.GetValuePath(["TestObject"]) ?? [])));
    }

    [Fact]
    public void Align_Written_By_And_Read_Lines_Each_Give_Their_Class_A_Name()
    {
        var definition = Rules("Align|TestObject|Storage Engine",
                               "Written By|TestObject|TestWriter,TestOtherWriter",
                               "Read|TestObject|Record");

        Assert.Equal(("Storage Engine", "TestWriter,TestOtherWriter", "Record"),
                     (definition.GetAlign(["TestObject"]), definition.GetWriterClass(["TestObject"]), definition.GetRead(["TestObject"])));
    }

    [Theory]
    [InlineData("Record|TestObject|Row", "Row", null, null)]
    [InlineData("Record|TestObject|Buffer|Slot", "Buffer", "Slot", null)]
    [InlineData("Record|TestObject|Buffer|Slot|Non-Leaf Record", "Buffer", "Slot", "Non-Leaf Record")]
    [InlineData("Record|TestObject|Row||Row Record", "Row", null, "Row Record")]
    public void A_Record_Line_Names_The_Field_That_Leads_To_The_Record_And_Can_Name_Its_Slot_And_Its_Row(string line,
                                                                                                    string field,
                                                                                                    string? slot,
                                                                                                    string? name)
        => Assert.Equal(new TraceTreeDefinition.RecordRule(field, slot, name), Rules(line).GetRecord(["TestObject"]));

    [Theory]
    [InlineData("Probe|TestObject|PageRef::SearchPage", null)]
    [InlineData("Probe|TestObject|PageRef::SearchPage|Leaf Search", "Leaf Search")]
    public void A_Probe_Line_Names_The_Function_It_Follows_And_Can_Name_Its_Row(string line, string? name)
    {
        var probe = Rules(line).GetProbe(["TestObject"]);

        Assert.Equal(("PageRef::SearchPage", name), (probe?.Function.Text, probe?.Name));
    }

    [Fact]
    public void A_Sends_To_Line_Makes_Its_Class_A_Sender()
    {
        var definition = Rules("Sends To|TestObject");

        Assert.Equal((true, false), (definition.IsSender(["TestObject"]), definition.IsSender(["TestOtherObject"])));
    }

    [Fact]
    public void A_Sends_To_Line_That_Names_Where_It_Sends_Is_Refused()
        => Assert.Contains("Sends To|TestObject|Test Target",
                           Assert.Throws<InvalidDataException>(() => Read("Version|All\nSends To|TestObject|Test Target\n")).Message);

    [Theory]
    [InlineData(TraceTreeNodeType.LinkedObject, true)]
    [InlineData(TraceTreeNodeType.EmbeddedObject, true)]
    [InlineData(TraceTreeNodeType.Iterator, false)]
    public void A_Class_Text_Names_A_Linked_Or_Embedded_Object_Of_Its_Class(TraceTreeNodeType nodeType, bool expected)
        => Assert.Equal(expected, Rules("Class Text|TestObject|Title|Detail").GetText(nodeType, ["TestObject"]) == ("Title", "Detail"));

    [Fact]
    public void A_Value_Line_Names_The_Field_That_Holds_The_Value_Or_A_Template_For_It()
    {
        var definition = Rules("Value|TestObject|Values", "Value|TestOtherObject|{'NULL'}");

        Assert.Equal(("Values", "NULL"),
                     (string.Join(",", definition.GetValueFields(["TestObject"])),
                      definition.GetValueText(["TestOtherObject"], _ => null)));
    }

    [Theory]
    [InlineData("Fill Values|TestObject|Type Id|0x20|Type Details", "Type Details")]
    [InlineData("Fill Values|TestObject|Type Id|0x20", null)]
    public void A_Fill_Values_Line_Reads_Values_Of_A_Stride_Typed_By_Its_Type_Field(string line, string? details)
        => Assert.Equal(new TraceTreeDefinition.FillValuesRule("Type Id", 0x20, details), Rules(line).GetFillValues(["TestObject"]));

    [Theory]
    [InlineData("Fill|TestObject::Fetch*|0|5", null)]
    [InlineData("Fill|TestObject::Fetch*|0|5|Test Label", "Test Label")]
    public void A_Fill_Line_Names_The_Object_And_Buffer_Slots_Of_The_Functions_Its_Pattern_Picks(string line, string? label)
    {
        var fill = Rules(line).Fills.Single();

        Assert.Equal((true, false, 0, 5, label),
                     (fill.Function.Matches("TestObject::FetchNext"),
                      fill.Function.Matches("TestObject::Close"),
                      fill.ObjectSlot,
                      fill.TargetSlot,
                      fill.Label));
    }

    [Theory]
    [InlineData("TestObject::Fetch", 0x40EC6UL, true)]
    [InlineData("TestObject::Fetch", 0UL, false)]
    [InlineData("TestObject::Close", 0x40EC6UL, false)]
    public void A_No_Fill_Line_Leaves_Out_A_Call_That_Returns_Its_Value(string function, ulong returnValue, bool expected)
        => Assert.Equal(expected, Rules("No Fill|TestObject::Fetch|0x40EC6").IsNoFill(function, returnValue));

    [Fact]
    public void A_Fill_Writer_Line_Names_The_Function_And_The_Caller_That_Writes_Through_It()
    {
        var writer = Rules("Fill Writer|TestCopy|0|TestObject::Send*|0.Client Row").FillWriters.Single();

        Assert.Equal((true, 0, true, new TraceTreeDefinition.FillSlot(0, "Client Row")),
                     (writer.Function.Matches("TestCopy"),
                      writer.TargetSlot,
                      writer.Caller.Matches("TestObject::SendRow"),
                      writer.CallerSlot));
    }

    [Fact]
    public void A_Fill_Inside_Line_Names_The_Function_The_Caller_And_A_Label()
    {
        var fill = Rules("Fill Inside|TestCopy|0|TestObject::Send*|2|Test Label").InsideFills.Single();

        Assert.Equal((true, 0, true, new TraceTreeDefinition.FillSlot(2, null), "Test Label"),
                     (fill.Function.Matches("TestCopy"),
                      fill.TargetSlot,
                      fill.Caller.Matches("TestObject::SendRow"),
                      fill.CallerSlot,
                      fill.Label));
    }

    [Fact]
    public void A_Fill_Within_Line_Matches_The_Function_At_Any_Depth_And_A_Fill_Inside_Line_Only_Directly()
    {
        var fills = Rules("Fill Inside|TestCopy|0|TestObject::Send*|2", "Fill Within|TestCopy|0|TestObject::Read*|0.Row").InsideFills;

        Assert.Equal((true, false, new TraceTreeDefinition.FillSlot(0, "Row")),
                     (fills.Single(f => f.Caller.Matches("TestObject::SendRow")).IsDirect,
                      fills.Single(f => f.Caller.Matches("TestObject::ReadRow")).IsDirect,
                      fills.Single(f => !f.IsDirect).CallerSlot));
    }

    [Fact]
    public void A_Local_Line_Names_The_Owner_Class_The_Field_And_The_Class_Of_The_Stack_Object()
    {
        var definition = Rules("Local|TestManager|Search|TestSearch", "Local|TestManager|Search|TestOtherSearch");

        Assert.Equal((new TraceTreeDefinition.LocalRule("TestManager", "Search", "TestOtherSearch"), true, false),
                     (definition.Locals.Single(),
                      definition.GetLocal(["TestDerivedManager", "TestManager"], "Search") is not null,
                      definition.GetLocal(["TestDerivedManager"], "Search") is not null));
    }

    [Fact]
    public void A_Local_Line_Can_Count_Only_The_Owner_Methods_That_Match_A_Pattern()
    {
        var definition = Rules("Local|TestSession|Page Context|TestPageContext|TestSession::Fetch*", "Local|TestManager|Search|TestSearch");

        var pattern = definition.Locals.Single(l => l.Field == "Page Context").OwnerFunction!.Value;

        Assert.Equal((true, false, true),
                     (pattern.Matches("TestSession::FetchRow"),
                      pattern.Matches("TestSession::ScanRows"),
                      definition.Locals.Single(l => l.Field == "Search").OwnerFunction is null));
    }

    [Theory]
    [InlineData("Fill Writer|TestCopy|0|TestCaller|1.Held Object")]
    [InlineData("Fill Inside|TestCopy|0|TestCaller|1.Held Object|Test Label")]
    public void A_Fill_Caller_Slot_Can_Name_A_Field_Of_Its_Object(string line)
    {
        var definition = Rules(line);

        Assert.Equal(new TraceTreeDefinition.FillSlot(1, "Held Object"),
                     definition.FillWriters.Select(w => w.CallerSlot).Concat(definition.InsideFills.Select(f => f.CallerSlot)).Single());
    }

    [Theory]
    [InlineData("TestType::Compare", 4UL, "Greater Than")]
    [InlineData("OtherType::Compare", 2UL, "Equal")]
    [InlineData("ConvertToText", 0x650000UL, "Style 101")]
    public void A_Match_Line_Formats_The_Field_Of_The_Instruction_Its_Pattern_Picks(string handler, ulong value, string expected)
    {
        var definition = Rules("Match|TestInstruction|Parameter 1|Handler|*::Compare|{0:int:names[1=Less Than;2=Equal;4=Greater Than]}",
                               "Match|TestInstruction|Parameter 1|Handler|Convert*|Style {2:ushort}");

        var rule = definition.GetMatches(["TestInstruction"]).First(r => r.Condition.Matches(handler));

        Assert.Equal(expected, rule.Format.GetText(TestLayout, value));
    }

    [Theory]
    [InlineData("BranchIfTrue", "true \u2192")]
    [InlineData("Jump", "\u2192")]
    [InlineData("LoadValue", null)]
    public void A_Jump_Line_Gives_The_Text_Of_The_Instruction_Its_Pattern_Picks(string handler, string? expected)
    {
        var rules = Rules("Jump|TestInstruction|Parameter 2|Handler|Branch*|true \u2192",
                          "Jump|TestInstruction|Parameter 2|Handler|Jump|\u2192")
            .GetJumps(["TestInstruction"]);

        Assert.Equal((expected, "Parameter 2"), (rules.FirstOrDefault(r => r.Condition.Matches(handler))?.Text, rules[0].Field));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("BranchIfTrue", true)]
    [InlineData("LoadValue", false)]
    public void A_No_Result_Line_Marks_The_Instructions_Its_Pattern_Picks_And_An_Absent_Mark_Marks_The_End(string? handler, bool expected)
        => Assert.Equal(expected,
                        Rules("No Result|TestInstruction|Handler|!", "No Result|TestInstruction|Handler|Branch*")
                            .GetNoResults(["TestInstruction"])
                            .Any(r => r.ConditionField == "Handler" && r.Matches(handler)));

    [Theory]
    [InlineData("LoadValue", true, "Direct Bitmap")]
    [InlineData("StoreValue", false, null)]
    public void A_Reference_Line_Reads_All_Or_The_Remaining_Operands_And_Can_Name_A_Mark(string handler, bool isRemaining, string? mark)
    {
        var rule = Rules("Reference|TestInstruction|Parameter 1|Operands|Handler|Load*|Remaining|Direct Bitmap",
                         "Reference|TestInstruction|Parameter 1|Operands|Handler|Store*|All")
            .GetReferences(["TestInstruction"])
            .First(r => r.Condition.Matches(handler));

        Assert.Equal(("Parameter 1", "Operands", isRemaining, mark), (rule.Field, rule.ArrayField, rule.IsRemaining, rule.MarkField));
    }

    [Theory]
    [InlineData("TestContains", "String,Pattern,Escape")]
    [InlineData("TestLoad", null)]
    [InlineData(null, null)]
    public void An_Arguments_Line_Names_The_Arguments_Of_The_Handlers_Its_Pattern_Picks(string? handler, string? expected)
        => Assert.Equal(expected,
                        Rules("Arguments|*Contains|String,Pattern,Escape").GetArguments(handler) is { } names
                            ? string.Join(",", names)
                            : null);

    [Theory]
    [InlineData("3", "SetMultData (3)")]
    [InlineData("-1", "SetMultData")]
    [InlineData("0", "SetMultData")]
    [InlineData(null, "SetMultData")]
    public void An_Optional_Part_Shows_Only_A_Positive_Count(string? count, string expected)
        => Assert.Equal(expected,
                        TraceTreeDefinition.Format("{Handler}[ ({Count})]", k => k == "Handler" ? "SetMultData" : count));

    [Theory]
    [InlineData("42", "42")]
    [InlineData(null, "Operand 3")]
    public void A_Part_Marked_Absent_Stands_In_For_A_Missing_Value(string? value, string expected)
        => Assert.Equal(expected,
                        TraceTreeDefinition.Format("{Value},{!Value}Operand {Index}", k => k switch
                        {
                            "Value" => value,
                            "Index" => "3",
                            _ => null
                        }));

    [Theory]
    [InlineData("Field|TestObject|Test Field|Owned")]
    [InlineData("Field|TestObject|Test Field|Own:Query Run")]
    [InlineData("Field|TestObject|Test Field|Used")]
    [InlineData("Field|TestObject|Test Field|Position")]
    [InlineData("Field|TestObject|Test Field|Position:Top")]
    [InlineData("Field|TestObject|Test Field|Ordinal")]
    [InlineData("Field|TestObject|Test Field|Ordinal:First")]
    [InlineData("Field|TestObject|Test Field|Ordinal:-1")]
    [InlineData("Field|TestObject|Test Field")]
    [InlineData("Own|TestObject|Test Field")]
    public void A_Field_Rule_It_Cannot_Read_Is_Refused(string line)
        => Assert.Contains(line,
                           Assert.Throws<InvalidDataException>(() => Read($"Version|All\n{line}\n")).Message);

    [Fact]
    public void A_Field_Line_From_The_User_File_Embeds_What_The_Field_Leads_To()
    {
        var definition = ReadUser("Version|All\r\nField|TestUserObject|Test Field|Embed\r\n");

        Assert.Equal((true, false),
                     (definition.IsEmbedded(["TestUserObject"], "Test Field"),
                      TraceTreeDefinition.Default.IsEmbedded(["TestUserObject"], "Test Field")));
    }

    [Fact]
    public void A_User_Line_It_Cannot_Read_Is_Refused_With_Its_File_And_Line()
    {
        var exception = Assert.Throws<DefinitionFileException>(
            () => ReadUser("Version|All\r\nField|TestUserObject|Test Field|Owned\r\n"));

        Assert.Equal(("user.definition.psv", (int?)2), (exception.Path, exception.LineNumber));
    }

    private static bool HasFieldOption(TraceTreeDefinition definition, string option, string[] classes, string field) => option switch
    {
        "Own" => definition.IsOwned(classes, field),
        "Input" => definition.IsInput(classes, field),
        "Right" => definition.IsRight(classes, field),
        "Bottom Right" => definition.IsBottomRight(classes, field),
        "Collapse" => definition.IsCollapsed(classes, field),
        "Optional" => definition.IsOptional(classes, field),
        "Embed" => definition.IsEmbedded(classes, field),
        "Object Link" => definition.IsObjectLink(classes, field),
        "Copy" => definition.IsCopy(classes, field),
        "Link" => definition.IsLinkOnly(classes, field),
        "No Row" => definition.IsFromHeader(classes, field),
        "No Fill Line" => definition.IsFillLineHidden(classes, field),
        "Origin" => definition.IsOrigin(classes, field),
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null)
    };

    private static bool HasClassOption(TraceTreeDefinition definition, string option, string[] classes) => option switch
    {
        "Embed" => definition.IsEmbedded(classes),
        "Own" => definition.IsOwned(classes),
        "Collapse" => definition.IsCollapsed(classes),
        "List" => definition.IsList(classes),
        "Detach" => definition.IsDetached(classes),
        "Holds" => definition.IsHolder(classes),
        "Reference Value" => definition.IsReferenceValue(classes),
        "Loaded Value" => definition.IsLoadedValue(classes),
        "Hash Table" => definition.IsHashTable(classes),
        "Sort Table" => definition.IsSortTable(classes),
        "Sort Insert" => definition.IsSortInsert(classes),
        "Named Value" => definition.IsNamedValue(classes),
        "Nest" => definition.IsNested(classes),
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null)
    };

    [Fact]
    public void A_Caller_Call_Line_Names_The_Calls_Of_The_Functions_It_Matches()
    {
        var definition = Rules("Caller Call|lck_test*|Test Lock", "Caller Call|TestReference::Release|Test Release");

        Assert.Equal((true, "Test Lock", true, "Test Release", false, null),
                     (definition.IsCallerCall("lck_testInternal<0>"),
                      definition.GetCallerCallField("lck_testInternal<0>"),
                      definition.IsCallerCall("TestReference::Release"),
                      definition.GetCallerCallField("TestReference::Release"),
                      definition.IsCallerCall("TestObject::Lock"),
                      definition.GetCallerCallField("TestObject::Lock")));
    }

    [Fact]
    public void Finding_A_Field_Rule_Of_A_Class_Does_Not_Allocate()
    {
        var definition = Rules("Field|TestBase|Value|Embed",
                               "Key Value|TestBase|Inline|Type|Data",
                               "Key Value|TestBase|Pointer|Length|Type|Data|Detail");

        List<string> classes = ["TestObject", "TestBase"];

        Assert.Equal((TraceTreeFieldDisplayType.Embed, "Pointer"),
                     (definition.GetDisplayType(classes, "Value"), definition.GetPointerKeyValue(classes)?.ValueField));

        Assert.Equal(0, AllocationHelper.GetAllocatedBytes(() =>
        {
            definition.GetDisplayType(classes, "Value");

            definition.GetPointerKeyValue(classes);

            definition.GetWriterRoleLengths(classes);
        }));
    }

    private static bool HasStageOption(TraceTreeDefinition definition, string option, string? stage) => option switch
    {
        "Skip" => definition.IsSkipped(stage, ["TestObject"], "Test Field"),
        "Collapse Unused" => definition.IsCollapseUnusedField(stage, ["TestObject"], "Test Field"),
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null)
    };

    private static TraceTreeDefinition Read(string text) => TraceTreeDefinition.Read(new StringReader(text));

    private static TraceTreeDefinition ReadUser(string text)
        => TraceTreeDefinition.Read([], DefinitionReader.GetLines("user.definition.psv", text));

    private static bool IsKnownClass(HashSet<string> names, string className)
        => className.Contains('*') || TreeOnlyClasses.Contains(className) || names.Contains(className);

    private static bool IsKnownMethod(HashSet<string> names, string function)
        => SymbolHelper.FindClassMethodSeparator(function) is >= 0 and var separator && IsKnownClass(names, function[..separator]);

    private static bool IsKnownParameter(HashSet<string> names, TraceTreeDefinition definition, string function, string field)
        => IsKnownMethod(names, function)
           && Enumerable.Range(1, MaximumParameterCount)
                        .Select(n => $"{n}")
                        .Append("Return")
                        .Any(p => definition.GetParameter(function, p)?.Name == field);

    private static bool IsKnownField(HashSet<string> names, string className, string field)
        => IsKnownClass(names, className)
           && (className.Contains('*')
               || TreeOnlyFields.Contains((className, field))
               || EngineLayout.All.Any(l => l.GetFields(className).Exists(f => f.Name == field)));
}
