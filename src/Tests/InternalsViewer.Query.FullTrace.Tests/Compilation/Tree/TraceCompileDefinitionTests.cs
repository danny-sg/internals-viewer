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
    [InlineData("CQScanRowsetNew", "Prefetch Buffer", true)]
    [InlineData("CEsExec", "Program", true)]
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
    public void A_Rowset_Is_Named_Through_Its_Scans_Plan_Object()
        => Assert.Equal(["Plan Object", "Table Alias"], TraceCompileDefinition.Default.GetOwnerName(["RowsetNewSS"]));

    [Theory]
    [InlineData("Iterator Build", false)]
    [InlineData("Query Run", true)]
    public void The_Statement_Leads_To_Its_Output_Program_Until_The_Output_Executor_Does(string stage, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsSkipped(stage, ["CXStmtSelect"], "Statement"));

    [Fact]
    public void A_Seek_Owns_The_Executor_That_Works_Out_Its_Range()
        => Assert.True(TraceCompileDefinition.Default.IsOwned(["CQScanRangeNew"], "Range Enumerator")
                       && TraceCompileDefinition.Default.IsOwned(["CRangeEnumeratorSingle"], "Executor"));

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
    public void An_Instruction_List_Is_A_Table_With_Handler_And_Operand_Columns()
        => Assert.Equal("Handler,Operand", string.Join(",", TraceCompileDefinition.Default.GetHeadings(["CXCodeInst"])));

    [Fact]
    public void An_Executor_Marks_The_Instruction_It_Is_Running()
        => Assert.Equal("Current Instruction", TraceCompileDefinition.Default.GetCurrentField(["CEsExec"]));

    [Fact]
    public void Parameterization_Shows_The_Expression_Tree()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.Equal((true, false), (definition.IsShown("Parameterization", TraceCompileNodeType.Expression),
                                     definition.IsShown("Parameterization", TraceCompileNodeType.Statement)));
    }
}
