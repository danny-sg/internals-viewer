using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree.Definitions;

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
    public void A_Profiling_Iterator_Keeps_The_Iterator_It_Times_In_Its_Container(string className, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsContainerField([className], "Inputs"));

    [Theory]
    [InlineData("CQScanProfileNew", true)]
    [InlineData("CQScanLightProfileNew", true)]
    [InlineData("CQScanTopNew", false)]
    public void A_Profiling_Iterator_Starts_An_Operator_Container(string className, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsContainer([className]));

    [Fact]
    public void A_Rowset_Starts_A_Pale_Red_Storage_Engine_Container_Headed_By_Its_Name_And_A_Database_Icon()
        => Assert.Equal(new TraceCompileDefinition.ContainerRule("{Value?'Rowset'}", "#FCF0F0", "Database"),
                        TraceCompileDefinition.Default.GetContainer(["RowsetNewSS"]));

    [Fact]
    public void An_Operator_Container_Has_No_Title_Colour_Or_Icon_Of_Its_Own()
        => Assert.Equal(new TraceCompileDefinition.ContainerRule(null, null, null),
                        TraceCompileDefinition.Default.GetContainer(["CQScanProfileNew"]));

    [Theory]
    [InlineData("RowsetNewSS", "Data Set Session", true)]
    [InlineData("RowsetNewSS", "Row", true)]
    [InlineData("RowsetNewSS", "Predicate", true)]
    [InlineData("IndexDataSetSession", "Row Scanner", true)]
    [InlineData("IndexRowScanner", "Key Range", true)]
    [InlineData("RowsetNewSS", "First Accessor", false)]
    public void A_Rowset_Container_Holds_Its_Session_Row_Scanner_Key_Range_And_Row(string className, string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsContainerField([className], field));

    [Theory]
    [InlineData("Container|RowsetNewSS|Rowset|FCF0F0|Database")]
    [InlineData("Container|RowsetNewSS|Rowset|#FCF0F|Database")]
    [InlineData("Container|RowsetNewSS|Rowset|#FCF0FG|Database")]
    [InlineData("Container|RowsetNewSS|Rowset|#FCF0F0")]
    [InlineData("Container|RowsetNewSS|Rowset")]
    public void A_Container_Line_It_Cannot_Read_Is_Refused(string line)
        => Assert.Contains(line,
                           Assert.Throws<InvalidDataException>(() => TraceCompileDefinition.Read(new StringReader($"Version|All\n{line}\n")))
                                 .Message);

    [Theory]
    [InlineData("CQScanRowsetNew", "Row Bindings", true)]
    [InlineData("CStmtSelect", "Output Format", true)]
    [InlineData("RowsetNewSS", "First Accessor", true)]
    [InlineData("RowsetNewSS", "Last Accessor", true)]
    [InlineData("CQScanRowsetNew", "Rowset", false)]
    public void Some_Fields_Start_Off_Until_They_Are_Turned_On(string className, string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsOptional([className], field));

    [Fact]
    public void An_Executor_Steps_Between_Its_Instructions_And_Turns_On_Its_Evaluation_Stack()
        => Assert.Equal(new TraceCompileDefinition.StepRule("Current Instruction", "Evaluation Stack"),
                        TraceCompileDefinition.Default.GetStep(["CEsExec"]));

    [Fact]
    public void An_Executor_Lists_The_Evaluation_Stack_Of_Its_Program()
        => Assert.Equal(new TraceCompileDefinition.EvaluationStackRule("Evaluation Stack", "Program", "Maximum Stack Depth"),
                        TraceCompileDefinition.Default.GetEvaluationStack(["CEsExec"]));

    [Fact]
    public void A_Stack_Value_Shows_Its_Type_In_The_Third_Column()
        => Assert.Equal(("Status,Value,Type", "{Value Type}"),
                        (string.Join(",", TraceCompileDefinition.Default.GetHeadings(["Evaluation Stack Slot"])),
                         TraceCompileDefinition.Default.GetThirdText(["Evaluation Stack Slot"])));

    [Theory]
    [InlineData("Query Run", "PageContext", "Page Handle", true)]
    [InlineData("Query Run", "BTreeRow", "Page Context", false)]
    [InlineData("Query Run", "PageContext", "Buffer", false)]
    [InlineData("Query Run", "CQScanNew", "Inputs", false)]
    [InlineData("Query Run", "CEsExec", "Program", false)]
    [InlineData("Query Run", "CXCodeInst", "Parameter 1", false)]
    [InlineData("Query Run", "CValHash", "Partition", false)]
    [InlineData("Query Run", "CRangeEnumeratorMult", "Ranges", false)]
    [InlineData("Query Run", "HeapFragment", "Row Lock Owner", false)]
    [InlineData("Query Run", "PageContext", "Lock Owner", false)]
    [InlineData("Query Run", "LockOwner", "Lock", false)]
    [InlineData("Query Run", "LockOwner", "Transaction", true)]
    [InlineData("Query Run", "HeapRowObject", "Primary", false)]
    [InlineData("Query Run", "HeapFragment", "Page Handle", false)]
    [InlineData("Query Run", "PageHandle", "Buffer", false)]
    [InlineData("Query Run", "BUF", "Latch State", false)]
    [InlineData("Execution Setup", "BTreeRow", "Page Context", false)]
    [InlineData(null, "BTreeRow", "Page Context", false)]
    public void In_A_Listed_Stage_A_Field_Starts_Off_Unless_A_Line_Names_It(string? stage, string className, string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsStartedOff(stage, [className], field));

    [Fact]
    public void A_Lock_Lists_Every_Value_It_Holds()
        => Assert.Equal(["Resource Type", "Database Id", "Resource 0", "Resource 1", "Resource 2", "Granted Mode"],
                        TraceCompileDefinition.Default.GetProperties(["Lock"]));

    [Fact]
    public void A_Lock_Is_Drawn_Inside_Its_Lock_Owner()
        => Assert.Equal("Lock", TraceCompileDefinition.Default.GetNest(["LockOwner"], "Lock"));

    [Fact]
    public void A_Page_Handle_Is_Drawn_Inside_Its_Heap_Fragment_And_Both_Fragments_Inside_Their_Heap_Row()
        => Assert.Equal(("Page Handle", true, true),
                        (TraceCompileDefinition.Default.GetNest(["HeapFragment"], "Page Handle"),
                         TraceCompileDefinition.Default.IsEmbedded(["HeapRowObject"], "Primary"),
                         TraceCompileDefinition.Default.IsEmbedded(["HeapRowObject"], "Secondary")));

    [Fact]
    public void A_Heap_Session_Embeds_Its_Row_Scanner_Heap_Row_Execution_Context_And_HoBt_Access()
        => Assert.Equal([true, true, true, true],
                        new[] { "Row Scanner", "Heap Row", "Execution Context", "HoBt Access" }
                            .Select(f => TraceCompileDefinition.Default.IsEmbedded(["HeapDataSetSession", "DatasetSession"], f)));

    [Fact]
    public void An_Index_Session_Embeds_Its_Row_Factory_And_Its_Row_Scanner_Embeds_Its_Row()
        => Assert.Equal((true, true),
                        (TraceCompileDefinition.Default.IsEmbedded(["IndexDataSetSession", "DatasetSession"], "Row Factory"),
                         TraceCompileDefinition.Default.IsEmbedded(["IndexRowScanner"], "Row")));

    [Theory]
    [InlineData("BTreeMgr")]
    [InlineData("PageContext")]
    [InlineData("PageHandle")]
    public void A_Buffer_Is_Drawn_Inside_The_Object_That_Holds_It(string className)
        => Assert.True(TraceCompileDefinition.Default.IsEmbedded([className], "Buffer"));

    [Theory]
    [InlineData("IAM Page")]
    [InlineData("PFS Page")]
    public void A_Page_Scanner_Draws_The_Buffer_Of_Each_Allocation_Page_Inside_Itself(string field)
        => Assert.True(TraceCompileDefinition.Default.IsEmbedded(["AllocationOrderPageScanner"], field));

    [Fact]
    public void An_Index_Session_Embeds_Its_Lookup_Row_And_A_Fetch_By_Key_Embeds_Its_Range_Arguments()
        => Assert.Equal((true, true),
                        (TraceCompileDefinition.Default.IsEmbedded(["IndexDataSetSession", "DatasetSession"], "Lookup Row"),
                         TraceCompileDefinition.Default.IsEmbedded(["CValFetchByKey"], "Range Arguments")));

    [Fact]
    public void An_Embedded_Field_Is_Followed_Only_When_A_Line_Names_What_It_Leads_To()
    {
        var first = new MemoryField("Primary", 0x30, 0x290) { Structure = "HeapFragment" };

        var second = first with { Name = "Secondary", Offset = 0x2C0 };

        var variant = new MemoryField("Value", 0x10, 0x20) { Structure = "CXVariant" };

        Assert.Equal(("HeapFragment", "HeapFragment", (string?)null),
                     (TraceCompileDefinition.Default.GetLinkField(["HeapRowObject"], first).Target,
                      TraceCompileDefinition.Default.GetLinkField(["HeapRowObject"], second).Target,
                      TraceCompileDefinition.Default.GetLinkField(["CValEsConstXVar"], variant).Target));
    }

    [Fact]
    public void A_Buffer_Lists_Its_Page_Then_Its_Latch_State()
        => Assert.Equal(["Page", "Latch State"], TraceCompileDefinition.Default.GetProperties(["BUF"]));

    [Fact]
    public void A_Hash_Partition_Lists_Only_Its_Row_Count()
        => Assert.Equal(["Row Count"], TraceCompileDefinition.Default.GetProperties(["CHashWorkfilePartitionInstance"]));

    [Theory]
    [InlineData("CValSSTable", true)]
    [InlineData("CValConstXVar", false)]
    public void A_Table_Value_Read_In_Place_Holds_The_Value(string className, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsHolder([className]));

    [Theory]
    [InlineData("CQScanProfileNew", "Inputs", true)]
    [InlineData("CQScanLightProfileNew", "Inputs", true)]
    [InlineData("CQScanRowsetNew", "Prefetch Buffer", true)]
    [InlineData("CQScanRowsetNew", "Row Bindings", false)]
    [InlineData("CRangeEnumeratorSingle", "Range Interval", true)]
    [InlineData("CRangeEnumeratorMult", "Ranges", true)]
    [InlineData("CValSetRange", "Range Interval", true)]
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
    public void A_Top_N_Rowset_Fills_The_Buffer_It_Is_Handed_From_The_Record_Its_Row_Points_At()
        => Assert.Equal((true, "Row"),
                        (TraceCompileDefinition.Default.Fills.Any(r => r.Function.Matches("RowsetTopN::GetData")
                                                                       && (r.ObjectSlot, r.TargetSlot) == (0, 3)),
                         TraceCompileDefinition.Default.GetRecord(["RowsetTopN"])?.Field));

    [Fact]
    public void A_Sorted_Rowset_Fills_The_Buffer_It_Is_Handed_From_The_Record_Its_Row_Points_At()
        => Assert.Equal((true, "Row"),
                        (TraceCompileDefinition.Default.Fills.Any(r => r.Function.Matches("RowsetSorted::GetData")
                                                                       && (r.ObjectSlot, r.TargetSlot) == (0, 3)),
                         TraceCompileDefinition.Default.GetRecord(["RowsetSorted"])?.Field));

    [Theory]
    [InlineData(0x40EC6UL, true)]
    [InlineData(0UL, false)]
    public void A_Rowset_Fetch_That_Finds_No_More_Rows_Is_Not_A_Fill(ulong returnValue, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsNoFill("RowsetNewSS::FetchNextRow", returnValue));

    [Fact]
    public void A_Direct_Select_Scan_Hides_Its_Client_Row_While_The_Query_Runs()
        => Assert.Equal((true, true, false),
                        (TraceCompileDefinition.Default.IsOwned(["CQScanRowsetNew"], "Client Row"),
                         TraceCompileDefinition.Default.IsSkipped("Query Run", ["CQScanRowsetNew"], "Client Row"),
                         TraceCompileDefinition.Default.Fills.Any(r => r.Function.Matches("CValOdsRow::SetDataX"))));

    [Fact]
    public void A_Direct_Select_Copies_Its_Scan_Buffer_Into_The_Row_Sent_To_The_Client()
        => Assert.Contains(TraceCompileDefinition.Default.InsideFills,
                           f => f.Function.Matches("CColMetaData::CCols")
                                && f.TargetSlot == 0
                                && f.Caller.Matches("CValOdsRow::SetDataX")
                                && f.CallerSlot == new TraceCompileDefinition.FillSlot(2, null)
                                && f.Label == "Direct Select");

    [Fact]
    public void A_Direct_Select_Seek_Copies_Its_Scan_Buffer_Into_The_Row_Sent_To_The_Client()
        => Assert.Contains(TraceCompileDefinition.Default.InsideFills,
                           f => f.Function.Matches("CColMetaData::CCols")
                                && f.TargetSlot == 0
                                && f.Caller.Matches("CQScanRowsetNew::SendRowDirectSelect")
                                && f.CallerSlot == new TraceCompileDefinition.FillSlot(0, "Prefetch Buffer")
                                && f.Label == "Direct Select");

    [Fact]
    public void The_Output_Format_Lists_The_Columns_Its_Source_Fills()
        => Assert.True(TraceCompileDefinition.Default.IsOwned(["CFmtTds"], "Column Metadata")
                       && TraceCompileDefinition.Default.Fills.Any(r => r.Function.Matches("CColMetaData::CCols")
                                                                        && (r.ObjectSlot, r.TargetSlot) == (1, 0)));

    [Fact]
    public void An_Output_Column_Reads_Its_Value_From_A_Variant_Array()
        => Assert.Equal(new TraceCompileDefinition.FillValuesRule("Type Id", 0x20, "Type Details"),
                        TraceCompileDefinition.Default.GetFillValues(["COneColMD"]));

    [Theory]
    [InlineData("3", "SetMultData (3)")]
    [InlineData("-1", "SetMultData")]
    [InlineData("0", "SetMultData")]
    [InlineData(null, "SetMultData")]
    public void An_Optional_Part_Shows_Only_A_Positive_Count(string? count, string expected)
        => Assert.Equal(expected,
                        TraceCompileDefinition.Format("{Handler}[ ({Count})]", k => k == "Handler" ? "SetMultData" : count));

    [Theory]
    [InlineData("CValEsConstXVar")]
    [InlineData("CValHashSwitch")]
    [InlineData("CValOdsRow")]
    public void Every_Operand_Shows_Its_Class_Beside_Its_Value(string className)
        => Assert.True(TraceCompileDefinition.Default.IsNamedValue([className, "CVal"]));

    [Fact]
    public void The_Row_Sent_To_The_Client_Hangs_From_The_Stage()
        => Assert.True(TraceCompileDefinition.Default.IsDetached(["CColMetaDataCached"]));

    [Fact]
    public void The_Row_Sent_To_The_Client_Is_Named_After_The_Tds_Buffer_It_Is_Written_Into()
        => Assert.Equal("TDS Buffer",
                        TraceCompileDefinition.Default.GetText(TraceCompileNodeType.LinkedObject, ["CColMetaDataCached"]).Title);

    [Fact]
    public void The_Statement_Row_Is_Shown_Only_When_An_Executor_Or_A_Client_Row_Writes_Into_It()
        => Assert.Equal("CEsExec,CValOdsRow", TraceCompileDefinition.Default.GetWriterClass(["CColMetaDataCached"]));

    [Fact]
    public void A_Range_Of_A_Multiple_Range_Seek_Takes_The_Value_Its_Range_Program_Loads()
        => Assert.Equal(["Range", "Executor", "Program", "Instructions"],
                        TraceCompileDefinition.Default.GetValuePath(["CRangeEnumeratorMult::CRangeElem"]));

    [Fact]
    public void A_Rowset_Is_Named_Through_Its_Scans_Plan_Object()
        => Assert.Equal(["Plan Object", "Table Alias"], TraceCompileDefinition.Default.GetOwnerName(["RowsetNewSS"]));

    [Theory]
    [InlineData("Iterator Build", false)]
    [InlineData("Query Run", true)]
    public void The_Statement_Leads_To_Its_Output_Program_Until_The_Output_Executor_Does(string stage, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsSkipped(stage, ["CStmtSelect"], "Output Program"));

    [Theory]
    [InlineData("CRangeEnumeratorSingle", "Range Interval", "Iterator Build", false)]
    [InlineData("CRangeEnumeratorSingle", "Range Interval", "Execution Setup", true)]
    [InlineData("CRangeEnumeratorSingle", "Range Interval", "Query Run", true)]
    [InlineData("CValSetRange", "Range Interval", "Execution Setup", true)]
    [InlineData("CValSetRange", "Range Interval", "Query Run", true)]
    [InlineData("CValSetRange", "Rowset", "Execution Setup", false)]
    [InlineData("CValSetRange", "Rowset", "Query Run", false)]
    public void A_Range_Leaves_Out_Its_Interval_Once_It_Executes_But_Keeps_The_Rowset_It_Sets(string className,
                                                                                            string field,
                                                                                            string stage,
                                                                                            bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsSkipped(stage, [className], field));

    [Fact]
    public void A_Range_Interval_Program_Starts_Off_In_The_Query_Run()
        => Assert.True(TraceCompileDefinition.Default.IsStartedOff("Query Run", ["CRangeInterval"], "Program"));

    [Fact]
    public void A_Seek_Owns_The_Executor_That_Works_Out_Its_Range()
        => Assert.True(TraceCompileDefinition.Default.IsOwned(["CQScanRangeNew"], "Range Enumerator")
                       && TraceCompileDefinition.Default.IsOwned(["CRangeEnumeratorSingle"], "Executor"));

    [Theory]
    [InlineData("CXStmtSelect", "Output Executor")]
    [InlineData("CStmtSelect", "Output Program")]
    public void A_Statement_Output_Is_A_Panel_That_Ends_At_The_Operands(string className, string field)
        => Assert.Equal(("Query Output", "Operands"),
                        TraceCompileDefinition.Default.GetPanel([className], field) is { } panel ? (panel.Name, panel.EndField) : default);

    [Fact]
    public void Rowsets_Line_Up_In_The_Storage_Engine_Column()
        => Assert.Equal("Storage Engine", TraceCompileDefinition.Default.GetAlign(["RowsetNewSS"]));

    [Fact]
    public void An_Executor_Owns_The_Program_It_Runs_From_Its_Header()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.Equal((true, true), (definition.IsOwned(["CEsExec"], "Program"), definition.IsFromHeader(["CEsExec"], "Program")));
    }

    [Fact]
    public void A_Program_Leaves_Its_Collations_Off_Until_They_Are_Turned_On()
        => Assert.True(TraceCompileDefinition.Default.IsOptional(["CEsCompFull"], "Collations"));

    [Theory]
    [InlineData("CTEsCompare<Int,Int>::BlCompareXcArgArg", 4, "Greater Than")]
    [InlineData("CTEsCompare<VarChar,VarChar>::BlCompareXcArgArg", 2, "Equal")]
    [InlineData("CTEsCompare<Int,Int>::BlCompareXcArgArg", 66, "Is")]
    [InlineData("BranchXcXcBl", 6, "Greater Than Or Equal")]
    public void A_Compare_Instruction_Names_The_Outcome_It_Matches(string handler, int mask, string expected)
    {
        var rule = TraceCompileDefinition.Default.GetMatches(["CXCodeInst"]).First(r => r.Condition.Matches(handler));

        Assert.Equal(expected, rule.Format.GetText(EngineLayout.Latest, (ulong)mask));
    }

    [Theory]
    [InlineData("CTEsConvertToStr<DateTime>::RsltConvertArg", 0x650000, "Style 101")]
    [InlineData("CTEsConvertVarTimeToStr<DateTime2>::RsltConvertArg", 0x650007, "Style 101")]
    public void A_Date_Conversion_Names_Its_Style(string handler, int parameter, string expected)
    {
        var rule = TraceCompileDefinition.Default.GetMatches(["CXCodeInst"]).First(r => r.Condition.Matches(handler));

        Assert.Equal(expected, rule.Format.GetText(EngineLayout.Latest, (ulong)parameter));
    }

    [Fact]
    public void A_Variant_Load_Counts_The_Operands_Its_Program_Marks_As_Direct()
    {
        var rule = TraceCompileDefinition.Default.GetReferences(["CXCodeInst"]).First(r => r.Condition.Matches("GetDataFromXvar"));

        Assert.Equal((true, "Direct Operand Bitmap"), (rule.IsRemaining, rule.MarkField));
    }

    [Fact]
    public void A_Scan_Row_Bindings_Start_Collapsed()
        => Assert.True(TraceCompileDefinition.Default.IsCollapsed(["CQScanRowsetNew"], "Row Bindings"));

    [Theory]
    [InlineData("CValSSInRow")]
    [InlineData("CValHash")]
    public void A_Value_Starts_With_Its_Accessor_Collapsed(string className)
        => Assert.True(TraceCompileDefinition.Default.IsCollapsed([className], "Accessor"));

    [Fact]
    public void A_Lock_Owner_Starts_Collapsed_Wherever_It_Is_Reached()
        => Assert.True(TraceCompileDefinition.Default.IsCollapsed(["LockOwner"]));

    [Fact]
    public void A_Page_Context_Leaves_Its_Lock_Owner_Off_So_The_Row_Shows_It()
        => Assert.True(TraceCompileDefinition.Default.IsOptional(["PageContext"], "Lock Owner"));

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

        Assert.Equal(("Program", "Operand Values", "Operands", "Direct Values", true),
                     (rule?.ProgramField,
                      rule?.ValuesField,
                      rule?.OperandsField,
                      rule?.DirectField,
                      definition.IsLinkOnly(["CValConstXVar"], "Value")));
    }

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
        => Assert.Equal(("Handler,Operand,Stack", "Stack Change"),
                        (string.Join(",", TraceCompileDefinition.Default.GetHeadings(["CXCodeInst"])),
                         TraceCompileDefinition.Default.GetStackField(["CXCodeInst"])));

    [Fact]
    public void A_Branch_Reads_As_True_To_Its_Target_And_A_Jump_As_An_Arrow()
    {
        var rules = TraceCompileDefinition.Default.GetJumps(["CXCodeInst"]);

        Assert.Equal(("true \u2192", "\u2192", null, "Parameter 2"),
                     (GetText("BranchPopXcXcBl"), GetText("ESJump"), GetText("GetDataFromXvar"), rules[0].Field));

        string? GetText(string handler) => rules.FirstOrDefault(r => r.Condition.Matches(handler))?.Text;
    }

    [Fact]
    public void A_Cached_Switch_Shows_Its_Cached_Copy_Typed_By_Its_Reference_And_Passes_It_To_What_It_Reads()
        => Assert.Equal(("Cached Status", "Reference", "Value"),
                        TraceCompileDefinition.Default.GetCachedValue(["CValHashCachedSwitch"]) is { } rule
                            ? (rule.VariantField, rule.TypeField, rule.ValueField)
                            : default);

    [Fact]
    public void A_Hash_Table_Lists_Its_Partitions_And_A_Rowset_Row_Shows_Its_Record()
        => Assert.Equal((true, "Record", ("Buffer", "Slot")),
                        (TraceCompileDefinition.Default.IsHashTable(["CHashWorkfilePartitionGroup"]),
                         TraceCompileDefinition.Default.GetRecord(["BTreeRow"])?.Field,
                         TraceCompileDefinition.Default.GetRecord(["HeapFragment"]) is { } heap ? (heap.Field, heap.SlotField) : default));

    [Fact]
    public void A_Sort_Descriptor_Lists_Its_Pages_And_A_Sort_Reaches_It_Through_Either_Rowset()
        => Assert.Equal((true, false, true, true, true, true),
                        (TraceCompileDefinition.Default.IsSortTable(["SORTDES"]),
                         TraceCompileDefinition.Default.IsSortTable(["TOPNDES"]),
                         TraceCompileDefinition.Default.IsOwned(["CQScanSortNew"], "Rowset"),
                         TraceCompileDefinition.Default.IsOwned(["RowsetSorted"], "Sort Descriptor"),
                         TraceCompileDefinition.Default.IsOwned(["RowsetTopN"], "Top N Descriptor"),
                         TraceCompileDefinition.Default.IsOwned(["TOPNDES"], "Sort Descriptor")));

    [Fact]
    public void A_Row_That_Inserts_Without_A_Row_Handle_Inserts_Into_A_Sort_And_The_Executors_That_Run_It_Are_Owned()
        => Assert.Equal((true, false, true, true, true),
                        (TraceCompileDefinition.Default.IsSortInsert(["CValRowNoHrow", "CValRow", "CVal"]),
                         TraceCompileDefinition.Default.IsSortInsert(["CValOdsRow", "CVal"]),
                         TraceCompileDefinition.Default.IsOwned(["CQScanSortNew"], "Push Row Executor"),
                         TraceCompileDefinition.Default.IsOwned(["CQScanSortNew"], "First Row Executor"),
                         TraceCompileDefinition.Default.IsOwned(["CValRow"], "Bindings")));

    [Fact]
    public void Bindings_Of_The_Same_HoBt_And_Ordinal_Are_The_Same_Column()
        => Assert.Equal(("Ordinal", "AccBindings", "HoBt Id"),
                        TraceCompileDefinition.Default.GetSameColumn(["ColumnBinding"]) is { } rule
                            ? (rule.OrdinalField, rule.OwnerClass, rule.HoBtField)
                            : default);

    [Fact]
    public void A_Hash_Output_Switch_Takes_The_Value_Its_Load_Pushed_And_A_Reference_Has_A_Type()
        => Assert.Equal((true, ("Type", "Type Details")),
                        (TraceCompileDefinition.Default.IsLoadedValue(["CValHashSwitch"]),
                         TraceCompileDefinition.Default.GetTypeFields(["CValRefComp"])));

    [Theory]
    [InlineData(null, true)]
    [InlineData("BranchPopXcXcBl", true)]
    [InlineData("BranchXcXcBl", true)]
    [InlineData("ESJump", true)]
    [InlineData("ManipData", true)]
    [InlineData("SetMultData", true)]
    [InlineData("SetDataNoPop", true)]
    [InlineData("SetNthDataWithPop", true)]
    [InlineData("GetDataFromXvar", false)]
    [InlineData("CTEsCompare<Int,Int>::BlCompareXcArgArg", false)]
    public void Stores_Branches_Jumps_And_The_End_Leave_No_Value(string? handler, bool expected)
        => Assert.Equal(expected,
                        TraceCompileDefinition.Default.GetNoResults(["CXCodeInst"])
                                              .Any(r => r.ConditionField == "Handler" && r.Matches(handler)));

    [Fact]
    public void An_Executor_Marks_The_Instruction_It_Is_Running()
        => Assert.Equal("Current Instruction", TraceCompileDefinition.Default.GetCurrentField(["CEsExec"]));

    [Fact]
    public void A_Switch_Marks_The_Value_Its_Selector_Picks()
    {
        Assert.Equal("Selector", TraceCompileDefinition.Default.GetCurrentField(["CValSwitch"]));

        Assert.Equal("Values", TraceCompileDefinition.Default.GetCurrentList(["CValSwitch"]));

        Assert.Null(TraceCompileDefinition.Default.GetCurrentList(["CEsExec"]));
    }

    [Fact]
    public void A_Switch_Takes_The_Value_Of_Its_Values_And_A_Static_Null_Reads_As_Null()
        => Assert.Equal((true, "NULL"),
                        (TraceCompileDefinition.Default.GetValueFields(["CValSwitch"]).Contains("Values"),
                         TraceCompileDefinition.Default.GetValueText(["CValQPNull"], _ => null)));

    [Fact]
    public void A_Switch_Shows_Its_Values_Inside_It_Without_Embedding_Them_Everywhere()
        => Assert.Equal((true, false),
                        (TraceCompileDefinition.Default.IsEmbedded(["CValSwitch"], "Values"),
                         TraceCompileDefinition.Default.IsEmbedded(["CValConstXVar"])));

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

    [Fact]
    public void A_Field_Line_Gives_The_Field_Every_Rule_It_Lists()
    {
        var definition = TraceCompileDefinition.Default;

        Assert.Equal((true, true), (definition.IsOwned(["CQScanHash"], "Probe Partition Group"),
                                    definition.IsCollapsed(["CQScanHash"], "Probe Partition Group")));
    }

    [Theory]
    [InlineData("Build Partition Group")]
    [InlineData("Build Worktable Group")]
    [InlineData("Probe Partition Group")]
    [InlineData("Probe Worktable Group")]
    public void A_Hash_Join_Connects_Its_Hash_Tables_On_The_Right_Without_Making_Them_Inputs(string field)
        => Assert.Equal((true, false), (TraceCompileDefinition.Default.IsRight(["CQScanHash"], field),
                                        TraceCompileDefinition.Default.IsInput(["CQScanHash"], field)));

    [Fact]
    public void A_Statement_Connects_Its_Query_Scan_On_The_Right()
        => Assert.Equal((true, true), (TraceCompileDefinition.Default.IsOwned(["CXStmtSelect", "CXStmtQuery"], "Query Scan"),
                                       TraceCompileDefinition.Default.IsRight(["CXStmtSelect", "CXStmtQuery"], "Query Scan")));

    [Theory]
    [InlineData("Build Input Values")]
    [InlineData("Probe Input Values")]
    public void A_Hash_Join_Starts_With_Its_Input_Values_Collapsed_As_Inputs(string field)
        => Assert.Equal((true, true), (TraceCompileDefinition.Default.IsInput(["CQScanHash"], field),
                                       TraceCompileDefinition.Default.IsCollapsed(["CQScanHash"], field)));

    [Theory]
    [InlineData("Prefetch Buffer", true)]
    [InlineData("Client Row", true)]
    [InlineData("Rowset", false)]
    public void A_Scan_Holds_Its_Buffer_And_Client_Row_Through_Object_Links(string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsObjectLink(["CQScanRowsetNew"], field));

    [Theory]
    [InlineData("Prefetch Buffer", true)]
    [InlineData("Client Row", false)]
    public void A_Scan_Keeps_Its_Prefetch_Buffer_In_The_Bottom_Right_Of_Its_Container(string field, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsBottomRight(["CQScanRowsetNew"], field));

    [Theory]
    [InlineData("Query Run", true)]
    [InlineData("Execution Setup", false)]
    public void A_Hash_Switch_Leads_To_Its_Runtime_Reader_Once_The_Query_Runs(string stage, bool expected)
        => Assert.Equal((expected, true), (TraceCompileDefinition.Default.IsSkipped(stage, ["CValHashSwitch"], "Input"),
                                           TraceCompileDefinition.Default.IsLinkOnly(["CValHashSwitch"], "Reader")));

    [Theory]
    [InlineData("Query Run", true)]
    [InlineData("Execution Setup", false)]
    public void A_Run_Collapses_The_Statement_Output_Executor_When_It_Does_Not_Read_It(string stage, bool expected)
        => Assert.Equal((expected, false),
                        (TraceCompileDefinition.Default.IsCollapseUnusedField(stage, ["CXStmtQuery"], "Output Executor"),
                         TraceCompileDefinition.Default.IsUsedField(stage, ["CXStmtQuery"], "Output Executor")));

    [Fact]
    public void A_Client_Row_Sends_Without_A_Box_For_Where_It_Sends()
        => Assert.Equal((true, null),
                        (TraceCompileDefinition.Default.IsSender(["CValOdsRow"]),
                         TraceCompileDefinition.Default.GetSendsTo(["CValOdsRow"])));

    [Fact]
    public void A_Statement_Output_Executor_Sits_Idle_On_A_Row_A_Direct_Select_Sends()
    {
        var path = TraceCompileDefinition.Default.Paths.Single(p => p.Name == "Direct Select");

        Assert.Equal(("Direct Select", "CXStmtQuery", "Query Scan.Query Scan Context.Direct Select", "Yes"),
                     (TraceCompileDefinition.Default.GetIdlePath(["CXStmtSelect", "CXStmtQuery"], "Output Executor"),
                      path.Class,
                      string.Join('.', path.FieldPath),
                      path.Value));
    }

    [Theory]
    [InlineData("Execution Context")]
    [InlineData("Query Execution Context")]
    public void A_Query_Scan_Starts_With_Its_Contexts_Collapsed(string field)
        => Assert.True(TraceCompileDefinition.Default.IsCollapsed(["CQueryScan"], field));

    [Fact]
    public void An_Executor_Starts_With_The_Values_It_Compares_Itself_Collapsed()
        => Assert.True(TraceCompileDefinition.Default.IsCollapsed(["CEsExec"], "Operand Values"));

    [Fact]
    public void A_Query_Scan_Does_Not_Follow_Its_Query_Scan_Context()
        => Assert.True(TraceCompileDefinition.Default.IsSkipped(null, ["CQueryScan"], "Query Scan Context"));

    [Fact]
    public void A_Query_Run_Starts_At_Its_Statement()
        => Assert.Equal((TraceCompileNodeType.Statement, (TraceCompileNodeType?)null),
                        (TraceCompileDefinition.Default.GetStart("Query Run"), TraceCompileDefinition.Default.GetStart("Execution Setup")));

    [Fact]
    public void An_Output_Program_Writes_Into_The_Statement_Row_On_Every_Row_It_Sends()
        => Assert.Contains(TraceCompileDefinition.Default.FillWriters,
                           w => w.Function.Matches("CColMetaData::PtiVirtual")
                                && w.TargetSlot == 0
                                && w.Caller.Matches("SetMultData")
                                && w.CallerSlot == new TraceCompileDefinition.FillSlot(0, null));

    [Fact]
    public void A_Direct_Select_Client_Row_Lists_The_Row_It_Sends()
        => Assert.Contains(TraceCompileDefinition.Default.FillWriters,
                           w => w.Function.Matches("CColMetaData::CCols")
                                && w.Caller.Matches("CValOdsRow::SetDataX")
                                && w.CallerSlot == new TraceCompileDefinition.FillSlot(0, null));

    [Fact]
    public void A_Direct_Select_Seek_Writes_The_Row_It_Sends_Through_Its_Client_Row()
        => Assert.Contains(TraceCompileDefinition.Default.FillWriters,
                           w => w.Function.Matches("CColMetaData::CCols")
                                && w.TargetSlot == 0
                                && w.Caller.Matches("CQScanRowsetNew::SendRowDirectSelect")
                                && w.CallerSlot == new TraceCompileDefinition.FillSlot(0, "Client Row"));

    [Theory]
    [InlineData("Fill Writer|Function|0|Caller|1.Held Object")]
    [InlineData("Fill Inside|Function|0|Caller|1.Held Object|Label")]
    public void A_Fill_Caller_Slot_Can_Name_A_Field_Of_Its_Object(string line)
    {
        const string required = "Version|All\nStages|Compilation\nLink Depth|6\nBinding|Function|0|Reference|Interface|Value|Bound Value\n";

        var definition = TraceCompileDefinition.Read(new StringReader($"{required}{line}\n"));

        Assert.Equal(new TraceCompileDefinition.FillSlot(1, "Held Object"),
                     definition.FillWriters.Select(w => w.CallerSlot).Concat(definition.InsideFills.Select(f => f.CallerSlot)).Single());
    }

    [Theory]
    [InlineData("IndexDataSetSession::FetchRowByKeyValueInternal")]
    [InlineData("HeapDataSetSession::FetchRowByKeyValueInternal")]
    public void A_Key_Fetch_Fills_Its_Scan_Buffer_With_The_Row_It_Copies(string caller)
        => Assert.Contains(TraceCompileDefinition.Default.InsideFills,
                           f => f.Function.Matches("memcpy")
                                && f.TargetSlot == 0
                                && f.Caller.Matches(caller)
                                && f.CallerSlot == new TraceCompileDefinition.FillSlot(3, null));

    [Theory]
    [InlineData("Field|CQScanHash|Inputs|Owned")]
    [InlineData("Field|CQScanHash|Inputs|Own:Query Run")]
    [InlineData("Field|CQScanHash|Inputs")]
    [InlineData("Own|CQScanHash|Inputs")]
    public void A_Field_Rule_It_Cannot_Read_Is_Refused(string line)
        => Assert.Contains(line,
                           Assert.Throws<InvalidDataException>(() => TraceCompileDefinition.Read(new StringReader($"Version|All\n{line}\n")))
                                 .Message);

    [Fact]
    public void A_Field_Line_From_The_User_File_Embeds_What_The_Field_Leads_To()
    {
        var definition = TraceCompileDefinition.Read("user.definition.psv", "Version|All\r\nField|SearchInfo|Key Bindings|Embed\r\n");

        Assert.Equal((true, false),
                     (definition.IsEmbedded(["SearchInfo"], "Key Bindings"),
                      TraceCompileDefinition.Default.IsEmbedded(["SearchInfo"], "Key Bindings")));
    }

    [Fact]
    public void A_User_Line_It_Cannot_Read_Is_Refused_With_Its_File_And_Line()
    {
        var exception = Assert.Throws<DefinitionFileException>(
            () => TraceCompileDefinition.Read("user.definition.psv", "Version|All\r\nField|KeyRangeObject|Start Key|Owned\r\n"));

        Assert.Equal(("user.definition.psv", (int?)2), (exception.Path, exception.LineNumber));
    }
}
