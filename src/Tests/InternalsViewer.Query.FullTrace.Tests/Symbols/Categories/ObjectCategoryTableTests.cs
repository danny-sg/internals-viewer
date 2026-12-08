using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols.Categories;

[Trait("Category", "Unit")]
public class ObjectCategoryTableTests
{
    [Fact]
    public void Every_Matching_Rule_Adds_Its_Badge_In_File_Order()
    {
        var table = Load("CValRef*|Value Reference|Values", "CValRefAlg*|Algebrizer|ParseAndBind");

        Assert.Equal(["Value Reference", "Algebrizer"], table.GetBadges("CValRefAlgTable").Select(b => b.Name));
    }

    [Fact]
    public void A_Badge_Named_By_Two_Rules_Is_Shown_Once()
    {
        var table = Load("CQScan*|Iterator|Execution", "*TopNew|Iterator|Execution");

        Assert.Equal(["Iterator"], table.GetBadges("CQScanTopNew").Select(b => b.Name));
    }

    [Fact]
    public void A_Badge_Name_Used_In_Two_Stages_Keeps_Each_Stage()
    {
        var table = Load("CBpBatch*|Batch|Execution", "CValRefBatch*|Batch|ValueReferences");

        Assert.Equal(ObjectStage.Execution, table.GetBadges("CBpBatchColumn").Single().Stage);

        Assert.Equal(ObjectStage.ValueReferences, table.GetBadges("CValRefBatchRedirect").Single().Stage);
    }

    [Fact]
    public void A_Badge_Found_By_Name_And_Stage_Is_The_One_Its_Rules_Give()
    {
        var table = Load("CBpBatch*|Batch|Execution", "CValRefBatch*|Batch|ValueReferences", "CQScan*|Iterator|Execution");

        Assert.Same(table.GetBadges("CValRefBatchRedirect").Single(), table.GetBadge("Batch", ObjectStage.ValueReferences));
    }

    [Fact]
    public void A_Badge_No_Rule_Names_Has_Its_Stage_To_Itself()
    {
        var badge = Load("CQScan*|Iterator|Execution").GetBadge("Operator", ObjectStage.Execution);

        Assert.Equal(("Operator", ObjectStage.Execution, 0, 1), (badge.Name, badge.Stage, badge.Index, badge.Count));
    }

    [Theory]
    [InlineData("StdAlloc<CRawMemObjAlloc<0> >")]
    [InlineData("CMemoryGrantEstimate")]
    [InlineData("CMemoryFeedbackMonitor")]
    [InlineData("CMemoryFeedbackInfoList")]
    public void Default_Puts_Memory_Grant_And_Allocator_Objects_In_Memory(string className)
        => Assert.Equal([("Memory", ObjectStage.Memory)],
                        ObjectCategoryTable.Default.GetBadges(className).Select(b => (b.Name, b.Stage)));

    [Fact]
    public void A_Class_That_Matches_No_Rule_Has_No_Badges()
    {
        var table = Load("CQScan*|Iterator|Execution");

        Assert.Empty(table.GetBadges("CXteTop"));

        Assert.Empty(table.GetBadges(null));
    }

    [Fact]
    public void A_Row_With_An_Unknown_Stage_Is_Skipped()
    {
        var table = Load("Class|Badge|Stage", "CQScan*|Iterator|Nowhere");

        Assert.Empty(table.GetBadges("CQScanTopNew"));
    }

    [Fact]
    public void A_Badge_Names_Its_Stage()
    {
        var table = Load("CQScan*|Iterator|Execution");

        var badge = Assert.Single(table.GetBadges("CQScanTopNew"));

        Assert.Equal((ObjectStage.Execution, "Execution"), (badge.Stage, badge.StageName));
    }

    [Fact]
    public void Each_Badge_In_A_Stage_Takes_Its_Own_Place_In_The_Stage()
    {
        var table = Load("CQScan*|Iterator|Execution",
                         "CEsExec|Expression Executor|Execution",
                         "CVal*|Value Provider|Values",
                         "CBpBatch*|Batch|Execution");

        var places = new[] { "CQScanTopNew", "CEsExec", "CValExpr", "CBpBatch" }.Select(c => table.GetBadges(c).Single())
                                                                                 .Select(b => (b.Index, b.Count));

        Assert.Equal([(0, 3), (1, 3), (0, 1), (2, 3)], places);
    }

    [Theory]
    [InlineData("CXteTableScan", "Plan Object")]
    [InlineData("CQScanTableScanNew", "Iterator")]
    [InlineData("CValRefSS", "Value Reference,Storage Engine")]
    [InlineData("CValRefOrdinalEx", "Value Reference,Operator")]
    [InlineData("CValRefRID", "Value Reference,RID")]
    [InlineData("CValRefOptTable", "Optimizer,Value Reference,Table")]
    [InlineData("CValRefAlgTable", "Algebrizer,Value Reference,Table")]
    [InlineData("CValSSTable", "Value,Storage Engine")]
    [InlineData("CValExpr", "Value,Expression")]
    [InlineData("CValHashCachedSwitch", "Value,Hash Switch,Hash Table")]
    [InlineData("CValEsConstXVar", "Value,Constant")]
    [InlineData("CMEDProxyIndex", "Metadata,Proxy")]
    [InlineData("COptExpr", "Expression Tree,Optimizer")]
    [InlineData("CBndOutputs", "Compiled Plan")]
    public void The_Default_Table_Names_Objects_By_Class(string className, string expected)
    {
        Assert.Equal(expected.Split(','), ObjectCategoryTable.Default.GetBadges(className).Select(b => b.Name));
    }

    [Theory]
    [InlineData("CValRefAlgCalc", "Expression", ObjectStage.ParseAndBind)]
    [InlineData("CValRefTracker", "Tracker", ObjectStage.Optimization)]
    [InlineData("CBndOutputs", "Compiled Plan", ObjectStage.Compilation)]
    [InlineData("CValRefSS", "Storage Engine", ObjectStage.Compilation)]
    [InlineData("CValRefPrefetch", "Operator", ObjectStage.Compilation)]
    [InlineData("CValComp", "Compiled", ObjectStage.Compilation)]
    [InlineData("CValEsConstXVar", "Constant", ObjectStage.Compilation)]
    [InlineData("CValOdsRowRef", "Row", ObjectStage.Compilation)]
    [InlineData("CValSSTable", "Storage Engine", ObjectStage.Execution)]
    [InlineData("CValRowHash", "Hash", ObjectStage.Execution)]
    public void A_Badge_Takes_The_Colour_Of_The_Step_That_Constructs_The_Class(string className, string badge, ObjectStage expected)
        => Assert.Equal(expected, ObjectCategoryTable.Default.GetBadges(className).Single(b => b.Name == badge).Stage);

    [Theory]
    [InlineData("CValRefSS", "Value Reference", ObjectStage.ValueReferences)]
    [InlineData("CValSSTable", "Value", ObjectStage.Values)]
    public void A_Family_Badge_Keeps_The_Family_Colour(string className, string badge, ObjectStage expected)
        => Assert.Equal(expected, ObjectCategoryTable.Default.GetBadges(className).Single(b => b.Name == badge).Stage);

    private static ObjectCategoryTable Load(params string[] lines) => ObjectCategoryTable.Load(new StringReader(string.Join("\n", lines)));
}
