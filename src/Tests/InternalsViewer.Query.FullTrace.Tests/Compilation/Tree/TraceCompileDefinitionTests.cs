using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree;

[Trait("Category", "Unit")]
public class TraceCompileDefinitionTests
{
    [Theory]
    [InlineData("Execution Setup")]
    [InlineData("Plan Objects")]
    [InlineData(null)]
    public void A_Prefetch_Follows_Its_Storage_Reference_In_Every_Stage(string? stage)
        => Assert.False(TraceCompileDefinition.Default.IsSkipped(stage, ["CValRefPrefetch"], "Storage Reference"));

    [Fact]
    public void A_Prefetch_Takes_Its_Name_From_Its_Storage_Reference()
        => Assert.Equal("Storage Reference", TraceCompileDefinition.Default.GetNameSource(["CValRefPrefetch"]));

    [Theory]
    [InlineData("Execution Setup", TraceCompileDirection.LeftRight)]
    [InlineData("Plan Objects", TraceCompileDirection.LeftRight)]
    [InlineData("Iterator Build", TraceCompileDirection.LeftRight)]
    [InlineData("Query Run", TraceCompileDirection.LeftRight)]
    [InlineData("Parse", TraceCompileDirection.TopDown)]
    [InlineData(null, TraceCompileDirection.TopDown)]
    public void A_Stage_Is_Laid_Out_In_The_Direction_Its_Rule_Names(string? stage, TraceCompileDirection expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.GetDirection(stage));

    [Theory]
    [InlineData("CQScanProfileNew", true)]
    [InlineData("CQScanLightProfileNew", true)]
    [InlineData("CQScanTopNew", false)]
    public void A_Profiling_Iterator_Wraps_The_Iterator_It_Times(string className, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsWrapper([className], "Inputs"));

    [Theory]
    [InlineData("CQScanProfileNew", true)]
    [InlineData("CQScanLightProfileNew", true)]
    [InlineData("CQScanTopNew", false)]
    public void A_Profiling_Iterator_Starts_An_Operator_Container(string className, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsContainer([className]));

    [Theory]
    [InlineData("CQScanProfileNew", "Inputs", true)]
    [InlineData("CQScanLightProfileNew", "Inputs", true)]
    [InlineData("CQScanRowsetNew", "Prefetch Buffer", true)]
    [InlineData("CQScanRowsetNew", "Row Bindings", false)]
    public void An_Operator_Container_Holds_The_Iterator_And_Its_Prefetch_Buffer(string className, string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsContainerField([className], field));

    [Theory]
    [InlineData("CQScanRowsetNew", "Prefetch Buffer", true)]
    [InlineData("CXStmtQuery", "Output Executor", true)]
    [InlineData("CQScanRowsetNew", "Rowset", false)]
    public void An_Object_Owns_What_It_Builds_But_Not_What_It_Reads(string className, string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsOwned([className], field));

    [Theory]
    [InlineData("SetMultData", true)]
    [InlineData("GetDataFromXvar", false)]
    public void An_Instruction_That_Sets_Data_Writes_An_Output(string handler, bool expected)
        => Assert.Equal(expected,
                        TraceCompileDefinition.Default.GetOutputs(["CXCodeInst"])
                                              .Any(r => r.Field == "Handler" && r.Condition.Matches(handler)));

    [Fact]
    public void A_Rowset_Fetch_Fills_The_Buffer_It_Is_Handed()
        => Assert.Contains(TraceCompileDefinition.Default.Fills,
                           r => r.Function.Matches("RowsetNewSS::FetchNextRow") && (r.ObjectSlot, r.TargetSlot) == (0, 5));

    [Fact]
    public void A_Direct_Select_Scan_Owns_Its_Client_Row_And_Copies_Its_Buffer_Into_It()
        => Assert.True(TraceCompileDefinition.Default.IsOwned(["CQScanRowsetNew"], "Client Row")
                       && TraceCompileDefinition.Default.Fills.Any(r => r.Function.Matches("CValOdsRow::SetDataX")
                                                                        && (r.ObjectSlot, r.TargetSlot) == (2, 0)));

    [Fact]
    public void The_Output_Format_Lists_The_Columns_Its_Source_Fills()
        => Assert.True(TraceCompileDefinition.Default.IsOwned(["CFmtTds"], "Column Metadata")
                       && TraceCompileDefinition.Default.Fills.Any(r => r.Function.Matches("CColMetaData::CCols")
                                                                        && (r.ObjectSlot, r.TargetSlot) == (1, 0)));

    [Fact]
    public void An_Output_Column_Reads_Its_Value_From_A_Variant_Array()
        => Assert.Equal(new TraceCompileDefinition.FillValuesRule("Type Id", 0x20),
                        TraceCompileDefinition.Default.GetFillValues(["COneColMD"]));

    [Theory]
    [InlineData("3", "SetMultData (3)")]
    [InlineData("-1", "SetMultData")]
    [InlineData("0", "SetMultData")]
    [InlineData(null, "SetMultData")]
    public void An_Optional_Part_Shows_Only_A_Positive_Count(string? count, string expected)
        => Assert.Equal(expected,
                        TraceCompileDefinition.Format("{Handler}[ ({Count})]", k => k == "Handler" ? "SetMultData" : count));

    [Fact]
    public void The_Row_Sent_To_The_Client_Hangs_From_The_Stage()
        => Assert.True(TraceCompileDefinition.Default.IsDetached(["CColMetaDataCached"]));

    [Fact]
    public void A_Rowset_Is_Named_Through_Its_Scans_Plan_Object()
        => Assert.Equal(["Plan Object", "Table Alias"], TraceCompileDefinition.Default.GetOwnerName(["RowsetNewSS"]));

    [Theory]
    [InlineData("Iterator Build", false)]
    [InlineData("Query Run", true)]
    public void The_Statement_Leads_To_Its_Output_Program_Until_The_Output_Executor_Does(string stage, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsSkipped(stage, ["CStmtSelect"], "Output Program"));

    [Fact]
    public void A_Seek_Owns_The_Executor_That_Works_Out_Its_Range()
        => Assert.True(TraceCompileDefinition.Default.IsOwned(["CQScanRangeNew"], "Range Enumerator")
                       && TraceCompileDefinition.Default.IsOwned(["CRangeEnumeratorSingle"], "Executor"));

    [Theory]
    [InlineData("CXStmtSelect", "Output Executor")]
    [InlineData("CStmtSelect", "Output Program")]
    public void A_Statement_Output_Is_A_Panel_That_Ends_At_The_Operands(string className, string field)
        => Assert.Equal(("Output", "Operands"),
                        TraceCompileDefinition.Default.GetPanel([className], field) is { } panel ? (panel.Name, panel.EndField) : default);

    [Fact]
    public void Rowsets_Line_Up_In_The_Storage_Engine_Column()
        => Assert.Equal("Storage Engine", TraceCompileDefinition.Default.GetAlign(["RowsetNewSS"]));

    [Fact]
    public void An_Executor_Is_A_Hat_Over_The_Program_It_Runs()
        => Assert.True(TraceCompileDefinition.Default.IsWrapper(["CEsExec"], "Program"));

    [Fact]
    public void A_Scan_Row_Bindings_Start_Folded()
        => Assert.True(TraceCompileDefinition.Default.IsFolded(["CQScanRowsetNew"], "Row Bindings"));

    [Fact]
    public void An_Iterator_Brings_In_Its_Compiled_Expressions()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.True(definition.GetLevel(TraceCompileNodeType.CompiledExpression) > definition.GetLevel(TraceCompileNodeType.Iterator));
    }

    [Fact]
    public void Execution_Setup_Starts_From_The_Iterators_Not_The_Plan_Objects()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.Equal((true, false), (definition.IsRoot("Execution Setup", TraceCompileNodeType.Iterator),
                                     definition.IsShown("Execution Setup", TraceCompileNodeType.PlanObject)));
    }

    [Fact]
    public void A_Top_Iterator_Shows_Its_Count_In_Place_Of_The_Expression()
    {
        var definition = TraceCompileDefinition.Default;

        string[] classes = ["CQScanTopNew"];

        Assert.Equal(("Top Count, Rows Remaining", "Top Count Expression", "Top Count"),
                     (string.Join(", ", definition.GetProperties(classes)),
                      definition.GetReplaced(classes, "Top Count"),
                      definition.GetReplacement(classes, "Top Count Expression")));
    }

    [Fact]
    public void An_Executor_Runs_Its_Program_With_Its_Input_Values()
    {
        var definition = TraceCompileDefinition.Default;

        var rule = definition.GetRunValues(["CEsExec"]);

        Assert.Equal(("Program", "Input Values", "Operands", true),
                     (rule?.ProgramField, rule?.ValuesField, rule?.OperandsField, definition.IsLinkOnly(["CValConstXVar"], "Value")));
    }

    [Theory]
    [InlineData("CQScanProfileNew::GetRow", true)]
    [InlineData("CQScanTopNew::GetRow", true)]
    [InlineData("CQueryScan::GetRow", false)]
    [InlineData("CQScanTopNew::Open", false)]
    public void An_Iterator_GetRow_Returns_A_Row(string symbol, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsRowCall(symbol));

    [Fact]
    public void An_In_Row_Value_Links_To_The_Rowset_It_Reads()
        => Assert.True(TraceCompileDefinition.Default.IsLinkOnly(["CValSSInRow"], "Rowset"));

    [Theory]
    [InlineData("42", "42")]
    [InlineData(null, "Operand 3")]
    public void A_Part_Marked_Absent_Stands_In_For_A_Missing_Value(string? value, string expected)
        => Assert.Equal(expected,
                        TraceCompileDefinition.Format("{Value},{!Value}Operand {Index}", k => k switch
                        {
                            "Value" => value,
                            "Index" => "3",
                            _ => null
                        }));

    [Fact]
    public void An_Instruction_List_Is_A_Table_With_Handler_Operand_And_Stack_Columns()
        => Assert.Equal(("Handler,Operand,Stack", "Count"),
                        (string.Join(",", TraceCompileDefinition.Default.GetHeadings(["CXCodeInst"])),
                         TraceCompileDefinition.Default.GetStackField(["CXCodeInst"])));

    [Fact]
    public void An_Executor_Marks_The_Instruction_It_Is_Running()
        => Assert.Equal("Current Instruction", TraceCompileDefinition.Default.GetCurrentField(["CEsExec"]));

    [Fact]
    public void An_In_Row_Value_Is_Named_By_Its_Reference_And_Lists_The_Record_It_Read()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.Equal((true, "Record", false),
                     (definition.IsReferenceValue(["CValSSInRow"]),
                      definition.GetRead(["CValSSInRow"]),
                      definition.IsReferenceValue(["CValHash"])));
    }

    [Theory]
    [InlineData("BlContainsStrStr", "String,Pattern,Escape")]
    [InlineData("StrLikeRangeStartStr", "Pattern,Escape")]
    [InlineData("GetData", null)]
    [InlineData(null, null)]
    public void A_Handler_Names_The_Arguments_It_Takes(string? handler, string? expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.GetArguments(handler) is { } names ? string.Join(",", names) : null);

    [Fact]
    public void Parameterization_Shows_The_Expression_Tree()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.Equal((true, false), (definition.IsShown("Parameterization", TraceCompileNodeType.Expression),
                                     definition.IsShown("Parameterization", TraceCompileNodeType.Statement)));
    }
}
