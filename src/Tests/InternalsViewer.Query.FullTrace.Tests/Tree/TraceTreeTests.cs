using System.Data;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Records.CdRecordType;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.StackObjects;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Tests.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Tests.Memory.History;
using static InternalsViewer.Query.FullTrace.Tests.Tree.TreeScenarioHelper;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;


namespace InternalsViewer.Query.FullTrace.Tests.Tree;

[Trait("Category", "Unit")]
[Collection(UserTreeFileTests.CollectionName)]
public class TraceTreeTests
{
    private const uint Thread = 9;

    private const ulong Expression = 0x1F4_0000_1000;

    private const ulong Child = 0x1F4_0000_2000;

    private const ulong OtherChild = 0x1F4_0000_3000;

    private const ulong Children = 0x1F4_0000_4000;

    private const ulong Operator = 0x1F4_0000_5000;

    private const ulong OtherOperator = 0x1F4_0000_6000;

    private const ulong Memo = 0x1F4_0000_7000;

    private const ulong Group = 0x1F4_0000_8000;

    private const ulong GroupExpression = 0x1F4_0000_9000;

    private const ulong ChildGroups = 0x1F4_0000_A000;

    private const ulong Top = 0x1F4_0000_B000;

    private const ulong Range = 0x1F4_0000_C000;

    private const ulong Inputs = 0x1F4_0000_D000;

    private const ulong Compiled = 0x1F4_0000_E000;

    private const ulong Constant = 0x1F4_0000_F000;

    private const ulong Identifier = 0x1F4_0001_0000;

    private const ulong Column = 0x1F4_0001_1000;

    private const ulong Name = 0x1F4_0001_2000;

    private const ulong QualifiedName = 0x1F4_0001_3000;

    private const ulong Table = 0x1F4_0001_4000;

    private const ulong ObjectName = 0x1F4_0001_5000;

    private const ulong Iterator = 0x1F4_0001_6000;

    private const ulong Instructions = 0x1F4_0001_7000;

    private const ulong Schema = 0x1F4_0001_8000;

    private const ulong Outputs = 0x1F4_0001_9000;

    private const ulong Value = 0x1F4_0001_A000;

    private const ulong Wrapper = 0x1F4_0001_B000;

    private const ulong Wrapped = 0x1F4_0001_C000;

    private const ulong Rowset = 0x1F4_0001_D000;

    private const ulong Executor = 0x1F4_0001_E000;

    private const ulong Bindings = 0x1F4_0001_F000;

    private const ulong Columns = 0x1F4_0002_0000;

    private const ulong RowBuffer = 0x1F4_0002_1000;

    private const ulong InputValues = 0x1F4_0002_2000;

    private const ulong RuntimeValue = 0x1F4_0002_3000;

    private const ulong CompiledOperands = 0x1F4_0002_4000;

    private const ulong CompiledOperand = 0x1F4_0002_5000;

    private const ulong Stack = 0x1F4_0002_6000;

    private const ulong Reference = 0x1F4_0002_7000;

    private const ulong RecordAddress = 0x1F4_0002_8079;

    private const string SortRecord = "0x1F400028079 (Sort Page Slot 3)";

    private const string HandleRoot = "TestBTreeManager::HandleRoot";

    private const ulong DirectValues = 0x1F4_0002_9000;

    private const ulong FastFunctions = 0x1F4_0002_A000;

    private const ulong DirectOperands = 0x1F4_0002_B000;

    private const ulong PartitionGroup = 0x1F4_0002_C000;

    private const ulong Partition = 0x1F4_0002_D000;

    private const ulong WorkfilePage = 0x1F4_0002_E000;

    private const ulong SortPage = 0x1F4_0002_8000;

    private const ulong ComparePage = 0x1F4_0002_F000;

    private const ulong TopNDescriptor = 0x1F4_0003_0000;

    private const ulong SortDescriptor = 0x1F4_0003_1000;

    private const ulong DataSetSession = 0x1F4_0003_2000;

    private const ulong RowScanner = 0x1F4_0003_4000;

    private const ulong KeyRange = 0x1F4_0003_6000;

    private const ulong PageContext = 0x1F4_0006_0000;

    private const ulong PageHandle = 0x1F4_0006_2000;

    private const ulong PageBuffer = 0x1F4_0006_4000;

    private const ulong SearchInfo = 0x1F4_0006_6000;

    private const ulong SecondSearchInfo = SearchInfo + 0x100;

    private const ulong LockResource = 0x1F4_0006_8000;

    private const int LockResourceOffset = 0x200;

    private const ulong BTreeManager = 0x1F4_0003_E000;

    private const ulong CompareHandler = 0x7FF8_0000_5000;

    private const ulong PrimaryVtable = 0x7FF8_0000_3000;

    private const ulong InterfaceVtable = 0x7FF8_0000_3100;

    private const ulong LoadHandler = 0x7FF8_0000_1000;

    private const ulong StoreHandler = 0x7FF8_0000_2000;

    private const ulong ContainsHandler = 0x7FF8_0000_4000;

    private const ulong JumpHandler = 0x7FF8_0000_6000;

    private const ulong VariableSize = 0x20;

    private const ulong PageHandleListManager = 0x1F4_0004_2000;

    private const ulong PageHandleListFirst = 0x1F4_0004_3000;

    private const ulong PageHandleListSecond = 0x1F4_0004_4000;

    private static readonly Dictionary<ulong, string> Classes = new()
    {
        [Operator] = "TestOperator",
        [OtherOperator] = "TestOtherOperator"
    };

    private static readonly TraceStage Compile = Stage("Compilation", 0, 100, TraceStageRole.Compilation);

    private static readonly string[] RunStageRules =
    [
        "Show|Execution Setup|Statement",
        "Show|Execution Setup|Compiled Expression",
        "Show|Execution Setup|Iterator",
        "Show|Execution Setup|Bound Value",
        "Root|Execution Setup|Statement",
        "Root|Execution Setup|Iterator",
        "Root|Execution Setup|Compiled Expression",
        "Used|Execution Setup|Compiled Expression",
        "Show|Query Run|Statement",
        "Show|Query Run|Compiled Expression",
        "Show|Query Run|Iterator",
        "Show|Query Run|Bound Value",
        "Root|Query Run|Statement",
        "Root|Query Run|Iterator",
        "Root|Query Run|Compiled Expression",
        "Used|Query Run|Compiled Expression",
        "Direction|Query Run|Left Right",
        "Start|Query Run|Statement",
        "Listed Fields|Query Run"
    ];

    private static readonly string[] ProgramRules =
    [
        "Embed|CXCodeInst",
        "Field|CEsComp|Instructions|Container",
        "Field|CXCodeInst|Stack Change|Stack",
        "Field|CXCodeInst|Operands|Container",
        "Field|CXCodeInst|Handler|Output:SetMultData,Output:ManipData",
        "Reference|CXCodeInst|Parameter 1|Operands|Handler|*Xvar*|Remaining|Direct Operand Bitmap",
        "Reference|CXCodeInst|Parameter 1|Operands|Stack Change|-1|All",
        "Reference|CXCodeInst|Parameter 1|Operands|Handler|ManipData|All",
        "Reference|CXCodeInst|Parameter 1|Operands|Handler|SetMultData|All",
        "Value|CXCodeInst|Operands",
        "Class Text|CXCodeInst|{Handler?'End'}|{Jump},{Match},{Value},{!Value}{Role},{!Value}{!Role}Operand {Parameter 1}",
        "Columns|CXCodeInst|Handler|Operand|Stack",
        "No Result|CXCodeInst|Handler|!",
        "No Result|CXCodeInst|Handler|ManipData",
        "No Result|CXCodeInst|Handler|SetMultData",
        "Named Value|CVal",
        "Class Text|CVal|{Name}|{Value},{!Value}Operand {Index}"
    ];

    private static readonly string[] ExecutorRules =
    [
        "Run Values|CEsExec|Program|Operand Values|Operands|Direct Values",
        "Evaluation Stack|CEsExec|Evaluation Stack|Program|Maximum Stack Depth",
        "Field|CEsExec|Program|Own,No Row,Container",
        "Field|CEsExec|Operand Values|Container,Collapse",
        "Field|CEsExec|Current Instruction|Current,Step:Evaluation Stack",
        "Class Text|CEsExec|{Field?Name}|",
        "Class Text|Evaluation Stack Slot|{Name}|{Value}",
        "Columns|Evaluation Stack Slot|Status|Value|Type|{Value Type}",
        "Field|TestRuntimeValue|Value|Link"
    ];

    private static readonly string[] StatementRules =
    [
        "Field|TestStatement|Output Executor|Own,Collapse Unused:Query Run,Panel:Query Output:Operands,Idle:Direct Select",
        "Field|TestStatement|Statement|On",
        "Field|TestStatement|Query Scan|On,Own,Right",
        "Field|TestQueryScan|Query Scan Context|Skip",
        "Field|TestQueryScan|Root Iterator|On",
        "Path|Direct Select|TestStatement|Query Scan.Query Scan Context.Direct Select|Yes"
    ];

    private static readonly string[] ScanRules =
    [
        "Field|CQScanRowsetNew|Prefetch Manager|Embed",
        "Field|CPrefetchMgr|Owner|Skip",
        "Field|CPrefetchMgr|Prefetch Buffer|Own,Container,No Fill Line,Object Link,Bottom Right",
        "Field|CPrefetchMgr|Row Bindings|Own,Collapse,Optional",
        "List|Prefetch Buffer",
        "Class Text|Prefetch Buffer Slot|{Name}|{Value}",
        "Field|AccBindings|Column Bindings|On",
        "Embed|ColumnBinding",
        "Class Text|ColumnBinding|{Value?Ordinal}|{Type}",
        "Columns|ColumnBinding|Column|Type|Offset|{Record Offset}",
        "Cached Value|CXVariant|Status||"
    ];

    private static readonly string[] ExecutionRules =
        [.. RunStageRules, .. StatementRules, .. ExecutorRules, .. ProgramRules, .. ScanRules];

    private static readonly string[] BindingRules =
    [
        .. ScanRules,
        "Field|CQScanRowsetNew|Rowset|On",
        "Column Name|ColumnBinding|Ordinal|AccBindings|HoBt Id"
    ];

    private static readonly string[] PlanObjectRules =
    [
        .. RunStageRules,
        "Field|TestIterator|Plan Object|Optional,Container",
        "List|TestOutputs",
        "Hide|Execution Setup|TestOutputs",
        "Embed|TestColumnValue"
    ];

    private static readonly string[] FastProgramRules =
    [
        "Field|TestFastProgram|Fast Functions|On",
        "Embed|TestFastFunction",
        "Class Text|TestFastFunction|{Function}|{Match}",
        "Columns|TestFastFunction|Function|Match"
    ];

    private static readonly string[] TopRules =
    [
        "Field|TestTop|Top Count|Value:Top Count Expression",
        "Field|TestTop|Rows Remaining|Value",
        "Field|TestTop|Top Count Expression|Own,Collapse,Skip:Query Run"
    ];

    private static readonly string[] ClientRowRules =
    [
        "Field|CQScanRowsetNew|Client Row|Own,Skip:Query Run,Object Link",
        "Own|TestClientRow",
        "Sends To|TestClientRow",
        "Class Text|TestClientRow|{Name}|"
    ];

    private static readonly string[] SentRowRules =
    [
        "Embed|TestSelect",
        "Embed|TestFormat",
        "Embed|TestColumn",
        "Field|TestSelect|Output Format|Optional",
        "Field|TestFormat|Column Metadata|Own",
        "Field|TestColumnMetadata|Columns|On,Table",
        "List|TestColumnMetadata",
        "Detach|TestColumnMetadata",
        "Class Text|TestColumnMetadata|TDS Buffer|",
        "Class Text|TestColumn|{Column}|{Value}",
        "Fill Values|TestColumn|Type Id|0x20|Type Details",
        "Written By|TestColumnMetadata|CEsExec,TestClientRow",
        "Value|TestNull|{'NULL'}",
        "Class Text|TestNull|{Name}|NULL"
    ];

    private static readonly string[] JumpRules =
    [
        "Jump|CXCodeInst|Parameter 2|Handler|BranchPopXcXcBl|true →",
        "Jump|CXCodeInst|Parameter 2|Handler|ESJump|→",
        "No Result|CXCodeInst|Handler|Branch*",
        "No Result|CXCodeInst|Handler|ESJump"
    ];

    private static readonly string[] ProfileRules =
    [
        "Container|TestProfile",
        "Field|TestProfile|Inputs|Container",
        "Field|TestIterator|Inputs|On"
    ];

    private static readonly string[] FetchRules =
    [
        "Field|TestFetchScan|Source Rowset|On",
        "Field|TestRowset|Row|Own,Container",
        "Record|TestRow|Record"
    ];

    private static readonly string[] SortRules =
    [
        "Field|CQScanSortNew|Rowset|Own,Right,Container",
        "Field|CQScanSortNew|Push Row Executor|Own,Right,Collapse,Container",
        "Field|RowsetSorted|Sort Descriptor|Own",
        "Field|RowsetTopN|Top N Descriptor|Own",
        "Field|TOPNDES|Sort Descriptor|Own",
        "Record|RowsetSorted|Row",
        "Record|RowsetTopN|Row",
        "Sort Table|SORTDES",
        "Class Text|Sort Table Page|{Name}|{Name}",
        "Class Text|Sort Table Entry|{Name}|{Name}"
    ];

    private static readonly string[] SwitchRules =
    [
        "Field|TestValueSwitch|Values|On,Embed",
        "Field|TestValueSwitch|Selector|Current:Values",
        "Value|TestValueSwitch|Values",
        "Value|TestNull|{'NULL'}",
        "Class Text|TestNull|{Name}|NULL"
    ];

    private static readonly string[] HeapRules =
    [
        "Field|TestRowset|Data Set Session|Own,Right,Container",
        "Field|TestHeapSession|Row Scanner|Embed",
        "Field|TestHeapSession|Heap Row|Embed,Container",
        "Field|TestHeapSession|Current Row|Origin,Optional",
        "Field|TestHeapSession|Predicate Result|Value",
        "Field|TestHeapRow|Primary|Embed",
        "Field|TestHeapRow|Secondary|Embed",
        "Field|TestFragment|Row Lock Owner|Own,Container",
        "Field|TestFragment|Page Lock Owner|Own,Container",
        "Field|TestFragment|Page Handle|Nest:Page Handle",
        "Field|TestHeapRowScanner|Page Scanner|Own,Container,Embed",
        "Field|TestPageScanner|IAM Page|Embed",
        "Field|TestPageScanner|PFS Page|Embed",
        "Field|TestPageHandle|Buffer|Own,Right,Container,Origin,Embed",
        "Field|TestBuffer|Page|Value",
        "Field|TestBuffer|Latch State|Value",
        "Field|TestLockOwner|Lock|Nest:Lock",
        "Field|TestLockOwner|Mode|Value",
        "Field|TestLock|Resource Type|Value",
        "Field|TestLock|Database Id|Value",
        "Field|TestLock|Granted Mode|Value",
        "Collapse|TestLockOwner",
        "Record|TestFragment|Buffer|Slot",
        "Cached Value|CXVariant|Status||"
    ];

    private static readonly string[] IndexRules =
    [
        "Field|TestRowset|Data Set Session|Own,Right,Container",
        "Field|TestRowset|HoBt Id|Value",
        "Field|TestIndexSession|Row Scanner|Own,Right,Container",
        "Field|TestIndexSession|Current Row|Origin,Optional",
        "Field|TestIndexSession|Row|Own,Right,Container,Origin,Embed",
        "Field|TestIndexSession|Key Range|Own,Right,Container,Origin",
        "Field|TestIndexSession|B-Tree Manager|Own,Right,Container",
        "Field|TestIndexRowScanner|Row|Embed,Container",
        "Field|TestIndexRowScanner|Key Range|Own,Right,Container",
        "Field|TestIndexRowScanner|Root Page|Value",
        "Field|TestIndexRow|Page Context|Nest:Page Context",
        "Field|TestPageContext|Buffer|Own,Right,Container,Embed",
        "Field|TestPageHandle|Buffer|Own,Right,Container,Origin,Embed",
        "Field|TestBuffer|Page|Value",
        "Field|TestBuffer|Latch State|Value",
        "Field|TestBTreeManager|Buffer|Embed",
        "Field|TestKeyRange|Is Equality|Value",
        "Field|TestKeyRange|Start Key|Embed",
        "Field|TestKeyRange|End Key|Embed",
        "Field|TestKeyBindings|Key Value|Value",
        "Record|TestIndexRow|Record",
        "Record|TestBTreeManager|Buffer|Slot",
        "Key Value|TestKeyBindings|Key Value|Key Value Length|Column Count|TestIndexSession|HoBt Id",
        "Container|TestRowset|{Value?'Rowset'}|#FCF0F0|Database"
    ];

    private static readonly string[] RowsetRowOriginRules =
    [
        .. IndexRules.Where(r => !r.StartsWith("Field|TestIndexSession|Row|", StringComparison.Ordinal)),
        "Field|TestIndexSession|Row|Own,Right,Container,Embed",
        "Field|TestRowset|Row|Origin,Optional"
    ];

    private static readonly string[] LocalRules =
    [
        "Local|TestBTreeManager|Search|TestSearchInfo",
        "Field|TestSearchInfo|Is Key Found|Value"
    ];

    private static readonly string[] CallRules =
    [
        "Call|TestBTreeManager|Root|TestBTreeManager::HandleRoot",
        "Parameter|TestBTreeManager::HandleRoot|1|Traversal Mode",
        "Parameter|TestBTreeManager::HandleRoot|Return|Status|{0:int:names[2=Searched Root]}",
        "Field|TestBTreeManager::HandleRoot|Traversal Mode|Value",
        "Field|TestBTreeManager::HandleRoot|Status|Value"
    ];

    private static readonly string[] RangeRules =

    [
        "Field|TestKeyFetch|Range Arguments|Own,Embed",
        "Field|TestRange|Start Key|Link,Value",
        "Field|TestRange|End Key|Link,Value",
        "Cached Value|CXVariant|Status||"
    ];

    private static readonly string[] ParameterRules =
    [
        "Field|TestParameter|Parameter Table|On",
        "Field|TestParameterTable|Parameters|Own",
        "Field|TestParameterTable|Parameter Types|Own",
        "Field|TestTypeInfo|Parameter|Own",
        "Type|TestParameterName|Type|Type Details",
        "Class Text|TestParameterName|{Value}|{Value Type}",
        "Cached Value|CXVariant|Status||"
    ];

    private static readonly string[] ReferenceRules =
    [
        "Type|TestTyped|Type|Type Details",
        "Value|TestIdentifier|Column",
        "Embed|TestReference",
        "Value|TestReference|Name",
        "Embed|TestName",
        "Embed|TestTable",
        "Value|TestTable|Name",
        "Value|TestTable|Name Binding",
        "Embed|TestObjectName",
        "Value|TestObjectName|{Schema}.{Name}",
        "Value|TestObjectName|{Name}"
    ];

    private static ulong InstructionSize { get; } = (ulong)TestLayout.CodeInstruction.Size;

    private static ulong VariantSize { get; } = (ulong)TestLayout.RowBuffer.EntryField.Length;

    private static ulong BindingSize { get; } = (ulong)TestLayout.GetKnownSize("ColumnBinding");


    [Fact]
    public void An_Expression_Is_Named_By_Its_Operator()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x40, 1)],
                          [(2, Operator, [1]), (5, Expression + 0x10, BitConverter.GetBytes(Operator)), (20, Expression + 0x40, [1])]);

        var node = GetNode(BuildTree(store, [Construct(Expression, "TestExpression", 3)]).GetSnapshot(At(10)), Expression);

        Assert.Equal(("TestOperator", 0L), (node.Name, node.Parent));
    }

    [Fact]
    public void An_Expression_Holds_Its_Children_In_Order()
    {
        var tree = BuildTree(BuildTwoChildren(),
                             [Construct(Expression, "TestExpression", 3),
                              Construct(Child, "TestExpression", 3),
                              Construct(OtherChild, "TestExpression", 3)]);

        Assert.Equal([((long)Child, 0), ((long)OtherChild, 1)],
                     tree.GetSnapshot(At(10)).Nodes.Where(n => n.Parent == (long)Expression).Select(n => (n.Key, n.Index)));
    }

    [Fact]
    public void A_Child_Without_A_Constructor_Is_Still_Part_Of_The_Tree()
    {
        var tree = BuildTree(BuildTwoChildren(), [Construct(Expression, "TestExpression", 3), Construct(Child, "TestExpression", 3)]);

        Assert.Equal((long)Expression, GetNode(tree.GetSnapshot(At(10)), OtherChild).Parent);
    }

    [Fact]
    public void Swapping_The_Operator_Renames_The_Expression()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x40, 1), Block(OtherOperator, 0x40, 1)],
                          [(2, Operator, [1]),
                           (2, OtherOperator, [1]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (15, Expression + 0x10, BitConverter.GetBytes(OtherOperator)),
                           (30, Expression + 0x40, [1])]);

        var tree = BuildTree(store, [Construct(Expression, "TestExpression", 3)]);

        Assert.Equal(("TestOperator", "TestOtherOperator"),
                     (GetNode(tree.GetSnapshot(At(10)), Expression).Name, GetNode(tree.GetSnapshot(At(20)), Expression).Name));
    }

    [Fact]
    public void Objects_Packed_In_One_Block_Are_Separate_Nodes()
    {
        var store = Build([Block(Expression, 0x200, 2), Block(Operator, 0x40, 1), Block(OtherOperator, 0x40, 1)],
                          [(2, Operator, [1]),
                           (2, OtherOperator, [1]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (5, Expression + 0xB0 + 0x10, BitConverter.GetBytes(OtherOperator)),
                           (20, Expression + 0x40, [1]),
                           (20, Expression + 0xB0 + 0x40, [1])]);

        var tree = BuildTree(store, [Construct(Expression, "TestExpression", 3), Construct(Expression + 0xB0, "TestExpression", 4)]);

        var snapshot = tree.GetSnapshot(At(10));

        Assert.Equal(("TestOperator", "TestOtherOperator"),
                     (GetNode(snapshot, Expression).Name, GetNode(snapshot, Expression + 0xB0).Name));
    }

    [Fact]
    public void An_Object_Leaves_After_Its_Last_Use()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(5, Expression + 0x40, [1])]);

        var tree = BuildTree(store, [Construct(Expression, "TestExpression", 3)]);

        Assert.Equal((true, false), (Contains(tree.GetSnapshot(At(5)), Expression), Contains(tree.GetSnapshot(At(6)), Expression)));
    }

    [Fact]
    public void A_Tree_Hangs_Off_The_Selected_Stage()
    {
        var store = Build([Block(Expression, 0xB0, 2)],
                          [(5, Expression + 0x40, [1]), (35, Expression + 0x40, [2]), (60, Expression + 0x48, [3])]);

        TraceStage[] stages =
        [
            Compile,
            Stage("Algebrization", 10, 20, TraceStageRole.Unit, 1),
            Stage("Plan Build", 30, 90, TraceStageRole.Unit, 1)
        ];

        var tree = BuildTree(store, [Construct(Expression, "TestExpression", 3)], stages);

        var parents = (GetNode(tree.GetSnapshot(At(15), 1), Expression).Parent, GetNode(tree.GetSnapshot(At(40), 2), Expression).Parent);

        Assert.Equal((1L, 2L), parents);
    }

    [Fact]
    public void Only_The_Selected_Stage_Is_Shown()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(5, Expression + 0x40, [1]), (60, Expression + 0x48, [3])]);

        TraceStage[] stages =
        [
            Compile,
            Stage("Algebrization", 10, 20, TraceStageRole.Unit, 1),
            Stage("Plan Build", 30, 90, TraceStageRole.Unit, 1)
        ];

        var snapshot = BuildTree(store, [Construct(Expression, "TestExpression", 3)], stages).GetSnapshot(At(40), 2);

        Assert.Equal((2, "Plan Build"), (snapshot.Unit, string.Join(", ", snapshot.Nodes.Where(n => n.IsStage).Select(n => n.Name))));
    }

    [Fact]
    public void A_Selected_Stage_Shows_The_Tree_Inside_Its_Span()
    {
        TraceStage[] stages = [Compile, Stage("Algebrization", 10, 20, TraceStageRole.Unit, 1)];

        var tree = BuildTree(Build([], []), [], stages);

        Assert.Equal((At(20), At(10)), (tree.GetSnapshot(At(60), 1).Position, tree.GetSnapshot(At(5), 1).Position));
    }

    [Fact]
    public void A_Stage_With_Nested_Stages_Shows_Its_Result_Where_The_First_Nested_Stage_Starts()
    {
        TraceStage[] stages =
        [
            Compile,
            Stage("Plan Build", 30, 90, TraceStageRole.Unit, 1),
            Stage("Optimization", 40, 50, depth: 2),
            Stage("Plan Objects", 60, 70, depth: 2)
        ];

        var tree = BuildTree(Build([], []), [], stages);

        Assert.Equal((At(40), At(50)), (tree.GetResultPoint(1).Position, tree.GetResultPoint(2).Position));
    }

    [Fact]
    public void Execution_Setup_Shows_Its_Result_Where_The_Query_Run_Starts()
    {
        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Iterator Build", 130, 150, depth: 1),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1)
        ];

        var withRun = BuildTree(Build([], []), [], stages);

        var withoutRun = BuildTree(Build([], []), [], stages[..2]);

        Assert.Equal((At(160), At(200)), (withRun.GetResultPoint(1).Position, withoutRun.GetResultPoint(1).Position));
    }

    [Fact]
    public void The_End_Of_A_Stage_Still_Shows_That_Stage()
    {
        TraceStage[] stages =
        [
            Compile,
            Stage("Algebrization", 10, 20, TraceStageRole.Unit, 1),
            Stage("Plan Build", 30, 90, TraceStageRole.Unit, 1)
        ];

        var tree = BuildTree(Build([], []), [], stages);

        Assert.Equal((1, 0), (tree.GetSnapshot(At(20)).Unit, tree.GetSnapshot(At(25)).Unit));
    }

    [Fact]
    public void A_Stage_Inside_The_Current_Stage_Keeps_Its_Objects()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(45, Expression + 0x40, [1]), (60, Expression + 0x48, [3])]);

        TraceStage[] stages = [Compile, Stage("Plan Build", 30, 90, TraceStageRole.Unit, 1), Stage("Optimization", 40, 50, depth: 2)];

        var tree = BuildTree(store, [Construct(Expression, "TestExpression", 3)], stages);

        var snapshot = tree.GetSnapshot(At(48));

        Assert.Equal((2L, 1L), (GetNode(snapshot, Expression).Parent, snapshot.Nodes.Single(n => n.Key == 2).Parent));
    }

    [Fact]
    public void Group_Expressions_Hang_Off_Their_Group_In_The_Memo()
    {
        var group = TestLayout.OptimizerGroup;

        var expression = TestLayout.GroupExpression;

        var store = Build([Block(Memo, 0x100, 1),
                           Block(Group, 0x100, 1),
                           Block(GroupExpression, 0x100, 1),
                           Block(ChildGroups, 0x10, 1),
                           Block(OtherOperator, 0x40, 1)],
                          [(2, Memo, [1]),
                           (2, OtherOperator, [1]),
                           (3, Group + (ulong)group.GroupIdField.Offset, BitConverter.GetBytes(1)),
                           (4, GroupExpression + (ulong)expression.GroupIdField.Offset, BitConverter.GetBytes(1)),
                           (4, GroupExpression + (ulong)expression.ChildCountField.Offset, BitConverter.GetBytes(2)),
                           (4, GroupExpression + GetOffset("TestGroupExpression", "Operator"), BitConverter.GetBytes(OtherOperator)),
                           (4, GroupExpression + (ulong)expression.ChildGroupsField.Offset, BitConverter.GetBytes(ChildGroups)),
                           (4, ChildGroups + (ulong)expression.ChildGroupField.Offset, [0, 0, 0, 0, 2, 0, 0, 0]),
                           (20, Memo, [2]),
                           (20, Group, [2]),
                           (20, GroupExpression, [2])]);

        var tree = BuildTree(store,
                             [Construct(Memo, "TestMemo", 2),
                              Construct(Group, "TestGroup", 3),
                              Construct(GroupExpression, "TestGroupExpression", 4)]);

        var snapshot = tree.GetSnapshot(At(10));

        var groupNode = GetNode(snapshot, Group);

        var expressionNode = GetNode(snapshot, GroupExpression);

        Assert.Equal(((long)Memo, 1, (long)Group, "TestOtherOperator", "0 2"),
                     (groupNode.Parent,
                      groupNode.GroupId,
                      expressionNode.Parent,
                      expressionNode.Name,
                      string.Join(' ', expressionNode.ChildGroups)));
    }

    [Fact]
    public void A_Plan_Object_Holds_Its_Inputs()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Range, 0x100, 1), Block(Inputs, 0x10, 1)],
                          [(2, Top + 0x18, BitConverter.GetBytes(Inputs)),
                           (2, Inputs, BitConverter.GetBytes(Range)),
                           (2, Range + 0x08, [7]),
                           (20, Top, [1]),
                           (20, Range, [1])]);

        var tree = BuildTree(store, [Construct(Top, "TestPlanObject", 2), Construct(Range, "TestPlanObject", 2)]);

        var node = GetNode(tree.GetSnapshot(At(10)), Range);

        Assert.Equal(((long)Top, 0), (node.Parent, node.Index));
    }

    [Fact]
    public void A_Plan_Object_Holds_Its_Compiled_Expressions_By_Field()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Compiled, 0x80, 1)],
                          [(2, Top + 0x88, BitConverter.GetBytes(Compiled)),
                           (2, Compiled + 0x08, [1]),
                           (20, Top, [1]),
                           (20, Compiled, [1])]);

        var tree = BuildTree(store, [Construct(Top, "TestPlanObject", 2), Construct(Compiled, "TestProgram", 2)]);

        var node = GetNode(tree.GetSnapshot(At(10)), Compiled);

        Assert.Equal(((long)Top, "Expression"), (node.Parent, node.Field));
    }

    [Fact]
    public void A_Node_Knows_Its_Field_Offsets_Its_Size_And_The_Address_Of_The_Field_That_Points_At_It()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Compiled, 0x80, 1)],
                          [(2, Top + 0x88, BitConverter.GetBytes(Compiled)),
                           (2, Compiled + 0x08, [1]),
                           (20, Top, [1]),
                           (20, Compiled, [1])]);

        var snapshot = BuildTree(store, [Construct(Top, "TestPlanObject", 2), Construct(Compiled, "TestProgram", 2)]).GetSnapshot(At(10));

        var (top, compiled) = (GetNode(snapshot, Top), GetNode(snapshot, Compiled));

        Assert.Equal((0x88, true, Top + 0x88, 0UL),
                     (top.FieldOffsets["Expression"], top.ObjectSize >= 0x90, compiled.FieldAddress, top.FieldAddress));
    }

    [Fact]
    public void A_Constant_Shows_Its_Value_And_Type()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Constant, 0x78, 1)],
                          [(2, Constant + 0x18, BitConverter.GetBytes(0x138UL)),
                           (2, Constant + 0x28, BitConverter.GetBytes(0xA0004UL)),
                           (2, Constant + 0x48, [0, 0x38, 0, 0, 0, 0, 0, 0]),
                           (2, Constant + 0x50, BitConverter.GetBytes(2L)),
                           (2, Constant + 0x58, BitConverter.GetBytes(0L)),
                           (5, Expression + 0x10, BitConverter.GetBytes(Constant)),
                           (20, Expression + 0x40, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Constant ? "TestConstant" : null,
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules("Type|TestTyped|Type|Type Details", "Field|TestConstant|Value|Variant"));

        var node = GetNode(tree.GetSnapshot(At(10)), Expression);

        Assert.Equal(("2", "int NOT NULL"), (node.Value, node.ValueType));
    }

    [Fact]
    public void An_Identifier_Shows_The_Text_Name_Of_Its_Reference()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x40, 1), Block(Name, 0x20, 1)],
                          [(2, Identifier + 0x18, BitConverter.GetBytes(0x3A7UL)),
                           (2, Identifier + 0x28, BitConverter.GetBytes(0x3400D008_00000064UL)),
                           (2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x28, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("TextField"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new() { [Identifier] = "TestIdentifier", [Column] = "TestTextReference" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var node = GetNode(tree.GetSnapshot(At(10)), Expression);

        Assert.Equal(("TextField", "varchar(100) NOT NULL"), (node.Value, node.ValueType));
    }

    [Fact]
    public void An_Identifier_Shows_The_Name_Its_Reference_Leads_To()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x40, 1), Block(QualifiedName, 0x20, 1),
                           Block(Name, 0x20, 1)],
                          [(2, Identifier + 0x18, BitConverter.GetBytes(0x38UL)),
                           (2, Identifier + 0x28, BitConverter.GetBytes(0xA0004UL)),
                           (2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (2, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("Expr1002"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Identifier] = "TestIdentifier",
            [Column] = "TestReference",
            [QualifiedName] = "TestName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        Assert.Equal("Expr1002", GetNode(tree.GetSnapshot(At(10)), Expression).Value);
    }

    [Fact]
    public void A_Reference_Links_To_The_Table_That_Provides_It()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x150, 1), Block(Table, 0x100, 1),
                           Block(ObjectName, 0x40, 1), Block(Name, 0x40, 1)],
                          [(2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x80, BitConverter.GetBytes(Table)),
                           (2, Table + 0xF0, BitConverter.GetBytes(ObjectName)),
                           (2, ObjectName + 0x20, BitConverter.GetBytes(Name)),
                           (2, Name, System.Text.Encoding.Unicode.GetBytes("ClusteredTable")),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Identifier] = "TestIdentifier",
            [Column] = "TestTextReference",
            [Table] = "TestTable",
            [ObjectName] = "TestObjectName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        var table = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal((reference.Key, "Table", "ClusteredTable", false),
                     (table.Parent, table.Field, table.Value, snapshot.Nodes.Any(n => n.Address == ObjectName)));
    }

    [Fact]
    public void An_Embedded_Reference_Folds_The_Name_It_Takes_Its_Value_From()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x40, 1), Block(QualifiedName, 0x20, 1),
                           Block(Name, 0x20, 1)],
                          [(2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (2, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("Expr1002"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Identifier] = "TestIdentifier",
            [Column] = "TestReference",
            [QualifiedName] = "TestName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(((long)Expression, "Column", TraceTreeNodeType.EmbeddedObject, "Expr1002", false),
                     (reference.Parent,
                      reference.Field,
                      reference.Type,
                      reference.Value,
                      snapshot.Nodes.Any(n => n.Address == QualifiedName)));
    }

    [Fact]
    public void An_Operator_Links_Down_To_The_Name_Of_Its_Table()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Table, 0x100, 1), Block(ObjectName, 0x40, 1),
                           Block(Name, 0x40, 1), Block(Schema, 0x10, 1)],
                          [(2, Operator + 0x28, BitConverter.GetBytes(Table)),
                           (2, Table + 0xF0, BitConverter.GetBytes(ObjectName)),
                           (2, ObjectName + 0x18, BitConverter.GetBytes(Schema)),
                           (2, ObjectName + 0x20, BitConverter.GetBytes(Name)),
                           (2, Schema, System.Text.Encoding.Unicode.GetBytes("dbo")),
                           (2, Name, System.Text.Encoding.Unicode.GetBytes("ClusteredTable")),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Operator] = "TestGet",
            [Table] = "TestTable",
            [ObjectName] = "TestObjectName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var snapshot = tree.GetSnapshot(At(10));

        var table = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal(((long)Expression, "Table", "dbo.ClusteredTable", false),
                     (table.Parent, table.Field, table.Value, snapshot.Nodes.Any(n => n.Address == ObjectName)));
    }

    [Fact]
    public void A_Second_Value_Line_Gives_The_Value_When_The_First_Has_None()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Table, 0x100, 1), Block(ObjectName, 0x40, 1),
                           Block(Name, 0x40, 1)],
                          [(2, Operator + 0x28, BitConverter.GetBytes(Table)),
                           (2, Table + 0xE0, BitConverter.GetBytes(ObjectName)),
                           (2, ObjectName + 0x20, BitConverter.GetBytes(Name)),
                           (2, Name, System.Text.Encoding.Unicode.GetBytes("HeapTable")),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Operator] = "TestGet",
            [Table] = "TestTable",
            [ObjectName] = "TestObjectName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        Assert.Equal("HeapTable", tree.GetSnapshot(At(10)).Nodes.Single(n => n.Address == Table).Value);
    }

    [Fact]
    public void A_Reference_Linked_From_Two_Identifiers_Is_One_Node_Linked_From_Both()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Child, 0xB0, 2), Block(OtherChild, 0xB0, 2), Block(Children, 0x10, 2),
                           Block(Identifier, 0x60, 1), Block(Column, 0x40, 1), Block(Name, 0x40, 1)],
                          [(2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x28, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("TextField"), 0, 0]),
                           (4, Expression + 0x18, BitConverter.GetBytes(2)),
                           (4, Expression + 0x20, BitConverter.GetBytes(Children)),
                           (4, Children, BitConverter.GetBytes(Child)),
                           (4, Children + 8, BitConverter.GetBytes(OtherChild)),
                           (5, Child + 0x10, BitConverter.GetBytes(Identifier)),
                           (5, OtherChild + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new() { [Identifier] = "TestIdentifier", [Column] = "TestTextReference" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        var other = GetNode(snapshot, reference.Parent == (long)Child ? OtherChild : Child);

        Assert.Equal((TraceTreeNodeType.LinkedObject, "TextField", true),
                     (reference.Type, reference.Value, other.Links.Contains(reference.Key)));
    }

    [Fact]
    public void A_Value_Bound_In_Execution_Hangs_Under_The_Reference_That_Made_It()
    {
        var store = Build([Block(Compiled, 0x40, 1), Block(Column, 0x50, 1)], [(150, Compiled + 0x08, [1]), (160, Compiled + 0x10, [2])]);

        TraceStage[] stages = [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)];

        Dictionary<ulong, string> classes = new() { [Column] = "TestReference" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "TestValue", 150)],
                                       References = new Dictionary<ulong, ulong> { [Compiled] = Column }
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules());

        var snapshot = tree.GetSnapshot(At(155));

        var value = GetNode(snapshot, Compiled);

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((reference.Key, "Bound Value", 1L, "TestReference", At(200)),
                     (value.Parent, value.Field, reference.Parent, reference.Name, tree.ToPosition));
    }

    [Fact]
    public void A_Reference_Leads_To_The_Value_Its_Later_Bind_Returns_And_That_Value_To_Its_Input()
    {
        var store = Build([Block(Compiled, 0x40, 1), Block(Column, 0x50, 1), Block(RuntimeValue, 0x20, 1), Block(Name, 0x50, 1)],
                          [(150, Compiled + 0x08, [1]),
                           (150, RuntimeValue, BitConverter.GetBytes(PrimaryVtable)),
                           (150, RuntimeValue + 0x18, BitConverter.GetBytes(Name)),
                           (160, Compiled + 0x10, [2])]);

        TraceStage[] stages = [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)];

        Dictionary<ulong, string> classes = new() { [Column] = "TestReference", [RuntimeValue] = "TestSwitch", [Name] = "TestReference" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "TestValue", 150)],
                                       References = new Dictionary<ulong, ulong> { [Compiled] = Column },
                                       BoundValues = new Dictionary<ulong, (ulong, TracePosition)>
                                       {
                                           [Column] = (RuntimeValue, At(170)),
                                           [Name] = (Compiled, At(150))
                                       }
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules("Field|TestSwitch|Input|Link"));

        var snapshot = tree.GetSnapshot(At(155));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        var value = GetNode(snapshot, RuntimeValue);

        Assert.Equal((reference.Key, "Bound Value", "Input"),
                     (value.Parent, value.Field, value.LinkFields.GetValueOrDefault((long)Compiled)));
    }

    [Fact]
    public void A_Value_Finds_Its_Reference_Through_Its_Back_Pointer()
    {
        var store = Build([Block(Compiled, 0x58, 1), Block(Column, 0x50, 1)],
                          [(150, Compiled + 0x40, BitConverter.GetBytes(Column)), (160, Compiled + 0x10, [2])]);

        TraceStage[] stages = [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)];

        Dictionary<ulong, string> classes = new() { [Column] = "TestReference" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "TestValue", 150)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules());

        var snapshot = tree.GetSnapshot(At(155));

        Assert.Equal(snapshot.Nodes.Single(n => n.Address == Column).Key, GetNode(snapshot, Compiled).Parent);
    }

    [Fact]
    public void A_Field_A_Derived_Class_Declares_Again_Is_Followed_Once()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x80, 1), Block(Top, 0x40, 1),
                           Block(Range, 0x40, 1)],
                          [(2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x50, BitConverter.GetBytes(Top)),
                           (2, Column + 0x58, BitConverter.GetBytes(Range)),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Identifier] = "TestIdentifier",
            [Column] = "TestDerivedReference",
            [Top] = "TestPlanObject",
            [Range] = "TestPlanObject"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules());

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal([Range], snapshot.Nodes.Where(n => n.Parent == reference.Key && n.Field == "Producer").Select(n => n.Address));
    }

    [Fact]
    public void An_Embedded_Object_Shows_Its_Value_And_Folds_The_Name_It_Takes_It_From()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x40, 1), Block(Table, 0x300, 1),
                           Block(ObjectName, 0x40, 1), Block(Name, 0x40, 1), Block(Range, 0x80, 1), Block(Schema, 0x40, 1)],
                          [(2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x28, BitConverter.GetBytes(Table)),
                           (2, Table + 0xA8, BitConverter.GetBytes(Range)),
                           (2, Table + 0x270, BitConverter.GetBytes(ObjectName)),
                           (2, ObjectName + 0x20, BitConverter.GetBytes(Name)),
                           (2, Name, System.Text.Encoding.Unicode.GetBytes("ClusteredTable")),
                           (2, Range + 0x68, BitConverter.GetBytes(Schema)),
                           (2, Schema, System.Text.Encoding.Unicode.GetBytes("pk_ClusteredTable")),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Identifier] = "TestIdentifier",
            [Column] = "TestTableReference",
            [Table] = "TestMetadata",
            [ObjectName] = "TestObjectName",
            [Range] = "TestIndex"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules("Embed|TestMetadata",
                                                     "Value|TestMetadata|Name",
                                                     "Embed|TestIndex",
                                                     "Value|TestIndex|Name",
                                                     "Embed|TestObjectName",
                                                     "Value|TestObjectName|{Name}"));

        var snapshot = tree.GetSnapshot(At(10));

        var table = snapshot.Nodes.Single(n => n.Address == Table);

        var index = snapshot.Nodes.Single(n => n.Address == Range);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, "ClusteredTable", table.Key, "pk_ClusteredTable", false),
                     (table.Type, table.Detail, index.Parent, index.Detail, snapshot.Nodes.Any(n => n.Address == ObjectName)));
    }

    [Fact]
    public void A_Column_List_Shows_Its_Field_And_The_Values_Of_Its_Columns()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Child, 0x40, 1), Block(OtherChild, 0x40, 1),
                           Block(Inputs, 0x10, 1), Block(ChildGroups, 0x10, 1), Block(Column, 0x70, 1), Block(Table, 0x70, 1),
                           Block(QualifiedName, 0x20, 1), Block(ObjectName, 0x20, 1), Block(Name, 0x20, 1), Block(Schema, 0x20, 1)],
                          [(2, Operator + 0x18, BitConverter.GetBytes(Child)),
                           (2, Operator + 0x20, BitConverter.GetBytes(OtherChild)),
                           (2, Child + 0x1C, BitConverter.GetBytes(2)),
                           (2, Child + 0x28, BitConverter.GetBytes(Inputs)),
                           (2, Inputs, [.. BitConverter.GetBytes(Column), .. BitConverter.GetBytes(Table)]),
                           (2, OtherChild + 0x1C, BitConverter.GetBytes(1)),
                           (2, OtherChild + 0x28, BitConverter.GetBytes(ChildGroups)),
                           (2, ChildGroups, BitConverter.GetBytes(Column)),
                           (2, Column + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (2, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("Expr1002"), 0, 0]),
                           (2, Table + 0x10, BitConverter.GetBytes(ObjectName)),
                           (2, ObjectName + 0x08, BitConverter.GetBytes(Schema)),
                           (2, Schema, [.. System.Text.Encoding.Unicode.GetBytes("Expr1003"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Operator] = "TestAggregate",
            [Child] = "TestColumnList",
            [OtherChild] = "TestColumnList",
            [Column] = "TestReference",
            [Table] = "TestReference",
            [QualifiedName] = "TestName",
            [ObjectName] = "TestName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules([.. ReferenceRules,
                                                      "Embed|TestColumnList",
                                                      "Value|TestColumnList|Columns",
                                                      "Class Text|TestColumnList|{Field}|{Value}"]));

        var snapshot = tree.GetSnapshot(At(10));

        var rows = snapshot.Nodes.Where(n => n.Parent == (long)Expression).Select(n => $"{n.Title} | {n.Detail}");

        Assert.Equal(("Output | Expr1002, Expr1003; Group By | Expr1002", false),
                     (string.Join("; ", rows), snapshot.Nodes.Any(n => n.Address == Column)));
    }

    [Fact]
    public void A_Reference_Shows_The_Reference_It_Leads_To_Under_It()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Column, 0xC8, 1), Block(Table, 0x70, 1),
                           Block(QualifiedName, 0x20, 1), Block(Name, 0x20, 1)],
                          [(2, Operator + 0x40, BitConverter.GetBytes(Column)),
                           (2, Column + 0x60, BitConverter.GetBytes(Table)),
                           (2, Table + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (2, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("Expr1002"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Operator] = "TestProjection",
            [Column] = "TestTextReference",
            [Table] = "TestReference",
            [QualifiedName] = "TestName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var snapshot = tree.GetSnapshot(At(10));

        var calculation = snapshot.Nodes.Single(n => n.Address == Column);

        var optimizer = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal(("Column", calculation.Key, "Expr1002"), (calculation.Detail, optimizer.Parent, optimizer.Detail));
    }

    [Fact]
    public void A_Detail_That_Only_Names_Its_Field_Has_No_Value_Length()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Column, 0xC8, 1), Block(Table, 0x70, 1),
                           Block(QualifiedName, 0x20, 1), Block(Name, 0x20, 1)],
                          [(2, Operator + 0x40, BitConverter.GetBytes(Column)),
                           (2, Column + 0x60, BitConverter.GetBytes(Table)),
                           (2, Table + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (2, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("Expr1002"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Operator] = "TestProjection",
            [Column] = "TestTextReference",
            [Table] = "TestReference",
            [QualifiedName] = "TestName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ReferenceRules));

        var column = tree.GetSnapshot(At(10)).Nodes.Single(n => n.Address == Column);

        Assert.Equal(("Column", 0), (column.Detail, column.MaximumDetailLength));
    }

    [Fact]
    public void An_Interface_Leads_To_The_Object_It_Belongs_To()
    {
        var expression = TestLayout.Expression;

        var interfaceOffset = GetOffset("TestOwnedReference", "Interface");

        var store = Build([Block(Compiled, 0x80, 1), Block(Inputs, 0x10, 1), Block(Column, 0x70, 1), Block(QualifiedName, 0x20, 1),
                           Block(Name, 0x20, 1)],
                          [(5, Compiled + (ulong)expression.OperandsField.Offset, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + (ulong)expression.OperandCountField.Offset, BitConverter.GetBytes(1)),
                           (5, Inputs, BitConverter.GetBytes(Column + interfaceOffset)),
                           (5, Column + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (5, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (5, Name, [.. System.Text.Encoding.Unicode.GetBytes("Id"), 0, 0]),
                           (40, Compiled, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Column + interfaceOffset] = "TestOperand",
            [Column] = "TestOwnedReference",
            [QualifiedName] = "TestName"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules([.. ReferenceRules,
                                                      "Node|CEsComp|Compiled Expression|",
                                                      "Interface|TestOperand|TestOwnedReference|TestOwnedReference|Interface|Owner",
                                                      "Class Text|TestOperand|{Name}|{Value},{!Value}Operand {Index}"]));

        var snapshot = tree.GetSnapshot(At(10));

        var operand = snapshot.Nodes.Single(n => n.Address == Column + interfaceOffset);

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(((long)Compiled, "Operand 0", operand.Key, "Owner", "Id"),
                     (operand.Parent, operand.Detail, reference.Parent, reference.Field, reference.Value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_Operand_Is_Embedded_In_The_Instruction_That_Uses_It_When_The_Instruction_Embeds_Its_Operands(bool isEmbedded)
    {
        var expression = TestLayout.Expression;

        var code = TestLayout.CodeInstruction;

        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x40, 1), Block(Inputs, 0x10, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + (ulong)expression.InstructionsField.Offset, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + (ulong)expression.OperandsField.Offset, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + (ulong)expression.OperandCountField.Offset, BitConverter.GetBytes(1)),
                           (5, Inputs, BitConverter.GetBytes(Constant)),
                           (5, Instructions + (ulong)code.HandlerField.Offset, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + (ulong)code.StackChangeField.Offset, BitConverter.GetBytes(-1)),
                           (5, Instructions + (ulong)code.FirstParameterField.Offset, BitConverter.GetBytes(0)),
                           (5, Constant, BitConverter.GetBytes(PrimaryVtable)),
                           (40, Compiled, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Constant ? "TestOperand" : null,
                                       GetSymbolText = a => a == LoadHandler ? "TestOperand::Load" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules([.. isEmbedded ? ["Field|CXCodeInst|Operands|Embed"] : Array.Empty<string>(),
                                                      "Node|CEsComp|Compiled Expression|",
                                                      "Embed|CXCodeInst",
                                                      "Reference|CXCodeInst|Parameter 1|Operands|Stack Change|-1|All"]));

        var snapshot = tree.GetSnapshot(At(10));

        var instruction = snapshot.Nodes.Single(n => n.Address == Instructions);

        var operand = snapshot.Nodes.Single(n => n.Address == Constant);

        Assert.Equal((instruction.Key, isEmbedded ? TraceTreeNodeType.EmbeddedObject : TraceTreeNodeType.LinkedObject),
                     (operand.Parent, operand.Type));
    }

    [Fact]
    public void A_Named_Value_Shows_Its_Name_And_Value_On_The_Instruction_That_Loads_It()
    {
        var expression = TestLayout.Expression;

        var code = TestLayout.CodeInstruction;

        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x40, 1), Block(Inputs, 0x10, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + (ulong)expression.InstructionsField.Offset, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + (ulong)expression.OperandsField.Offset, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + (ulong)expression.OperandCountField.Offset, BitConverter.GetBytes(1)),
                           (5, Inputs, BitConverter.GetBytes(Constant)),
                           (5, Instructions + (ulong)code.HandlerField.Offset, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + (ulong)code.StackChangeField.Offset, BitConverter.GetBytes(-1)),
                           (5, Instructions + (ulong)code.FirstParameterField.Offset, BitConverter.GetBytes(0)),
                           (5, Constant + 0x10, [0, 0x38, 0, 0, 0, 0, 0, 0]),
                           (5, Constant + 0x18, BitConverter.GetBytes(2L)),
                           (5, Constant + 0x20, BitConverter.GetBytes(0L)),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (5, Constant + 0x40, BitConverter.GetBytes(0xA0004UL)),
                           (40, Compiled, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Constant ? "TestConstantValue" : null,
                                       GetSymbolText = a => a == LoadHandler ? "TestConstantValue::Load" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules("Node|CEsComp|Compiled Expression|",
                                                     "Embed|CXCodeInst",
                                                     "Embed|TestConstantValue",
                                                     "Named Value|TestConstantValue",
                                                     "Field|TestConstantValue|Value|Variant",
                                                     "Type|TestConstantValue|Type|Type Details",
                                                     "Reference|CXCodeInst|Parameter 1|Operands|Stack Change|-1|All",
                                                     "Value|CXCodeInst|Operands"));

        var snapshot = tree.GetSnapshot(At(10));

        var instruction = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("2", "TestConstantValue", false),
                     (instruction.Detail, instruction.ValueName, snapshot.Nodes.Any(n => n.Address == Constant)));
    }

    [Fact]
    public void An_Operand_With_A_Node_Of_Its_Own_Shows_Its_Name_And_Value_On_The_Instruction_That_Loads_It()
    {
        var snapshot = BuildExecution(loadsOperand: true, isRun: true).GetSnapshot(At(160), 2);

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("TestRuntimeValue", "42", true),
                     (load.ValueName, load.Detail, snapshot.Nodes.Any(n => n.Name == "TestRuntimeValue")));
    }

    [Theory]
    [InlineData((byte)0, false)]
    [InlineData((byte)1, true)]
    public void A_Statement_Output_Program_Sits_Idle_On_A_Row_The_Scan_Sends_Itself(byte directSelect, bool expected)
    {
        var snapshot = BuildExecution(loadsOperand: true,
                                      directSelect: directSelect,
                                      fills: [(RowBuffer, RuntimeValue, At(155), null)],
                                      isRun: true)
            .GetSnapshot(At(160), 2, flowsAfter: At(150));

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        var executor = snapshot.Nodes.Single(n => n.Address == Executor).Key;

        Assert.Equal((expected, expected ? "Operand 0" : "42", !expected, !expected),
                     (executor == value.IdleRoot,
                      load.Detail,
                      value.IsUpdated,
                      value.Sources.Count > 0));
    }

    [Theory]
    [InlineData((byte)0, true)]
    [InlineData((byte)1, false)]
    public void An_Idle_Statement_Output_Program_Marks_No_Current_Instruction(byte directSelect, bool expected)
        => Assert.Equal(expected,
                        BuildExecution(directSelect: directSelect, isRun: true).GetSnapshot(At(160), 2)
                                                                   .Nodes.Single(n => n.Address == Instructions + InstructionSize)

                                                                   .IsCurrent);

    [Theory]
    [InlineData(null, true)]
    [InlineData((byte)0, false)]
    public void A_Labelled_Fill_Leads_Its_Value_Unless_The_Row_Takes_Another_Path(byte? directSelect, bool expected)
    {
        var snapshot = BuildExecution(directSelect: directSelect, fills: [(RowBuffer, RuntimeValue, At(155), "Direct Select")], isRun: true)
            .GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        Assert.Equal((expected, !expected), (value.Sources.Contains(buffer.Key), buffer.IdleFills.Contains(value.Key)));
    }

    [Fact]
    public void Execution_Setup_Shows_The_Iterators_Without_Their_Plan_Objects()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Compiled, 0x80, 1), Block(Iterator, 0xE8, 140)],
                          [(50, Top + 0x0C, [1]),
                           (50, Compiled + 0x20, [1]),
                           (150, Iterator + 0x10, BitConverter.GetBytes(Top)),
                           (160, Top + 0x0C, [2]),
                           (160, Compiled + 0x20, [2])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Top ? "TestPlanObject" : null,
                                       Constructions = [Construct(Top, "TestPlanObject", 50),
                                                        Construct(Compiled, "CEsComp", 50),
                                                        Construct(Iterator, "TestIterator", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(RunStageRules));

        var snapshot = tree.GetSnapshot(At(160), 1);

        Assert.Equal((false, true, false), (Contains(snapshot, Top), Contains(snapshot, Iterator), Contains(snapshot, Compiled)));
    }

    [Fact]
    public void Execution_Setup_Keeps_A_Compiled_Expression_Only_When_The_Stage_Reads_It()
    {
        var store = BuildWithReads([Block(Top, 0xB0, 1), Block(Compiled, 0x80, 1), Block(Expression, 0x80, 1)],
                                   [(50, Top + 0x0C, [1]),
                                    (50, Compiled + 0x20, [1]),
                                    (50, Expression + 0x20, [1]),
                                    (160, Top + 0x0C, [2]),
                                    (160, Compiled + 0x20, [2]),
                                    (160, Expression + 0x20, [2])],
                                   [(150, Compiled + 0x18, 8), (250, Expression + 0x18, 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Top ? "TestPlanObject" : null,
                                       Constructions = [Construct(Top, "TestPlanObject", 50),
                                                        Construct(Compiled, "CEsComp", 50),
                                                        Construct(Expression, "CEsComp", 50)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(RunStageRules));

        var snapshot = tree.GetSnapshot(At(160), 1);

        Assert.Equal((true, false), (Contains(snapshot, Compiled), Contains(snapshot, Expression)));
    }

    [Fact]
    public void A_Reference_Named_By_A_Call_Shows_That_Name()
    {
        var snapshot = BuildBoundOutput(new Dictionary<ulong, string> { [Column] = "TextField" }).GetSnapshot(At(160));

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(("TestColumnReference", "TextField"), (column.Title, column.Detail));
    }

    [Fact]
    public void An_Expression_Run_By_The_Statement_Stays_When_The_Stage_Does_Not_Read_It()
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1]),
                                    (160, Compiled + 0x20, [2])],
                                   [(250, Compiled + 0x18, 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(ExecutionRules));

        Assert.True(Contains(tree.GetSnapshot(At(160), 1), Compiled));
    }

    [Fact]
    public void Execution_Setup_Shows_The_Output_Expression_Under_The_Statement_That_Runs_It()
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1]),
                                    (160, Compiled + 0x20, [2])],
                                   [(140, Compiled + 0x18, 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(ExecutionRules));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var statement = snapshot.Nodes.Single(n => n.Address == Statement);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor);

        var program = snapshot.Nodes.Single(n => n.Address == Compiled);

        Assert.Equal((TraceTreeNodeType.Statement, statement.Key, "Output Executor", executor.Key, "Program"),
                     (statement.Type, executor.Parent, executor.Field, program.Parent, program.Field));
    }

    [Fact]
    public void Tokenization_Is_Listed_Before_Parse_Without_Taking_Its_Nodes()
    {
        var parse = Stage("Parse", 0, 40, TraceStageRole.Parse);

        var compile = Stage("Compilation", 50, 100, TraceStageRole.Compilation);

        var tree = TraceTree.Build(new FakeTraceRepository(Build([], [])) { Constructions = [] },
                                   compile,
                                   [parse, compile],
                                   definition: Rules("Section|Tokenization|Parse"));

        var names = string.Join(", ", tree.Stages.Select(s => s.Name));

        Assert.Equal(("Tokenization, Parse, Compilation", true, -1, 1),
                     (names, tree.Stages[0].IsSection, tree.GetStageParent(1), tree.GetLatestStage(At(20))));
    }

    [Fact]
    public void The_Top_Of_A_Query_Spec_Is_Labelled_By_Its_Child_Slot()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Children, 0x20, 2), Block(Child, 0xB0, 2),
                           Block(OtherOperator, 0x60, 1)],
                          [(2, OtherOperator + 0x40, BitConverter.GetBytes(4)),
                           (4, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (4, Expression + 0x18, BitConverter.GetBytes(4)),
                           (4, Expression + 0x20, BitConverter.GetBytes(Children)),
                           (4, Children + 0x18, BitConverter.GetBytes(Child)),
                           (4, Child + 0x10, BitConverter.GetBytes(OtherOperator)),
                           (20, Expression + 0x40, [1]),
                           (20, Child + 0x40, [1])]);

        Dictionary<ulong, string> classes = new() { [Operator] = "TestQuerySpecification", [OtherOperator] = "TestConstantOperator" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Expression, "TestExpression", 3), Construct(Child, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules("Role|TestQuerySpecification|3|Top", "Text|Expression|{Name}|{Role}"));

        var top = tree.GetSnapshot(At(10)).Nodes.Single(n => n.Address == Child);

        Assert.Equal(("TestConstantOperator", "Top"), (top.Title, top.Detail));
    }

    [Fact]
    public void A_Comparison_Shows_Its_Comparison_Type()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1)],
                          [(2, Operator + 0x40, BitConverter.GetBytes(2)),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Operator ? "TestComparison" : null,
                                       Constructions = [Construct(Expression, "TestExpression", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules("Text|Expression|{Name}|{Operation}"));

        var node = GetNode(tree.GetSnapshot(At(10)), Expression);

        Assert.Equal(("TestComparison", "Equal"), (node.Title, node.Detail));
    }

    [Fact]
    public void An_Iterator_Hangs_Under_Its_Plan_Object()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Iterator, 0xE8, 140)],
                          [(50, Top + 0x0C, [1]), (150, Iterator + 0x10, BitConverter.GetBytes(Top)), (160, Top + 0x0C, [2])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Top ? "TestPlanObject" : null,
                                       Constructions = [Construct(Top, "TestPlanObject", 50), Construct(Iterator, "TestIterator", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules("Parent|Iterator|Plan Object|Iterator"));

        var iterator = GetNode(tree.GetSnapshot(At(160)), Iterator);

        Assert.Equal((TraceTreeNodeType.Iterator, (long)Top, "Iterator"), (iterator.Type, iterator.Parent, iterator.Field));
    }

    [Fact]
    public void A_Call_That_Hands_An_Object_Memory_To_Fill_Links_Them_Once_It_Has_Run()
    {
        var store = Build([Block(Wrapper, 0xE8, 140), Block(Wrapped, 0x10, 140), Block(Iterator, 0xE8, 140)],
                          [(150, Wrapper + 0x08, BitConverter.GetBytes(Wrapped)),
                           (150, Wrapped, BitConverter.GetBytes(Iterator)),
                           (150, Iterator + 0x20, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Wrapper, "TestProfile", 140), Construct(Iterator, "TestIterator", 140)],
                                       Fills = [(Iterator + 0x10, Wrapper, At(170), null)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. ProfileRules]));

        bool IsFilled(ulong position)
            => GetNode(tree.GetSnapshot(At(position), 2), Iterator) is var node
               && node.Fills.Contains((long)Wrapper)
               && !node.IdleFills.Contains((long)Wrapper);

        Assert.Equal((false, true), (IsFilled(160), IsFilled(180)));
    }

    [Fact]
    public void An_Output_Row_Reads_Each_Column_From_What_Its_Send_Was_Handed()
    {
        var tree = BuildSentRow(isRun: true);

        string? GetValue(ulong position) => tree.GetSnapshot(At(position), 2).Nodes.Single(n => n.Name == "TestColumn").Detail;

        Assert.Equal(("Id", "20"), (GetValue(160), GetValue(180)));
    }

    [Fact]
    public void An_Output_Row_With_No_Fill_Takes_Each_Column_From_The_Value_Its_Output_Program_Sends()
    {
        var column = BuildSentRow(valueClass: "TestClientRow", hasProgram: true, isRun: true, isFilled: false)
            .GetSnapshot(At(180), 2)
            .Nodes
            .Single(n => n.Name == "TestColumn");

        Assert.Equal("NULL", column.Detail);
    }

    [Fact]
    public void An_Output_Row_Keeps_What_Its_Last_Fill_Wrote_Rather_Than_What_Its_Output_Program_Holds_Now()
    {
        var column = BuildSentRow(valueClass: "TestClientRow", hasProgram: true, isRun: true)
            .GetSnapshot(At(180), 2)
            .Nodes
            .Single(n => n.Name == "TestColumn");

        Assert.Equal("20", column.Detail);
    }

    [Fact]
    public void A_Row_The_Stage_Writes_Hangs_From_What_Writes_It_With_No_Other_Line()
    {
        var snapshot = BuildSentRow(isRun: true).GetSnapshot(At(180), 2);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor);

        Assert.Equal((false, false, executor.Key),
                     (snapshot.Nodes.Any(n => n.Links.Contains(column.Key)), executor.Fills.Contains(column.Key), column.Parent));
    }

    [Fact]
    public void A_Stage_Hangs_Its_Row_From_The_First_Writer_Before_It_Writes()
    {
        var snapshot = BuildSentRow(isRun: true).GetSnapshot(At(160), 2);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(snapshot.Nodes.Single(n => n.Address == Executor).Key, column.Parent);
    }

    [Fact]
    public void An_Object_Hangs_The_Row_It_Wrote_Without_Listing_It()
    {
        var snapshot = BuildSentRow(isRun: true).GetSnapshot(At(180), 2);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((executor.Key, "Current Instruction"),
                     (column.Parent, string.Join(",", executor.Properties.Select(p => p.Name))));
    }

    [Fact]
    public void An_Executor_Lists_Its_Current_Instruction_Blank_Before_It_Has_One()
    {
        var executor = BuildSentRow(isRun: true).GetSnapshot(At(180), 2).Nodes.Single(n => n.Address == Executor);

        Assert.Equal(string.Empty, executor.Properties.Single(p => p.Name == "Current Instruction").Value);
    }

    [Fact]
    public void A_Client_Row_Hangs_The_Row_It_Writes_With_No_Node_For_Where_It_Sends()
    {
        var snapshot = BuildSentRow(valueClass: "TestClientRow", isOperand: true, isRun: true).GetSnapshot(At(180), 2);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(snapshot.Nodes.Single(n => n.Address == Value).Key, column.Parent);
    }

    [Fact]
    public void A_Client_Row_An_Output_Program_Writes_Through_Hangs_Below_The_Node_That_Leads_To_It()
    {
        var snapshot = BuildSentRow(valueClass: "TestClientRow", isOperand: true).GetSnapshot(At(180), 1);

        Assert.True(snapshot.Nodes.Single(n => n.Address == Value).IsOwned);
    }

    [Fact]
    public void A_Fill_Into_A_Sent_Row_Draws_No_Line_When_The_Same_Object_Fills_Its_Sender()
    {
        var snapshot = BuildSentRow(valueClass: "TestClientRow",
                                    isOperand: true,
                                    fills: [(Range, Value, At(170), null), (Range, Column, At(170), null)],
                                    isRun: true).GetSnapshot(At(180), 2);

        var (value, column) = (snapshot.Nodes.Single(n => n.Address == Value).Key, snapshot.Nodes.Single(n => n.Address == Column).Key);

        var fillers = snapshot.Nodes.Where(n => n.Fills.Contains(value)).ToList();

        Assert.Equal((1, false), (fillers.Count, fillers.Exists(n => n.Fills.Contains(column))));
    }

    [Fact]
    public void A_Sent_Row_Sits_Below_Its_Sender_On_Its_Panel()
    {
        var snapshot = BuildSentRow(valueClass: "TestClientRow", isOperand: true, isRun: true).GetSnapshot(At(180), 2);

        var sender = snapshot.Nodes.Single(n => n.Address == Value);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(("Query Output", "Query Output", true), (sender.Panel, column.Panel, column.IsOwned));
    }

    [Fact]
    public void A_Statement_Row_No_Executor_Writes_Into_Is_Left_Out()
    {
        var snapshot = BuildSentRow([(Top, Column, At(170))]).GetSnapshot(At(180));

        Assert.DoesNotContain(snapshot.Nodes, n => n.Address == Column || n.Name == "TestColumn");
    }

    [Fact]
    public void A_Statement_Row_A_Client_Row_Writes_Into_Is_Shown()
    {
        var snapshot = BuildSentRow([(Value, Column, At(170))], "TestClientRow", isRun: true).GetSnapshot(At(180), 2);

        Assert.Contains(snapshot.Nodes, n => n.Address == Column);
    }

    [Fact]
    public void A_Client_Row_That_Writes_Into_No_Node_Draws_No_Node_For_Where_It_Sends()
    {
        var store = Build([Block(Iterator, 0x220, 140), Block(Value, 0x10, 140)],
                          [(150, Iterator + GetOffset("CQScanRowsetNew", "Client Row"), BitConverter.GetBytes(Value)),
                           (150, Value + 0x08, [1])]);

        Dictionary<ulong, string> classes = new() { [Value] = "TestClientRow" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. ExecutionRules, .. ClientRowRules]));

        var snapshot = tree.GetSnapshot(At(160), 1);

        Assert.Contains(snapshot.Nodes, n => n.Address == Value);
    }

    [Theory]
    [InlineData(170UL, false)]
    [InlineData(260UL, true)]
    [InlineData(null, true)]
    public void A_Run_Collapses_The_Statement_Output_Executor_Unless_The_Run_Reads_It(ulong? readAt, bool isCollapsed)
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1])],
                                   readAt is { } at ? [(at, Executor + GetOffset("CEsExec", "Program"), 8)] : [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var snapshot = tree.GetSnapshot(At(160), 2);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor);

        Assert.Equal((true, isCollapsed, (long?)executor.Key),
                     (Contains(snapshot, Statement), executor.IsContainerCollapsed, executor.PanelRoot));
    }

    [Fact]
    public void The_Run_Tree_Is_The_Next_One_With_A_Run_While_A_Compilation_Without_One_Is_At_The_Playhead()
    {
        var first = Stage("Compilation", 0, 40, TraceStageRole.Compilation);

        var second = Stage("Compilation", 50, 100, TraceStageRole.Compilation);

        var trees = BuildRunTrees([first, second]);

        Assert.Equal((1, 1, 1), (GetRunTreeIndex(trees, 20), GetRunTreeIndex(trees, 170), GetRunTreeIndex(trees, 400)));
    }

    [Fact]
    public void Nested_Compilations_Of_One_Run_Share_One_Run_Tree()
    {
        var outer = Stage("Compilation", 0, 100, TraceStageRole.Compilation);

        var inner = Stage("Compilation", 10, 90, TraceStageRole.Compilation, 1);

        var trees = BuildRunTrees([outer, inner]);

        Assert.Equal((0, 0, 0), (GetRunTreeIndex(trees, 5), GetRunTreeIndex(trees, 50), GetRunTreeIndex(trees, 170)));
    }

    [Fact]
    public void A_Run_Starts_At_Its_Statement_Rather_Than_A_Stage_Node()
    {
        const ulong Statement = Top;

        var store = BuildWithReads([Block(Statement, 0x100, 1)],
                                   [(160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var snapshot = tree.GetSnapshot(At(160), 2);

        Assert.Equal((false, -1L), (snapshot.Nodes.Any(n => n.IsStage), snapshot.Nodes.Single(n => n.Address == Statement).Parent));
    }

    [Fact]
    public void A_Run_Starts_At_The_Statement_That_Runs_The_Plan_And_Leaves_Out_Other_Statements_And_Loose_Programs()
    {
        const ulong Statement = Top;

        const ulong Prepared = Range;

        const ulong Scan = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Prepared, 0x100, 1), Block(Scan, 0x200, 1), Block(Compiled, 0x80, 1)],
                                   [(130, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (160, Statement + 0x0C, [1]),
                                    (160, Prepared + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Prepared] = "TestOtherStatement",
            [Scan] = "TestQueryScan"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 50),
                                                        Construct(Prepared, "TestOtherStatement", 100),
                                                        Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        Assert.Equal((-1L, false, false),
                     (nodes.Single(n => n.Address == Statement).Parent,
                      nodes.Any(n => n.Address == Prepared),
                      nodes.Any(n => n.Address == Compiled)));
    }

    [Fact]
    public void A_Run_Hangs_The_Query_Scan_Below_The_Statement_That_Owns_It()
    {
        const ulong Statement = Top;

        const ulong Scan = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Scan, 0x200, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Scan] = "TestQueryScan" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110), Construct(Scan, "TestQueryScan", 140)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        var scan = nodes.Single(n => n.Address == Scan);

        Assert.Equal((nodes.Single(n => n.Address == Statement).Key, "Query Scan", true), (scan.Parent, scan.Field, scan.IsOwned));
    }

    [Fact]
    public void A_Run_Shows_A_Node_For_A_Field_That_Holds_Nothing()
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Scan, 0x200, 140)],
                                   [(160, Statement + 0x0C, [1]), (170, Statement + 0xC0, BitConverter.GetBytes(Scan))],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Scan] = "TestQueryScan" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        var scan = nodes.Single(n => n.Field == "Query Scan");

        Assert.Equal((nodes.Single(n => n.Address == Statement).Key, 0UL, "TestQueryScan"), (scan.Parent, scan.Address, scan.LayoutClass));
    }

    [Fact]
    public void A_Run_Draws_No_Line_To_An_Object_Two_Fields_That_Are_Off_Hold()
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        const ulong Session = Child;

        const ulong Row = Value;

        var store = BuildWithReads([Block(Statement, 0x100, 1),
                                    Block(Scan, 0x200, 140),
                                    Block(Iterator, 0x308, 140),
                                    Block(Rowset, 0x200, 140),
                                    Block(Session, 0x4C8, 140),
                                    Block(RowScanner, 0xD78, 140),
                                    Block(Row, 0x200, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (150, Scan + 0xA0, BitConverter.GetBytes(Iterator)),
                                    (150, Iterator + 0x300, BitConverter.GetBytes(Rowset)),
                                    (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                                    (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                                    (150, Session + 0x478, BitConverter.GetBytes(Row)),
                                    (150, Session + 0x480, BitConverter.GetBytes(Row)),
                                    (150, Session + 0x340, BitConverter.GetBytes(RowScanner)),
                                    (150, RowScanner + 0xD20, [0x90, 0x01, 0, 0, 1, 0]),
                                    (150, Row + 0x50, BitConverter.GetBytes(RecordAddress)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Scan] = "TestQueryScan",
            [Iterator] = "TestFetchScan",
            [Rowset] = "TestRowset",
            [Session] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [Row] = "TestIndexRow"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110),
                                                        Construct(Scan, "TestQueryScan", 140),
                                                        Construct(Iterator, "TestFetchScan", 140),
                                                        Construct(Rowset, "TestRowset", 140),
                                                        Construct(Session, "TestIndexSession", 140)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules([.. ExecutionRules, .. FetchRules, .. IndexRules]));

        var nodes = tree.GetSnapshot(At(165), 2).Nodes;

        var rowset = nodes.Single(n => n.Address == Rowset);

        var session = nodes.Single(n => n.Address == Session);

        var row = nodes.Single(n => n.Address == Row);

        Assert.Equal((rowset.Key, "Row", false), (row.Parent, row.Field, session.Links.Contains(row.Key)));
    }

    [Fact]
    public void A_Run_Builds_A_Node_From_The_Class_An_Untyped_Pointer_Holds()
    {
        var nodes = GetManagerSnapshot(150, Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        var session = nodes.Single(n => n.Address == Child);

        var manager = nodes.Single(n => n.Address == Value);

        Assert.Equal((session.Key, "User Information", "TestBTreeManager", false),
                     (manager.Parent, manager.Field, manager.LayoutClass, session.Properties.Exists(p => p.Name == "User Information")));
    }

    [Fact]
    public void A_Run_Shows_An_Untyped_Pointer_That_Holds_Nothing_As_The_Class_It_Holds_Later()
    {
        var nodes = GetManagerSnapshot(170, Memory.History.MemoryHistoryStoreHelper.Calls((1, 165), (166, 300)));

        var session = nodes.Single(n => n.Address == Child);

        var manager = nodes.Single(n => n.Field == "User Information");

        Assert.Equal((session.Key, 0UL, "TestBTreeManager", false),
                     (manager.Parent, manager.Address, manager.LayoutClass, session.Properties.Exists(p => p.Name == "User Information")));
    }

    [Fact]
    public void A_Run_Shows_An_Untyped_Pointer_That_Is_Never_Set_During_The_Run_Blank()
    {
        var nodes = GetManagerSnapshot(270, Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        var session = nodes.Single(n => n.Address == Child);

        Assert.Equal(("", false),
                     (session.Properties.SingleOrDefault(p => p.Name == "User Information")?.Value,
                      nodes.Exists(n => n.Field == "User Information")));
    }

    [Fact]
    public void A_Run_Turns_Off_A_Pointer_That_Is_Never_Set_During_The_Run()
    {
        var nodes = GetManagerSnapshot(150, Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)), sessionSetAt: 270);

        var rowset = nodes.Single(n => n.Address == Rowset);

        Assert.Equal((true, false, false),
                     (rowset.UnusedFields.Contains("Data Set Session"),
                      rowset.EmptyFields.Contains("Data Set Session"),
                      nodes.Exists(n => n.Field == "Data Set Session")));
    }

    [Fact]
    public void A_Pointer_Never_Set_During_The_Run_Shows_An_Empty_Row_Without_A_Node_When_Turned_On()
    {
        var nodes = GetManagerSnapshot(150,
                                       Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)),
                                       sessionSetAt: 270,
                                       isSessionShown: true);

        var rowset = nodes.Single(n => n.Address == Rowset);

        Assert.Equal((true, true, false),
                     (rowset.UnusedFields.Contains("Data Set Session"),
                      rowset.EmptyFields.Contains("Data Set Session"),
                      nodes.Exists(n => n.Field == "Data Set Session")));
    }

    [Fact]
    public void A_Run_Shows_A_Pointer_Set_Later_In_The_Run_As_An_Empty_Node()
    {
        var nodes = GetManagerSnapshot(150, Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)), sessionSetAt: 170);

        var rowset = nodes.Single(n => n.Address == Rowset);

        var session = nodes.Single(n => n.Field == "Data Set Session");

        Assert.Equal((rowset.Key, 0UL, "TestIndexSession", true, false),
                     (session.Parent,
                      session.Address,
                      session.LayoutClass,
                      session.IsEmpty,
                      rowset.UnusedFields.Contains("Data Set Session")));
    }

    [Fact]
    public void A_Field_Of_An_Empty_Node_Takes_Its_Class_From_The_Objects_The_Node_Holds_During_The_Run()
    {
        var nodes = GetManagerSnapshot(150, Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)), sessionSetAt: 170);

        var session = nodes.Single(n => n.Field == "Data Set Session");

        var manager = nodes.SingleOrDefault(n => n.Field == "User Information");

        Assert.Equal((session.Key, 0UL, "TestBTreeManager", true),
                     (manager?.Parent, manager?.Address, manager?.LayoutClass, manager?.IsEmpty));
    }

    [Fact]
    public void A_Run_Gives_A_Value_The_Length_Of_The_Longest_Value_It_Takes_During_The_Run()
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Scan, 0x200, 140), Block(Iterator, 0xE8, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (150, Scan + 0xA0, BitConverter.GetBytes(Iterator)),
                                    (150, Iterator + 0x48, BitConverter.GetBytes(9L)),
                                    (160, Statement + 0x0C, [1]),
                                    (170, Iterator + 0x48, BitConverter.GetBytes(10L))],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 165), (166, 300)));

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Scan] = "TestQueryScan",
            [Iterator] = "TestTop"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110),
                                                        Construct(Scan, "TestQueryScan", 140),
                                                        Construct(Iterator, "TestTop", 140)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules([.. ExecutionRules, .. TopRules]));

        var top = tree.GetSnapshot(At(165), 2).Nodes.Single(n => n.Address == Iterator);

        var property = top.Properties.Single(p => p.Name == "Rows Remaining");

        Assert.Equal(("9", 2), (property.Value, property.MaximumLength));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Run_Shows_The_Statement_Output_Executor_Whichever_Writer_Wrote_The_Row_Last(bool isLatest)
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        const ulong ClientRow = Value;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1])],
                                   [(170, Executor + GetOffset("CEsExec", "Program"), 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)],
                                       Writers = isLatest
                                                     ? [(Executor, Column, At(160)), (ClientRow, Column, At(175))]
                                                     : [(ClientRow, Column, At(160)), (Executor, Column, At(175))]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var snapshot = tree.GetSnapshot(At(160), 2);

        Assert.Equal((true, true),
                     (snapshot.Nodes.Any(n => n.Address == Executor), snapshot.Nodes.Any(n => n.Address == Compiled)));
    }

    [Fact]
    public void A_Run_Keeps_An_Unused_Output_Executor_Whether_Or_Not_Its_Field_Is_Turned_On()
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        const ulong ClientRow = Value;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)],
                                       Writers = [(ClientRow, Column, At(160))]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestStatement"] = new HashSet<string> { "Output Executor" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var unused = tree.GetSnapshot(At(160), 2).Nodes;

        var shown = tree.GetSnapshot(At(160), 2, fields).Nodes;

        Assert.Equal((true, "Statement,Query Scan", true, "Statement,Query Scan"),
                     (unused.Any(n => n.Address == Executor),
                      string.Join(",", unused.Single(n => n.Address == Statement).UnusedFields),
                      shown.Any(n => n.Address == Executor),
                      string.Join(",", shown.Single(n => n.Address == Statement).UnusedFields)));
    }

    [Fact]
    public void A_Profiling_Iterator_Leads_To_The_Iterator_It_Times_Through_Inputs()
    {
        var store = Build([Block(Wrapper, 0xE8, 140), Block(Wrapped, 0x10, 140), Block(Iterator, 0xE8, 140)],
                          [(150, Wrapper + 0x08, BitConverter.GetBytes(Wrapped)),
                           (150, Wrapped, BitConverter.GetBytes(Iterator)),
                           (150, Iterator + 0x20, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Wrapper, "TestProfile", 140), Construct(Iterator, "TestTop", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. RunStageRules, .. ProfileRules]));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var iterator = GetNode(snapshot, Iterator);

        Assert.Equal((TraceTreeNodeType.Iterator, (long)Wrapper, "Inputs"), (iterator.Type, iterator.Parent, iterator.Field));
    }

    [Fact]
    public void A_Profiling_Iterator_Contains_The_Iterator_It_Wraps_But_Not_That_Iterators_Inputs()
    {
        var store = Build([Block(Wrapper, 0xE8, 140),
                           Block(Wrapped, 0x10, 140),
                           Block(Iterator, 0xE8, 140),
                           Block(Children, 0x10, 140),
                           Block(Child, 0xE8, 140)],
                          [(150, Wrapper + 0x08, BitConverter.GetBytes(Wrapped)),
                           (150, Wrapped, BitConverter.GetBytes(Iterator)),
                           (150, Iterator + 0x08, BitConverter.GetBytes(Children)),
                           (150, Iterator + 0x20, [1]),
                           (150, Children, BitConverter.GetBytes(Child)),
                           (150, Child + 0x20, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Wrapper, "TestProfile", 140),
                                                        Construct(Iterator, "TestTop", 140),
                                                        Construct(Child, "TestTop", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. RunStageRules, .. ProfileRules]));

        var snapshot = tree.GetSnapshot(At(160), 1);

        Assert.Equal(((long?)Wrapper, (long?)Wrapper, (long?)null),
                     (GetNode(snapshot, Wrapper).Container, GetNode(snapshot, Iterator).Container, GetNode(snapshot, Child).Container));
    }

    [Fact]
    public void A_Plan_Object_Joins_The_Container_Of_Its_Operator_When_Its_Parents_Plan_Object_Also_Leads_To_It()
    {
        var store = Build([Block(Wrapper, 0xE8, 140),
                           Block(Wrapped, 0x10, 140),
                           Block(Iterator, 0xE8, 140),
                           Block(Children, 0x10, 140),
                           Block(Child, 0xE8, 140),
                           Block(Top, 0xB0, 50),
                           Block(Inputs, 0x10, 50),
                           Block(Range, 0x1E8, 50)],
                          [(50, Top + 0x18, BitConverter.GetBytes(Inputs)),
                           (50, Inputs, BitConverter.GetBytes(Range)),
                           (150, Wrapper + 0x08, BitConverter.GetBytes(Wrapped)),
                           (150, Wrapper + 0x10, BitConverter.GetBytes(Top)),
                           (150, Wrapped, BitConverter.GetBytes(Iterator)),
                           (150, Iterator + 0x08, BitConverter.GetBytes(Children)),
                           (150, Iterator + 0x20, [1]),
                           (150, Children, BitConverter.GetBytes(Child)),
                           (150, Child + 0x10, BitConverter.GetBytes(Range)),
                           (150, Child + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Top] = "TestPlanObject", [Range] = "TestOtherPlanObject" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Wrapper, "TestProfile", 140),
                                                        Construct(Iterator, "TestTop", 140),
                                                        Construct(Child, "TestProfile", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. RunStageRules,
                                                      .. ProfileRules,
                                                      "Field|TestIterator|Plan Object|Optional,Container"]));

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestProfile"] = new HashSet<string> { "Plan Object" },
                                                ["TestPlanObject"] = new HashSet<string> { "Inputs" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = tree.GetSnapshot(At(160), 1, fields).Nodes;

        var (parentPlan, plan) = (nodes.Single(n => n.Address == Top), nodes.Single(n => n.Address == Range));

        Assert.Equal(((long?)Wrapper, (long?)Child, (long)Child, "Plan Object", true),
                     (parentPlan.Container, plan.Container, plan.Parent, plan.Field, parentPlan.Links.Contains(plan.Key)));
    }

    [Fact]
    public void An_Object_An_Iterator_Leads_To_Joins_The_Container_The_Iterator_Is_In_When_Its_Fields_Are_Container_Fields()
    {
        var nodes = BuildIteratorWithExecutor(isSharedWithInput: false).GetSnapshot(At(160), 1).Nodes;

        Assert.Equal((long?)Wrapper, nodes.Single(n => n.Address == Executor).Container);
    }

    [Fact]
    public void An_Object_Another_Node_Links_To_Stays_Out_Of_The_Container_Of_The_Iterator_It_Hangs_From()
    {
        var nodes = BuildIteratorWithExecutor(isSharedWithInput: true).GetSnapshot(At(160), 1).Nodes;

        var executor = nodes.Single(n => n.Address == Executor);

        Assert.Equal(((long?)null, true), (executor.Container, nodes.Exists(n => n.Links.Contains(executor.Key))));
    }

    [Theory]
    [InlineData("Container", false)]
    [InlineData("Embed,Container", true)]
    public void An_Object_Whose_Class_Has_An_Outside_Line_Is_A_Box_Outside_The_Container_Its_Field_Would_Put_It_In(string options,
                                                                                                                bool isEmbedded)
    {
        TraceTreeSnapshotNode GetExecutor(params string[] rules)
            => BuildIteratorWithExecutor(isSharedWithInput: false, [$"Field|TestTop|Top Count Expression|{options}", .. rules])
                   .GetSnapshot(At(160), 1)
                   .Nodes
                   .Single(n => n.Address == Executor);

        var (inside, outside) = (GetExecutor(), GetExecutor("Outside|CEsExec"));

        Assert.Equal(((long?)Wrapper, isEmbedded, (long?)null, false),
                     (inside.Container, inside.IsEmbedded, outside.Container, outside.IsEmbedded));
    }

    [Fact]
    public void A_Count_Replaces_Its_Expression_Once_It_Is_Worked_Out()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Executor, 0x58, 140), Block(Compiled, 0x80, 50)],
                          [(50, Compiled + 0x20, [1]),
                           (145, Iterator + 0x78, BitConverter.GetBytes(0L)),
                           (150, Iterator + 0x90, BitConverter.GetBytes(Executor)),
                           (150, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                           (155, Iterator + 0x78, BitConverter.GetBytes(100L)),
                           (160, Compiled + 0x20, [2])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Executor ? "CEsExec" : null,
                                       Constructions = [Construct(Iterator, "TestTop", 140), Construct(Compiled, "CEsComp", 50)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. RunStageRules, .. ExecutorRules, .. TopRules]));

        var before = tree.GetSnapshot(At(152));

        var after = tree.GetSnapshot(At(160));

        Assert.Equal(((string?)null, true, "100", false),
                     (GetProperty(before, Iterator, "Top Count"),
                      Contains(before, Compiled),
                      GetProperty(after, Iterator, "Top Count"),
                      Contains(after, Compiled)));
    }

    [Fact]
    public void Query_Run_Opens_Where_The_First_Row_Returns_And_Keeps_Every_Row()
    {
        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        (TracePosition From, TracePosition To) asked = default;

        var tree = TraceTree.Build(new FakeTraceRepository(Build([], []))
                                   {
                                       GetRowPoints = (_, from, to) =>
                                       {
                                           asked = (from, to);

                                           return [new TracePoint(At(175), 0), new TracePoint(At(185), 0)];
                                       },
                                       Constructions = []
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(RunStageRules));

        Assert.Equal((At(175), At(160), At(250), 2),
                     (tree.GetResultPoint(2).Position, asked.From, asked.To, tree.RowPoints.Count));
    }

    [Fact]
    public void The_Query_Run_Lasts_Until_Shutdown_Starts_And_Its_Trace_Until_Shutdown_Ends()
    {
        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = BuildTree(Build([], []), [], stages);

        Assert.Equal((At(300), At(250), At(300), 3),
                     (tree.ToPosition, tree.Stages[2].Span.To.Position, tree.GetEnd(2), tree.Stages.Count));
    }

    [Fact]
    public void A_Run_Shows_What_Shutdown_Writes_In_The_Nodes_Of_The_Run()
    {
        const ulong Statement = Top;

        const ulong Scan = Iterator;

        const ulong Replacement = Range;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Scan, 0x200, 140), Block(Replacement, 0x200, 140)],
                                   [(160, Statement + 0x0C, [1]),
                                    (170, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (260, Statement + 0xC0, BitConverter.GetBytes(Replacement))],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Scan] = "TestQueryScan",
            [Replacement] = "TestQueryScan"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110),
                                                        Construct(Scan, "TestQueryScan", 140),
                                                        Construct(Replacement, "TestQueryScan", 140)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(ExecutionRules));

        TraceTreeSnapshotNode GetScan(ulong at) => tree.GetSnapshot(At(at), 2).Nodes.Single(n => n.Field == "Query Scan");

        var (during, after) = (GetScan(180), GetScan(280));

        Assert.Equal((during.Key, Replacement), (after.Key, after.Address));
    }

    [Fact]
    public void A_Program_Run_By_An_Executor_Takes_Its_Input_Values_As_Operands()
    {
        var snapshot = BuildExecution().GetSnapshot(At(160));

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        Assert.Equal(((long)Compiled, "Operands", false),
                     (value.Parent, value.Field, snapshot.Nodes.Any(n => n.Name == "TestCompiledOperand")));
    }

    [Fact]
    public void A_Variant_Load_Leads_To_The_Slot_Its_Executor_Points_At_In_Place_Of_The_Stub_Input_Value()
    {
        var snapshot = BuildExecution(isVariant: true, isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal((false, true, "42"),
                     (snapshot.Nodes.Any(n => n.Name is "TestRuntimeValue" or "TestCompiledOperand"),
                      load.Links.Contains(buffer.Key),
                      load.Detail));
    }

    [Fact]
    public void A_Variant_Load_Names_The_Slot_It_Points_At_While_Its_Program_Sits_Idle()
    {
        static (bool IsRead, bool IsNamed) GetLoad(byte directSelect)
        {
            var snapshot = BuildExecution(isVariant: true, directSelect: directSelect, isRun: true).GetSnapshot(At(160), 2);

            var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

            var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

            var load = snapshot.Nodes.Single(n => n.Address == Instructions);

            return (load.Sources.Contains(slot.Key), load.LinkMembers.GetValueOrDefault(buffer.Key) is [var member] && member == slot.Key);
        }

        Assert.Equal(((true, true), (false, true)), (GetLoad(0), GetLoad(1)));
    }

    [Fact]
    public void A_Pointer_Array_Field_Lists_Each_Element_With_Its_Index_And_Address()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CEsExec"] = new HashSet<string> { "Direct Values" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var executor = BuildExecution(isVariant: true).GetSnapshot(At(160), fields: fields).Nodes.Single(n => n.Name == "CEsExec");

        var element = executor.Properties.Single(p => p.Name == "Direct Values");

        Assert.Equal((0, RowBuffer, true),
                     (element.Index, element.Address, element.Value.StartsWith($"0x{RowBuffer:X16}", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_Program_Without_Instructions_Leaves_Its_Values_On_The_Executor()
    {
        var snapshot = BuildExecution(hasInstructions: false).GetSnapshot(At(160));

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        Assert.Equal((executor.Key, "Operand Values", false),
                     (value.Parent, value.Field, snapshot.Nodes.Any(n => n.Name == "TestCompiledOperand")));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_Value_An_Executor_Compares_Itself_Starts_Folded_Into_Its_Row(bool hasInstructions, bool expected)
        => Assert.Equal(expected,
                        BuildExecution(hasInstructions: hasInstructions).GetSnapshot(At(160))
                                                                        .Nodes.Single(n => n.Name == "TestRuntimeValue")
                                                                        .IsCollapsed);

    [Fact]
    public void A_Value_That_Holds_Its_Direct_Value_Itself_Stays_And_Shows_It()
    {
        var snapshot = BuildExecution(hasInstructions: false, ownsDirectValue: true).GetSnapshot(At(160));

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        Assert.Equal((executor.Key, "Operand Values", "50"), (value.Parent, value.Field, value.Value));
    }

    [Theory]
    [InlineData(0, "7")]
    [InlineData(1, "42")]
    public void A_Slot_Value_Draws_A_Line_To_The_Variable_Its_Slot_Picks_From_The_Rows_Its_Statement_Holds(int index,
                                                                                                            string expected)
    {
        var snapshot = BuildRowValueExecution(index).GetSnapshot(At(160), 2);

        var value = snapshot.Nodes.Single(n => n.Name == "TestSlotValue");

        var variable = snapshot.Nodes.Single(n => n.Address == Range + (ulong)index * VariableSize);

        Assert.Equal(("Variable", "Test Variable Table", expected),
                     (value.LinkFields.GetValueOrDefault(variable.Key), variable.Field, variable.Value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_Slot_Value_With_An_Index_Draws_Its_Line_To_That_Variable_Inside_The_Row_Box(int index)
    {
        var snapshot = BuildRowValueExecution(index, isRowObject: true).GetSnapshot(At(160), 2);

        var value = snapshot.Nodes.Single(n => n.Name == "TestSlotValue");

        var row = snapshot.Nodes.Single(n => n.LayoutClass == "TestTableRow");

        var variable = snapshot.Nodes.Single(n => n.Parent == row.Key && n.Index == index);

        Assert.Equal(("Variable", null), (value.LinkFields.GetValueOrDefault(variable.Key), value.LinkFields.GetValueOrDefault(row.Key)));
    }

    [Fact]
    public void A_Bound_Value_Whose_Class_Is_Embedded_Sits_In_Its_Operand_And_Draws_Its_Line_From_There()
    {
        var snapshot = BuildRowValueExecution(1, isRowObject: true, isValueEmbedded: true).GetSnapshot(At(160), 2);

        var nodes = snapshot.Nodes.ToDictionary(n => n.Key);

        var value = snapshot.Nodes.Single(n => n.Name == "TestSlotValue");

        var variable = snapshot.Nodes.Single(n => n.LayoutClass == "TestVariable" && n.Index == 1);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, "CXCodeInst", "Operands", "Variable"),
                     (value.Type, nodes[value.Parent].LayoutClass, value.Field, value.LinkFields.GetValueOrDefault(variable.Key)));
    }

    [Fact]
    public void A_Slot_Value_Adds_No_Box_Of_Its_Own_Before_Its_Statement_Holds_The_Rows()
    {
        var snapshot = BuildRowValueExecution(1).GetSnapshot(At(150), 2);

        var variable = snapshot.Nodes.Single(n => n.Address == Range + VariableSize);

        Assert.Equal((false, false, "42"), (snapshot.Nodes.Any(n => n.Field == "Variable"), variable.IsEmpty, variable.Value));
    }

    [Fact]
    public void Each_Slot_Of_A_Repeated_Link_Field_Draws_An_Indexed_Line_To_The_Box_It_Points_Into()
    {
        var snapshot = BuildRowContextExecution().GetSnapshot(At(160), 2);

        var rows = snapshot.Nodes.Single(n => n.LayoutClass == "TestRows");

        var row = snapshot.Nodes.Single(n => n.LayoutClass == "TestTableRow");

        Assert.Equal((row.Key, "Slot", "0, 2"),
                     (rows.Links.Single(),
                      rows.LinkFields.GetValueOrDefault(row.Key),
                      string.Join(", ", rows.LinkIndexes.GetValueOrDefault(row.Key) ?? [])));
    }

    [Fact]
    public void A_Link_Into_An_Embedded_Field_Names_That_Field_As_The_Member_It_Points_At()
    {
        const ulong Holder = 0x1F4_000A_0000;

        const ulong Reader = 0x1F4_000A_1000;

        var store = MemoryHistoryStoreHelper.Build([Block(Holder, 0x40, 1), Block(Reader, 0x10, 1)],
                                                   [(5, Holder + 0x28, BitConverter.GetBytes(7)),
                                                    (5, Reader + 0x08, BitConverter.GetBytes(Holder + 0x20)),
                                                    (20, Holder, [1]),
                                                    (20, Reader, [1])])
                                            .WithTestLayout("TestHolder|Counter|0x20|0x10|TestCounter||",
                                                            "Size|TestCounter|0x10",
                                                            "TestCounter|Count|0x08|4|Number||",
                                                            "TestReader|Counter|0x08|8|Pointer||");

        Dictionary<ulong, string> classes = new() { [Holder] = "TestHolder", [Reader] = "TestReader" };

        var snapshot = TraceTree.Build(new FakeTraceRepository(store)
                                       {
                                           GetClass = (a, _) => classes.GetValueOrDefault(a),
                                           Constructions = [Construct(Holder, "TestHolder", 3), Construct(Reader, "TestReader", 3)]
                                       },
                                       Compile,
                                       [Compile],
                                       definition: Rules("Node|TestHolder|Plan Object|",
                                                         "Node|TestReader|Plan Object|",
                                                         "Field|TestHolder|Counter|On,Embed",
                                                         "Field|TestReader|Counter|Link"))
                                .GetSnapshot(At(10));

        var holder = snapshot.Nodes.Single(n => n.LayoutClass == "TestHolder");

        var counter = snapshot.Nodes.Single(n => n.LayoutClass == "TestCounter");

        var reader = snapshot.Nodes.Single(n => n.LayoutClass == "TestReader");

        Assert.Equal((holder.Key, counter.Key),
                     (reader.Links.Single(), reader.LinkMembers.GetValueOrDefault(holder.Key) is [var member] ? member : 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_Object_Whose_Class_Has_A_Bottom_Right_Line_Is_Marked_For_The_Bottom_Right_Of_Its_Container(bool isCorner)
    {
        const ulong Holder = 0x1F4_000A_0000;

        const ulong Target = 0x1F4_000A_1000;

        var store = MemoryHistoryStoreHelper.Build([Block(Holder, 0x20, 1), Block(Target, 0x10, 1)],
                                                   [(5, Holder + 0x08, BitConverter.GetBytes(Target)),
                                                    (5, Target + 0x08, BitConverter.GetBytes(7)),
                                                    (20, Holder, [1]),
                                                    (20, Target, [1])])
                                            .WithTestLayout("TestHolder|Target|0x08|8|*TestTarget||",
                                                            "TestTarget|Count|0x08|4|Number||");

        Dictionary<ulong, string> classes = new() { [Holder] = "TestHolder", [Target] = "TestTarget" };

        string[] corner = isCorner ? ["Bottom Right|TestTarget"] : [];

        var snapshot = TraceTree.Build(new FakeTraceRepository(store)
                                       {
                                           GetClass = (a, _) => classes.GetValueOrDefault(a),
                                           Constructions = [Construct(Holder, "TestHolder", 3)]
                                       },
                                       Compile,
                                       [Compile],
                                       definition: Rules(["Node|TestHolder|Plan Object|", "Field|TestHolder|Target|On", .. corner]))
                                .GetSnapshot(At(10));

        var (holder, target) = (snapshot.Nodes.Single(n => n.LayoutClass == "TestHolder"),
                                snapshot.Nodes.Single(n => n.LayoutClass == "TestTarget"));

        Assert.Equal((false, isCorner), (holder.IsBottomRight, target.IsBottomRight));
    }

    [Fact]
    public void A_Repeated_Embedded_Field_Lists_Every_Object_Of_Its_Block_In_Index_Order()
    {
        var snapshot = BuildRowContextExecution().GetSnapshot(At(160), 2);

        var row = snapshot.Nodes.Single(n => n.LayoutClass == "TestTableRow");

        var variables = snapshot.Nodes.Where(n => n.Parent == row.Key && n.Field == "Variable").OrderBy(n => n.Index).ToList();

        Assert.Equal([(0, Range, "7"), (1, Range + VariableSize, "42")],
                     variables.Select(v => (v.Index, v.Address, v.Value)).ToList());
    }

    [Fact]
    public void A_Pointer_To_A_Class_That_Starts_With_An_Embedded_Object_Accepts_An_Address_Of_That_Object_Class()
    {
        var snapshot = BuildRowContextExecution().GetSnapshot(At(160), 2);

        var row = snapshot.Nodes.Single(n => n.Address == Range && n.Field == "Test Variable Table");

        Assert.Equal(("TestTableRow", 1), (row.LayoutClass, row.Index));
    }

    [Theory]
    [InlineData(160, "Fetched Row")]
    [InlineData(185, "Sort Output")]
    public void Each_Slot_Plays_The_Role_Of_The_Function_That_Last_Changed_It(ulong position, string role)
    {
        var snapshot = BuildRowContextExecution().GetSnapshot(At(position), 2);

        var rows = snapshot.Nodes.Single(n => n.LayoutClass == "TestRows");

        Assert.Equal((role, "Group Row", null, "Fetched Row".Length),
                     (rows.LinkRoles.GetValueOrDefault(("Slot", 0)),
                      rows.LinkRoles.GetValueOrDefault(("Slot", 2)),
                      rows.LinkRoles.GetValueOrDefault(("Slot", 1)),
                      rows.LinkRoleLengths.GetValueOrDefault("Slot")));
    }

    [Fact]
    public void An_Element_Option_Names_Each_Object_A_List_Leads_To()
    {
        var snapshot = BuildRowContextExecution().GetSnapshot(At(160), 2);

        var row = snapshot.Nodes.Single(n => n.LayoutClass == "TestTableRow");

        Assert.Equal("Test Table Row", row.Title);
    }

    [Fact]
    public void A_Fast_Program_Lists_The_Compare_Function_And_The_Outcome_It_Matches()
    {
        var snapshot = BuildExecution(hasInstructions: false, fastEvaluation: 1).GetSnapshot(At(160));

        var function = snapshot.Nodes.Single(n => n.Name == "TestFastFunction");

        Assert.Equal(((long)Compiled, "CXVariantCompare<56,56>::Compare", "Greater Than"),
                     (function.Parent, function.Title, function.Detail));
    }

    [Fact]
    public void A_Program_That_Is_Not_Fast_Does_Not_Read_Its_Fast_Functions()
    {
        var snapshot = BuildExecution(hasInstructions: false, fastEvaluation: 0).GetSnapshot(At(160));

        Assert.DoesNotContain(snapshot.Nodes, n => n.Name == "TestFastFunction");
    }

    [Fact]
    public void An_Executor_Lists_And_Marks_The_Instruction_It_Is_Running()
    {
        var snapshot = BuildExecution(isRun: true).GetSnapshot(At(160), 2);

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        var current = snapshot.Nodes.Single(n => n.IsCurrent);

        Assert.Equal((1, "1"), (current.Index, executor.Properties.Single(p => p.Name == "Current Instruction").Value));
    }

    [Fact]
    public void Each_Value_A_Handler_Takes_Is_Named_On_The_Instruction_That_Left_It()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 5 * InstructionSize, 1)],
                          [(5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (5, GetInstruction(0), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(1), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(2), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(3), GetCode(ContainsHandler, 2)),
                           (5, GetInstruction(4), GetCode(0)),
                           (40, Compiled + 0x20, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetSymbolText = a => a == LoadHandler ? "GetData" : a == ContainsHandler ? "BlContainsStrStr" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules([.. ProgramRules, "Arguments|BlContainsStrStr|String,Pattern,Escape"]));

        var snapshot = tree.GetSnapshot(At(10));

        var roles = Enumerable.Range(0, 3)
                              .Select(i => snapshot.Nodes.Single(n => n.Address == GetInstruction(i)))
                              .Select(n => n.Detail.Split(" · ")[0]);

        Assert.Equal("String,Pattern,Escape", string.Join(",", roles));
    }

    [Fact]
    public void An_Instruction_Lists_The_Values_It_Takes_And_The_Value_It_Leaves()
    {
        var snapshot = BuildInstructions().GetSnapshot(At(10));

        var stacks = Enumerable.Range(0, 5).Select(i => snapshot.Nodes.Single(n => n.Address == GetInstruction(i)).Stack);

        Assert.Equal("Push 1|Push 1|Pop 2, Push 1|Pop 1|", string.Join("|", stacks));
    }

    [Fact]
    public void A_Table_Column_Turned_Off_Leaves_Its_Heading_And_Cells_Out()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>(),
                                         new Dictionary<string, IReadOnlySet<string>>
                                         {
                                             ["CXCodeInst"] = new HashSet<string> { "Operand", "Stack" }
                                         });

        var load = BuildInstructions().GetSnapshot(At(10), fields: fields).Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("Handler,", 0, string.Empty), (string.Join(",", load.Headings), load.Cells.Count, load.Detail));
    }

    [Fact]
    public void A_Template_Turns_A_Table_Column_Off_For_Its_Class()
    {
        var fields = GetTemplateFields("Hide|CXCodeInst|Operand", "Hide|CXCodeInst|Stack");

        var load = BuildInstructions().GetSnapshot(At(10), fields: fields).Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("Handler,", 0, string.Empty), (string.Join(",", load.Headings), load.Cells.Count, load.Detail));
    }

    private static TraceTree BuildInstructions()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 5 * InstructionSize, 1)],
                          [(5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (5, GetInstruction(0), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(1), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(2), GetCode(CompareHandler, 1)),
                           (5, GetInstruction(3), GetCode(ContainsHandler, 1)),
                           (5, GetInstruction(4), GetCode(0)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> symbols = new()
        {
            [LoadHandler] = "GetData",
            [CompareHandler] = "CTEsCompare<Int,Int>::BlCompareXcArgArg",
            [ContainsHandler] = "BranchPopXcXcBl"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetSymbolText = symbols.GetValueOrDefault,
                                   Constructions = [Construct(Compiled, "CEsComp", 3)]
                               },
                               Compile,
                               [Compile],
                               definition: Rules([.. ProgramRules, "No Result|CXCodeInst|Handler|Branch*"]));
    }

    [Fact]
    public void An_In_Row_Value_Is_Named_By_Its_Reference_And_Lists_The_Record_Its_Last_Load_Read()
    {
        var tree = BuildInRowExecution(isRun: true);

        var (before, after) = (tree.GetSnapshot(At(150), 2), tree.GetSnapshot(At(160), 2));

        Assert.Equal(("TextField", "TextField", (string?)string.Empty, "(1:100:3)"),
                     (GetNode(after, RuntimeValue).Detail,
                      after.Nodes.Single(n => n.Address == Instructions).Detail,
                      GetProperty(before, RuntimeValue, "Record"),
                      GetProperty(after, RuntimeValue, "Record")));
    }

    [Fact]
    public void An_Executor_Lists_The_Values_On_Its_Stack_When_The_Current_Instruction_Starts()
    {
        var snapshot = BuildInRowExecution(isRun: true).GetSnapshot(At(155), 2, fields: ShowEvaluationStack);

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        var slot = snapshot.Nodes.Single(n => n.Field == "Evaluation Stack");

        Assert.Equal((executor.Key, 0, "Status,Value,Type", "Value", "0x1F400028079", true, false),
                     (slot.Parent, slot.Index, string.Join(",", slot.Headings), slot.Title, slot.Detail,
                      slot.Sources.Contains(load.Key), slot.IsHeld));
    }

    [Theory]
    [InlineData(0x00, 0x38, 42L, "Value", "int", "42")]
    [InlineData(0x03, 0x00, 0L, "NULL", "", "NULL")]
    public void A_Stack_Value_Is_Read_With_Its_Own_Type(byte status, byte type, long value, string title, string valueType, string detail)
    {
        var found = BuildInRowExecution(GetVariant(type, value, status), isRun: true).GetSnapshot(At(155), 2, fields: ShowEvaluationStack)
                                                                                    .Nodes
                                                                                    .Single(n => n.Field == "Evaluation Stack");

        Assert.Equal((title, valueType, detail, true), (found.Title, found.Cells.Single().Value, found.Detail, found.IsHeld));
    }

    [Fact]
    public void A_Stack_Slot_Watches_Its_Own_Bytes()
    {
        var tree = BuildInRowExecution(isRun: true);

        var snapshot = tree.GetSnapshot(At(155), 2, fields: ShowEvaluationStack);

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        var watches = new TraceTreeWatchMap(snapshot.Nodes).GetWatches(executor, "Evaluation Stack", 0);

        Assert.Equal(new[] { (Stack, TestLayout.RowBuffer.EntryField.Length) }, watches.Select(w => GetWatchAddress(tree, w)));
    }

    [Fact]
    public void A_Range_Key_Shows_The_Value_It_Points_At_Until_The_Stack_Is_Gone()
    {
        var store = Build([Block(Value, 0x90, 150), Block(Range, 0x28, 150), Block(Stack, VariantSize, 160, 170)],
                          [(150, Value + 0x78, BitConverter.GetBytes(Range)),
                           (160, Stack, GetVariant(0x38, 42)),
                           (161, Range, BitConverter.GetBytes(Stack)),
                           (162, Range + 0x08, BitConverter.GetBytes(Stack))]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Range ? "TestRange" : null,
                                       Constructions = [Construct(Value, "TestKeyFetch", 150)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(RangeRules));

        var (during, after) = (tree.GetSnapshot(At(165)), tree.GetSnapshot(At(180)));

        string? GetKey(TraceTreeSnapshot snapshot, string name)
            => snapshot.Nodes.Single(n => n.Address == Range).Properties.SingleOrDefault(p => p.Name == name)?.Value;

        Assert.Equal(("42", "42", true),
                     (GetKey(during, "Start Key"),
                      GetKey(during, "End Key"),
                      GetKey(after, "Start Key")?.StartsWith($"0x{Stack:X16}", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_Range_Key_Stops_Reading_The_Stack_When_Its_Object_Ends_Even_If_A_Later_Object_Takes_Its_Address(int laterCall)
    {
        var tree = BuildStackRange(laterCall, isEmbedded: false);

        string GetKey(ulong position)
            => tree.GetSnapshot(At(position)).Nodes.Single(n => n.Address == Range).Properties.Single(p => p.Name == "Start Key").Value;

        Assert.Equal(("42", $"0x{Stack:X16}"), (GetKey(165), GetKey(180).Split(' ')[0]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_Stack_Object_Is_Released_When_It_Ends_Even_If_A_Later_Object_Takes_Its_Address(int laterCall)
    {
        var tree = BuildStackRange(laterCall, isEmbedded: true);

        TraceTreeSnapshotNode GetKey(ulong position) => tree.GetSnapshot(At(position), 2).Nodes.Single(n => n.Field == "Start Key");

        var (during, after) = (GetKey(165), GetKey(180));

        Assert.Equal(("42", (long?)null, after.Key, true),
                     (during.Value, during.IdleRoot, after.IdleRoot, string.IsNullOrEmpty(after.Value)));
    }

    private static TraceTree BuildStackRange(int laterCall, bool isEmbedded)
    {
        var calls = new CallTree();

        var query = calls.AddCall(calls.Root, Function("TestQuery", "Execute", 0x10), 1);

        var evaluate = calls.AddCall(query, Function("TestEval", "Evaluate", 0x20), 1);

        var fetch = calls.AddCall(query, Function("TestRowset", "FetchNextRow", 0x30), 1);

        var nestedEvaluate = calls.AddCall(fetch, Function("TestEval", "Evaluate", 0x20), 1);

        var release = calls.AddCall(fetch, Function("TestRow", "Release", 0x40), 1);

        var spans = new ReplaySpans();

        spans.Add([new CallSpan(100, 0, 200, 0, 100, 200, 0, Thread, 0, 1),
                   new CallSpan(160, 0, 170, 0, 160, 170, 1, Thread, 0, 1),
                   .. laterCall == 1
                       ? [new CallSpan(175, 0, 190, 0, 175, 190, 1, Thread, 1, 1)]
                       : new[]
                       {
                           new CallSpan(172, 0, 195, 0, 172, 195, 2, Thread, 0, 1),
                           new CallSpan(175, 0, 190, 0, 175, 190, laterCall, Thread, 0, 1)
                       }]);

        var timeline = spans.Build([new CallNode(-1, 0x10, 0, 1),
                                    new CallNode(0, 0x20, 0, 1),
                                    new CallNode(0, 0x30, 0, 1),
                                    new CallNode(2, 0x20, 0, 1),
                                    new CallNode(2, 0x40, 0, 1)],
                                   [query, evaluate, fetch, nestedEvaluate, release]);

        var size = (int)VariantSize;

        StackSnapshotRun[] runs = [new(0, At(160), 0, 0, (ushort)size), new(1, At(175), 0, size, (ushort)size)];

        var stack = new StackSnapshotResult([new StackObject(Stack, size, Thread, 1, At(160), At(170)),
                                             new StackObject(Stack, size, Thread, laterCall, At(175), At(190))],
                                            [new(runs, [.. GetVariant(0x38, 42), .. GetVariant(0x38, 99)])],
                                            2);

        var store = Build([Block(Value, 0x90, 150), Block(Range, 0x28, 150)],
                          [(150, Value + 0x78, BitConverter.GetBytes(Range)),
                           (161, Range, BitConverter.GetBytes(Stack)),
                           (162, Range + 0x08, BitConverter.GetBytes(Stack))],
                          timeline,
                          stack: stack);

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => a == Range ? "TestRange" : null,
                                   Constructions = [Construct(Value, "TestKeyFetch", 150)]
                               },
                               Compile,
                               [Compile,
                                Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
                                Stage("Query Run", 150, 199, TraceStageRole.Run, 1)],
                               definition: Rules(isEmbedded
                                                     ? ["Field|TestKeyFetch|Range Arguments|Own,Embed",
                                                        "Field|TestRange|Start Key|Own,Embed",
                                                        "Cached Value|CXVariant|Status||",
                                                        "Show|Query Run|Bound Value",
                                                        "Root|Query Run|Bound Value",
                                                        "Start|Query Run|Bound Value"]
                                                     : RangeRules));
    }

    [Fact]
    public void A_Range_Key_That_Points_At_Nothing_Is_Listed_Once()
    {
        var store = Build([Block(Value, 0x90, 150), Block(Range, 0x28, 150)],
                          [(150, Value + 0x78, BitConverter.GetBytes(Range)), (161, Range, new byte[16])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Range ? "TestRange" : null,
                                       Constructions = [Construct(Value, "TestKeyFetch", 150)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(RangeRules));

        var range = tree.GetSnapshot(At(165)).Nodes.Single(n => n.Address == Range);

        Assert.Equal(new[] { "Start Key", "End Key" },
                     range.Properties.Select(p => p.Name)
                                     .Concat(range.EmptyFields)
                                     .Where(n => n.EndsWith(" Key", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_Parameter_Shows_Its_Value_In_Its_Own_Type()
    {
        var store = Build([Block(Iterator, 0x200, 140),
                           Block(Value, 0x18, 150),
                           Block(Table, 0xA8, 150),
                           Block(Inputs, 0x08, 150),
                           Block(Constant, VariantSize, 150)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Value)),
                           (150, Value + 0x08, BitConverter.GetBytes(Table)),
                           (150, Table + 0x18, BitConverter.GetBytes(Inputs)),
                           (150, Inputs, BitConverter.GetBytes(Constant)),
                           (155, Constant, GetVariant(0x34, 5000))]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Table ? "TestParameterTable" : a == Constant ? "CXVariant" : null,
                                       Constructions = [Construct(Iterator, "TestParameterScan", 140),
                                                        Construct(Value, "TestParameter", 150)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. ParameterRules]));

        var parameter = tree.GetSnapshot(At(160), 2, ShowTestParameter).Nodes.Single(n => n.Address == Constant);

        Assert.Equal(("Parameters", "5000", true), (parameter.Field, parameter.Value, parameter.IsHeld));
    }

    private static TraceTreeFields ShowTestParameter { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["TestParameterScan"] = new HashSet<string> { "Parameter" } },
            new Dictionary<string, IReadOnlySet<string>>());

    [Fact]
    public void An_Embedded_Variant_Shown_As_A_Property_Shows_Its_Value_In_Its_Own_Type()
    {
        var store = Build([Block(Iterator, 0x200, 140)],
                          [(150, Iterator + 0x1E0, GetVariant(0x68, 1)),
                           (170, Iterator + 0x1E0, GetVariant(0x68, 1, status: 0x03))]);

        var tree = TraceTree.Build(new FakeTraceRepository(store) { Constructions = [Construct(Iterator, "TestResultScan", 140)] },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, "Cached Value|CXVariant|Status||"]));


        string? GetResult(ulong position)
            => tree.GetSnapshot(At(position), 2, ShowTestResult)
                   .Nodes.Single(n => n.Address == Iterator)
                   .Properties.SingleOrDefault(p => p.Name == "Result")?.Value;

        Assert.Equal(("True", "NULL"), (GetResult(160), GetResult(180)));
    }

    private static TraceTreeFields ShowTestResult { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["TestResultScan"] = new HashSet<string> { "Result" }
 },
            new Dictionary<string, IReadOnlySet<string>>());

    [Fact]
    public void A_Parameter_Type_Is_Listed_Although_Only_Its_First_Four_Bytes_Are_Written()
    {
        var store = Build([Block(Value, 0x18, 150),
                           Block(Table, 0xA8, 150),
                           Block(Columns, 0x10, 150),
                           Block(Reference, 0x48, 50),
                           Block(Name, 0x08, 50)],
                          [(50, Reference + 0x18, BitConverter.GetBytes(0x34UL)),
                           (50, Reference + 0x28, BitConverter.GetBytes(0x50002UL)),
                           (50, Reference + 0x40, BitConverter.GetBytes(Name)),
                           (50, Name, [.. System.Text.Encoding.Unicode.GetBytes("@1"), 0, 0]),
                           (150, Value + 0x08, BitConverter.GetBytes(Table)),
                           (150, Table + 0x20, BitConverter.GetBytes(Columns)),
                           (151, Columns, [0x34, 0x00, 0x02, 0x00]),
                           (151, Columns + 0x08, BitConverter.GetBytes(Reference + 0x18))]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Table ? "TestParameterTable" : a == Reference ? "TestParameterName" : null,
                                       Constructions = [Construct(Value, "TestParameter", 150)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(ParameterRules));

        var snapshot = tree.GetSnapshot(At(160));

        var parameter = snapshot.Nodes.Single(n => n.Address == Reference);

        var types = snapshot.Nodes.Single(n => n.Address == Columns);

        Assert.Equal(("Parameter Types", "@1", "smallint"), (types.Field, parameter.Title, parameter.Detail));
    }

    [Fact]
    public void An_Executor_Keeps_Its_Stack_Rows_Empty_While_Nothing_Is_On_The_Stack()
    {
        var tree = BuildInRowExecution(isRun: true);

        var (starting, finished) = (tree.GetSnapshot(At(153), 2, fields: ShowEvaluationStack),
                                    tree.GetSnapshot(At(160), 2, fields: ShowEvaluationStack));

        var slots = new[] { starting, finished }.Select(s => s.Nodes.Single(n => n.Field == "Evaluation Stack")).ToList();

        Assert.All(slots, s => Assert.Equal((string.Empty, string.Empty, false), (s.Title, s.Detail, s.IsData)));
    }

    [Fact]
    public void An_Executor_Steps_To_The_Next_Time_Its_Current_Instruction_Is_Written()
    {
        var tree = BuildInRowExecution();

        TraceTreeSnapshotNode GetExecutor(ulong position) => tree.GetSnapshot(At(position)).Nodes.Single(n => n.Name == "CEsExec");

        var (before, starting, last) = (GetExecutor(150), GetExecutor(153), GetExecutor(155));

        Assert.Equal((true, At(153), At(155), (TracePosition?)null, "Evaluation Stack"),
                     (before.IsSteppable,
                      before.NextStep?.Position,
                      starting.NextStep?.Position,
                      last.NextStep?.Position,
                      before.StepTurnsOn));
    }

    [Fact]
    public void An_Executor_Steps_Back_To_The_Last_Time_Its_Current_Instruction_Changed()
    {
        var tree = BuildInRowExecution();

        TracePosition? GetPrevious(ulong position)
            => tree.GetSnapshot(At(position)).Nodes.Single(n => n.Name == "CEsExec").PreviousStep?.Position;

        Assert.Equal(((TracePosition?)null, (TracePosition?)null, At(153), At(155)),
                     (GetPrevious(150), GetPrevious(153), GetPrevious(155), GetPrevious(160)));
    }

    [Fact]
    public void A_Step_Passes_Over_The_Instruction_A_Jump_Moves_To_On_Its_Way_To_The_Target()
    {
        var tree = BuildJump();

        TraceTreeSnapshotNode GetExecutor(ulong position) => tree.GetSnapshot(At(position)).Nodes.Single(n => n.Name == "CEsExec");

        var (jump, target) = (GetExecutor(152), GetExecutor(155));

        Assert.Equal((At(155), At(152)), (jump.NextStep?.Position, target.PreviousStep?.Position));
    }

    [Fact]
    public void An_Executor_Whose_Current_Instruction_Never_Changes_Cannot_Step()
    {
        var executor = BuildExecution(hasInstructions: false).GetSnapshot(At(160)).Nodes.Single(n => n.Name == "CEsExec");

        Assert.Equal((false, (TracePoint?)null, (TracePoint?)null), (executor.IsSteppable, executor.PreviousStep, executor.NextStep));
    }

    [Fact]
    public void An_Executor_Shows_Its_Evaluation_Stack_Only_When_Turned_On_And_Never_As_An_Address()
    {
        var tree = BuildInRowExecution(isRun: true);

        var (off, on) = (tree.GetSnapshot(At(155), 2), tree.GetSnapshot(At(155), 2, fields: ShowEvaluationStack));

        var executor = on.Nodes.Single(n => n.Name == "CEsExec");

        Assert.Equal((false, false, true, false),
                     (tree.GetFieldChoices("CEsExec").Single(c => c.Name == "Evaluation Stack").IsDefault,
                      off.Nodes.Any(n => n.Field == "Evaluation Stack"),
                      on.Nodes.Any(n => n.Field == "Evaluation Stack"),
                      executor.Properties.Any(p => p.Name == "Evaluation Stack")));
    }

    private static TraceTreeFields ShowEvaluationStack { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CEsExec"] = new HashSet<string> { "Evaluation Stack" } },
            new Dictionary<string, IReadOnlySet<string>>());

    [Fact]
    public void A_Row_Buffer_Lists_Its_Slots_And_A_Value_Reading_It_Links_To_It()
    {
        var snapshot = BuildExecution(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var manager = snapshot.Nodes.Single(n => n.Key == buffer.Parent);

        var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        Assert.Equal(((long)Iterator, "Column 1", "42", true, true, "42", "42"),
                     (manager.Parent,
                      slot.Title,
                      slot.Detail,
                      buffer.IsList,
                      value.Links.Contains(buffer.Key),
                      value.Detail,
                      value.LinkValues.GetValueOrDefault("Value")));
    }

    [Fact]
    public void A_Row_Buffer_Slot_Watches_Its_Bytes_Through_The_Pointer_To_The_Buffer()
    {
        var tree = BuildExecution(isRun: true);

        var snapshot = tree.GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var watches = new TraceTreeWatchMap(snapshot.Nodes).GetWatches(buffer, "Slots", 0);

        Assert.Equal(new[] { (RowBuffer, 0x20), (Iterator + GetOffset("CQScanRowsetNew", "Prefetch Manager.Prefetch Buffer"), 8) },
                     watches.Take(2).Select(w => GetWatchAddress(tree, w)));

    }

    private static (ulong Address, int Length) GetWatchAddress(TraceTree tree, TraceTreeWatch watch)
        => (tree.Store.Blocks[watch.Block].Address + (ulong)watch.Offset, watch.Length);

    [Fact]
    public void A_Row_Buffer_Stays_A_Row_Buffer_When_An_Object_Starts_At_Its_Address()
    {
        var snapshot = BuildExecution(rowBufferClass: "CXVariant").GetSnapshot(At(160));

        var buffer = snapshot.Nodes.Single(n => n.Field == "Prefetch Buffer");

        var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

        Assert.Equal(("Prefetch Buffer", "Column 1"), (buffer.Name, slot.Title));
    }

    [Fact]
    public void A_Value_Reading_A_Slot_Takes_Its_Value_From_The_Slot()
    {
        var snapshot = BuildExecution(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

        Assert.Equal([slot.Key], snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue").Sources);
    }

    [Fact]
    public void A_Written_Row_Takes_Its_Columns_From_The_Object_That_Wrote_It()
    {
        var snapshot = BuildSentRow(isRun: true).GetSnapshot(At(180), 2);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor).Key;

        var column = snapshot.Nodes.Single(n => n.Name == "TestColumn");

        Assert.Equal(($"{executor}", $"{executor}"), (string.Join(",", column.Sources), string.Join(",", column.Via)));
    }

    [Fact]
    public void A_Row_Buffer_Slot_Holds_Its_Value_And_A_Value_Reading_It_Only_Refers_To_It()
    {
        var snapshot = BuildExecution(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

        var value = snapshot.Nodes.Single(n => n.Name == "TestRuntimeValue");

        Assert.Equal((true, true, true, false), (slot.IsData, slot.IsHeld, value.IsData, value.IsHeld));
    }

    [Fact]
    public void A_Row_Buffer_A_Fetch_Copied_Into_Comes_From_The_Rowset_With_No_Line_And_Its_Row_Shows_The_Record_Copied()
    {
        var snapshot = BuildFetch(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var rowset = snapshot.Nodes.Single(n => n.Address == Rowset);

        var row = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal((true, false, "(1:100:3)", true),
                     (buffer.Sources.Contains(rowset.Key), rowset.Fills.Contains(buffer.Key), row.Value, rowset.Sources.Contains(row.Key)));
    }

    [Fact]
    public void A_Rowset_That_Lets_Its_Row_Go_After_Its_Last_Fill_Still_Leads_To_The_Row_It_Filled_From()
    {
        var snapshot = BuildFetch(isRowReleased: true, isRun: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Address == Rowset);

        var row = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal((rowset.Key, "Row", "(1:100:3)"), (row.Parent, row.Field, row.Value));
    }

    [Fact]
    public void A_Filled_Record_Changes_When_A_Fill_Copies_The_Next_Record_Not_When_Its_Pointer_Moves()
    {
        var tree = BuildMovingRecord(isFilled: true);

        var watch = GetRecordWatch(tree);

        Assert.Equal((false, true), (tree.IsRecordChanged(watch, At(154), At(157)), tree.IsRecordChanged(watch, At(157), At(158))));
    }

    [Fact]
    public void A_Record_With_No_Fill_Changes_When_Its_Pointer_Moves()
    {
        var tree = BuildMovingRecord();

        var watch = GetRecordWatch(tree);

        Assert.Equal((true, false), (tree.IsRecordChanged(watch, At(154), At(157)), tree.IsRecordChanged(watch, At(157), At(159))));
    }

    [Fact]
    public void A_Record_On_A_Page_Buffer_Changes_When_Only_Its_Slot_Moves()
    {
        var tree = BuildMovingRecord(isSlotted: true);

        var watch = GetRecordWatch(tree);

        Assert.Equal((true, false), (tree.IsRecordChanged(watch, At(154), At(157)), tree.IsRecordChanged(watch, At(157), At(159))));
    }

    [Theory]
    [InlineData(false, false, 156)]
    [InlineData(true, false, 158)]
    [InlineData(false, true, 156)]
    public void A_Breakpoint_On_A_Record_Stops_Where_The_Record_It_Shows_Changes(bool isFilled, bool isSlotted, ulong moved)
    {
        var tree = BuildMovingRecord(isFilled, isSlotted);

        var snapshot = tree.GetSnapshot(At(160), 2);

        var row = snapshot.Nodes.Single(n => n.Address == Table);

        var chain = new TraceTreeWatchMap(snapshot.Nodes).GetWatchChains(TraceTreeBreakpoint.Create(row, "Record", -1)).Single();

        var hits = tree.GetHits([tree.GetWatchPath(chain, At(160))!], At(150), At(190));

        Assert.Equal([At(152), At(moved)], hits.Select(h => h.Point.Position));
    }

    [Theory]
    [InlineData(false, 156)]
    [InlineData(true, 158)]
    public void Stepping_Through_A_Record_Stops_Where_The_Record_It_Shows_Changes(bool isFilled, ulong moved)
    {
        var tree = BuildMovingRecord(isFilled);

        var steps = tree.GetRecordSteps([GetRecordWatch(tree)], At(150), At(190));

        Assert.Equal([At(152), At(moved)], steps.Select(s => s.Point.Position));
    }

    [Fact]
    public void Stepping_Through_A_Record_Copies_The_Block_Holding_It_Once_Not_At_Every_Move()
    {
        const ulong Small = 0x60;

        const ulong Large = 0x2000;

        var allocated = new[] { Small, Large }.Select(size =>
        {
            var tree = BuildMovingRecord(rowSize: size);

            List<TraceTreeRecordWatch> watches = [GetRecordWatch(tree)];

            return AllocationHelper.GetAllocatedBytes(() => tree.GetRecordSteps(watches, At(150), At(190)));
        }).ToArray();

        Assert.True(allocated[1] - allocated[0] < 4 * (long)(Large - Small), $"Allocated {allocated[0]} and {allocated[1]} bytes");
    }

    [Fact]
    public void A_Record_Watch_Equals_The_Watch_On_The_Same_Record_In_Another_Snapshot()
    {
        var tree = BuildMovingRecord(isFilled: true);

        var watches = new[] { At(160), At(170) }.Select(a => tree.GetSnapshot(a, 2)
                                                                  .Nodes.Single(n => n.Address == Table)
                                                                  .Properties.Single(p => p.Name == "Record").RecordWatch)
                                                .ToArray();

        Assert.Equal(watches[0], watches[1]);
    }

    [Fact]
    public void A_Record_Changes_The_Same_Whichever_Way_The_Playhead_Moves()
    {
        var tree = BuildMovingRecord();

        var watch = GetRecordWatch(tree);

        Assert.Equal((true, true), (tree.IsRecordChanged(watch, At(154), At(157)), tree.IsRecordChanged(watch, At(157), At(154))));
    }

    [Fact]
    public void Checking_A_Record_Nothing_Moved_Does_Not_Copy_The_Block_Holding_It()
    {
        const ulong Size = 0x2000;

        var tree = BuildMovingRecord(rowSize: Size);

        var watch = GetRecordWatch(tree);

        var allocated = AllocationHelper.GetAllocatedBytes(() => tree.IsRecordChanged(watch, At(157), At(159)));

        Assert.True(allocated < (long)Size, $"Allocated {allocated} bytes");
    }

    [Fact]
    public void A_Top_N_Rowset_Shows_The_Sort_Record_Its_Last_Fill_Copied_Into_The_Row_Buffer()
    {
        var snapshot = BuildTopNFetch(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var rowset = snapshot.Nodes.Single(n => n.Address == Rowset);

        Assert.Equal(("RowsetTopN", SortRecord, true), (rowset.LayoutClass, rowset.Value, buffer.Sources.Contains(rowset.Key)));
    }

    [Fact]
    public void A_Sort_Descriptor_Lists_The_Pages_Of_Its_Sort_And_Marks_The_Page_Its_Row_Is_On()
    {
        var snapshot = BuildTopNSort(isRun: true).GetSnapshot(At(160), 2);

        var descriptor = snapshot.Nodes.Single(n => n.Address == SortDescriptor);

        var record = snapshot.Nodes.Single(n => n.Field == "Record Pages");

        var compare = snapshot.Nodes.Single(n => n.Field == "Compare Pages");

        var rowset = snapshot.Nodes.Single(n => n.Address == Rowset);

        Assert.Equal((descriptor.Key, descriptor.Key, SortPage, ComparePage, true, false, true),
                     (record.Parent,
                      compare.Parent,
                      record.Address,
                      compare.Address,
                      record.IsCurrent,
                      compare.IsCurrent,
                      rowset.Sources.Contains(record.Key)));
    }

    [Fact]
    public void A_Sort_Descriptor_Lists_No_Pages_That_Are_Freed()
    {
        var snapshot = BuildTopNSort(pagesFreedAt: 158).GetSnapshot(At(160));

        Assert.DoesNotContain(snapshot.Nodes, n => n.Field is "Record Pages" or "Compare Pages");
    }

    [Fact]
    public void A_Sort_Descriptor_Keeps_The_Pages_Its_Sort_Frees_During_The_Run_Drawn_Idle()
    {
        var nodes = BuildTopNSort(pagesFreedAt: 170, isRun: true).GetSnapshot(At(180), 2).Nodes;

        var record = nodes.Single(n => n.Field == "Record Pages");

        var compare = nodes.Single(n => n.Field == "Compare Pages");

        Assert.Equal((SortPage, ComparePage, true, true),
                     (record.Address, compare.Address, record.IdleRoot == record.Key, compare.IdleRoot == compare.Key));
    }

    [Fact]
    public void A_Sort_Page_Keeps_Its_Node_When_A_Page_Below_It_Joins_The_Sort()
    {
        var tree = BuildTopNSort(isRun: true, lowerPageAt: 170);

        long GetKey(ulong at) => tree.GetSnapshot(At(at), 2).Nodes.Single(n => n.Field == "Record Pages" && n.Address == SortPage).Key;

        Assert.Equal(GetKey(165), GetKey(180));
    }

    private static TraceTreeFields ShowSortHeads { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["SORTDES"] = new HashSet<string> { "Cursor", "Run 0" } },
            new Dictionary<string, IReadOnlySet<string>>());

    [Fact]
    public void A_Sort_Cursor_Links_To_The_Compare_Page_Its_Entry_Is_On_And_Marks_The_Page_Current()
    {
        var nodes = BuildTopNSort(isRun: true, heads: [(156, "Cursor", ComparePage)]).GetSnapshot(At(160), 2, ShowSortHeads).Nodes;

        var descriptor = nodes.Single(n => n.Address == SortDescriptor);

        var cursor = nodes.Single(n => n.Field == "Cursor");

        var compare = nodes.Single(n => n.Field == "Compare Pages");

        Assert.Equal((descriptor.Key, $"0x{ComparePage:X}", "Cursor", true, true),
                     (cursor.Parent,
                      cursor.Name,
                      cursor.LinkFields.GetValueOrDefault(descriptor.Key),
                      cursor.Sources.Contains(compare.Key),
                      compare.IsCurrent));
    }

    [Fact]
    public void A_Compare_Page_Holding_The_Sort_Cursor_Links_To_The_Record_Page_Of_Its_Entry()
    {
        var nodes = BuildTopNSort(isRun: true, heads: [(156, "Cursor", ComparePage)]).GetSnapshot(At(160), 2, ShowSortHeads).Nodes;

        var descriptor = nodes.Single(n => n.Address == SortDescriptor);

        var compare = nodes.Single(n => n.Field == "Compare Pages");

        var record = nodes.Single(n => n.Field == "Record Pages");

        Assert.Equal(("Record", true), (compare.LinkFields.GetValueOrDefault(descriptor.Key), compare.Sources.Contains(record.Key)));
    }

    [Fact]
    public void A_Sort_Run_Links_To_The_Compare_Page_Its_Head_Is_On_Without_Marking_The_Page_Current()
    {
        var nodes = BuildTopNSort(isRun: true, heads: [(156, "Run", ComparePage + 0x28)]).GetSnapshot(At(160), 2, ShowSortHeads).Nodes;

        var descriptor = nodes.Single(n => n.Address == SortDescriptor);

        var run = nodes.Single(n => n.Field == "Run 0");

        var compare = nodes.Single(n => n.Field == "Compare Pages");

        Assert.Equal(("Run 0", true, false, 0),
                     (run.LinkFields.GetValueOrDefault(descriptor.Key),
                      run.Sources.Contains(compare.Key),
                      compare.IsCurrent,
                      compare.Links.Count));
    }

    [Fact]
    public void A_Sort_Cursor_Shows_No_Address_Row_Beside_Its_Link_And_Starts_Off()
    {
        var tree = BuildTopNSort(isRun: true, heads: [(156, "Cursor", ComparePage)]);

        var descriptor = tree.GetSnapshot(At(160), 2, ShowSortHeads).Nodes.Single(n => n.Address == SortDescriptor);

        var unselected = tree.GetSnapshot(At(160), 2).Nodes;

        Assert.Equal((false, false), (descriptor.Properties.Any(p => p.Name == "Cursor"), unselected.Any(n => n.Field == "Cursor")));
    }

    [Fact]
    public void A_Sort_Cursor_Keeps_Its_Row_With_No_Line_Once_It_Leaves_The_Compare_Pages()
    {
        var nodes = BuildTopNSort(isRun: true, heads: [(156, "Cursor", ComparePage), (175, "Cursor", 0)])
                    .GetSnapshot(At(180), 2, ShowSortHeads)
                    .Nodes;

        var cursor = nodes.Single(n => n.Field == "Cursor");

        var compare = nodes.Single(n => n.Field == "Compare Pages");

        Assert.Equal((true, 0, false, 0), (cursor.IsEmpty, cursor.Sources.Count, compare.IsCurrent, compare.Sources.Count));
    }

    [Fact]
    public void A_Page_A_Compare_Entry_Points_Into_Is_A_Record_Page_Of_The_Sort_When_The_Trace_Tracked_No_Page_There()
    {
        var nodes = BuildTopNSort(isRun: true, isRecordPageTracked: false).GetSnapshot(At(160), 2).Nodes;

        var descriptor = nodes.Single(n => n.Address == SortDescriptor);

        var record = nodes.Single(n => n.Field == "Record Pages");

        Assert.Equal((descriptor.Key, SortPage), (record.Parent, record.Address));
    }

    [Fact]
    public void A_Sort_Row_Marks_The_Untracked_Record_Page_It_Is_On_When_Its_Record_Cannot_Be_Read()
    {
        var nodes = BuildTopNSort(isRun: true, isRecordPageTracked: false).GetSnapshot(At(160), 2).Nodes;

        var record = nodes.Single(n => n.Field == "Record Pages");

        var rowset = nodes.Single(n => n.Address == Rowset);

        Assert.Equal((null, true, true), (rowset.Value, record.IsCurrent, rowset.Sources.Contains(record.Key)));
    }

    [Fact]
    public void A_Compare_Page_Holding_The_Sort_Cursor_Links_To_An_Untracked_Record_Page_Of_Its_Entry()
    {
        var nodes = BuildTopNSort(isRun: true, heads: [(156, "Cursor", ComparePage)], isRecordPageTracked: false)
                    .GetSnapshot(At(160), 2, ShowSortHeads)
                    .Nodes;

        var descriptor = nodes.Single(n => n.Address == SortDescriptor);

        var compare = nodes.Single(n => n.Field == "Compare Pages");

        var record = nodes.Single(n => n.Field == "Record Pages");

        Assert.Equal(("Record", true), (compare.LinkFields.GetValueOrDefault(descriptor.Key), compare.Sources.Contains(record.Key)));
    }

    [Fact]
    public void A_Sort_Insert_Feeds_The_Record_Pages_Of_Its_Sort_From_The_Column_The_Store_Writes()
    {
        var snapshot = BuildSortInsert(isRun: true).GetSnapshot(At(160), 2);

        var load = snapshot.Nodes.Single(n => n.Address == GetInstruction(0));

        var store = snapshot.Nodes.Single(n => n.Address == GetInstruction(1));

        var binding = snapshot.Nodes.Single(n => n.Address == Columns);

        var page = snapshot.Nodes.Single(n => n.Field == "Record Pages");

        Assert.Equal(($"{load.Key}", true, $"{binding.Key}", true),
                     (string.Join(",", binding.Sources), binding.Via.Contains(store.Key), string.Join(",", page.Sources), page.IsFed));
    }

    [Fact]
    public void A_Run_Draws_No_Line_From_A_Node_Without_A_Field_To_Name_It()
    {
        var tree = BuildSortInsert(isRun: true);

        var nodes = tree.GetSnapshot(At(165), 2).Nodes;

        var page = nodes.Single(n => n.Field == "Record Pages");

        var descriptor = nodes.Single(n => n.Address == SortDescriptor);

        Assert.Equal((true, false),
                     (page.IsFed, nodes.Any(n => n.Links.Contains(descriptor.Key) && !n.LinkFields.ContainsKey(descriptor.Key))));
    }

    [Fact]
    public void A_Sorted_Rowset_Shows_The_Record_Its_Row_Points_At_On_A_Record_Page()
    {
        var snapshot = BuildSortInsert(isRun: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Address == Rowset);

        var page = snapshot.Nodes.Single(n => n.Field == "Record Pages");

        Assert.Equal((SortRecord, true, true), (rowset.Value, rowset.Sources.Contains(page.Key), page.IsHeld));
    }

    [Fact]
    public void A_Prefetch_Buffer_Keeps_Its_Columns_Drawn_Idle_After_Its_Bindings_Are_Torn_Down()
    {
        var nodes = BuildFetch(isRun: true, columnsFreedAt: 170).GetSnapshot(At(180), 2).Nodes;

        var buffer = nodes.Single(n => n.Name == "Prefetch Buffer");

        var column = nodes.Single(n => n.Parent == buffer.Key);

        Assert.Equal((buffer.Key, "Column 1", true), (buffer.IdleRoot, column.Name, string.IsNullOrEmpty(column.Value)));
    }

    [Fact]
    public void A_Fill_Updates_Its_Buffer_But_Not_The_Rows_It_Copied_From()
    {
        var tree = BuildFetch(isRun: true);

        bool[] GetUpdated(TracePosition? after)
        {
            var snapshot = tree.GetSnapshot(At(160), 2, flowsAfter: after);

            return [snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer").IsUpdated,
                    snapshot.Nodes.Single(n => n.Address == Rowset).IsUpdated,
                    snapshot.Nodes.Single(n => n.Address == Table).IsUpdated];
        }

        Assert.Equal(("True,False,False", "False,False,False", "False,False,False"),
                     (string.Join(",", GetUpdated(At(150))), string.Join(",", GetUpdated(At(155))), string.Join(",", GetUpdated(null))));
    }

    [Fact]
    public void A_Row_Written_Again_Is_Updated_When_Its_Latest_Write_Is_After_The_Previous_Position()
    {
        var tree = BuildSentRow(writers: [(Executor, Column, At(150)), (Executor, Column, At(175))], isRun: true);

        bool IsUpdated(ulong after)
            => tree.GetSnapshot(At(180), 2, flowsAfter: At(after)).Nodes.Single(n => n.Name == "TestColumn").IsUpdated;

        Assert.Equal((true, false), (IsUpdated(172), IsUpdated(176)));
    }

    [Fact]
    public void A_Snapshot_Does_Not_Copy_The_Writes_Of_The_Run()
    {
        const int Count = 10_000;

        var allocated = new[] { 0, Count }.Select(count =>
        {
            var tree = BuildSentRow(writers: [(Executor, Column, At(170)), .. Enumerable.Repeat((0x10UL, 0x20UL, At(150)), count)],
                                    isRun: true);

            return AllocationHelper.GetAllocatedBytes(() => tree.GetSnapshot(At(180), 2));
        }).ToArray();

        Assert.True(allocated[1] - allocated[0] < Count, $"Allocated {allocated[0]} and {allocated[1]} bytes");
    }

    [Fact]
    public void The_Link_Fields_Of_A_Class_Are_Read_Once_For_Every_Snapshot()
    {
        var tree = BuildMovingRecord();

        tree.GetSnapshot(At(160), 2);

        var fields = tree.GetLinkFields("TestRowset");

        tree.GetSnapshot(At(170), 2);

        Assert.Same(fields, tree.GetLinkFields("TestRowset"));
    }

    [Fact]
    public void A_Run_Snapshot_Shows_The_Record_At_Its_Position_When_The_Playhead_Moves_Back_And_Forward()
    {
        var tree = BuildMovingRecord();

        string GetRecord(ulong position)
            => tree.GetSnapshot(At(position), 2).Nodes.Single(n => n.Address == Table).Properties.Single(p => p.Name == "Record").Value;

        Assert.Equal(["(1:100:4)", "(1:100:3)", "(1:100:4)"], [GetRecord(160), GetRecord(154), GetRecord(160)]);
    }

    [Fact]
    public void A_Run_Snapshot_Does_Not_Copy_The_Blocks_It_Reads_Again_For_Every_Frame()
    {
        const ulong Small = 0x60;

        const ulong Large = 0x2000;

        var allocated = new[] { Small, Large }.Select(size =>
        {
            var tree = BuildMovingRecord(rowSize: size);

            return AllocationHelper.GetAllocatedBytes(() => tree.GetSnapshot(At(160), 2));
        }).ToArray();

        Assert.True(allocated[1] - allocated[0] < (long)(Large - Small), $"Allocated {allocated[0]} and {allocated[1]} bytes");
    }

    [Fact]
    public void A_Snapshot_Reads_Each_Position_Through_One_Reader()
    {
        var tree = BuildMovingRecord(isFilled: true);

        var fields = TraceTreeFields.Default.Bind(tree);

        var builder = new TraceTreeSnapshotBuilder.ExecutionBuilder(tree, At(160), 2, fields, tree.Labels, tree.GetRunMap(2, fields));

        Assert.Same(builder.GetMemory(At(158)), builder.GetMemory(At(158)));
    }

    [Fact]
    public void Snapshots_Share_The_Field_Offsets_Of_A_Class()
    {
        var tree = BuildMovingRecord();

        IReadOnlyDictionary<string, int> GetOffsets(ulong position)
            => tree.GetSnapshot(At(position), 2).Nodes.Single(n => n.Address == Table).FieldOffsets;

        Assert.Same(GetOffsets(160), GetOffsets(170));
    }

    [Fact]
    public void The_Classes_Of_A_Node_Are_Read_Once()
    {
        var tree = BuildMovingRecord();

        Assert.Same(tree.GetNodeClasses("TestRowset", "Scan"), tree.GetNodeClasses("TestRowset", "Scan"));
    }

    [Fact]
    public void A_Field_Saved_To_The_Layout_Joins_The_Link_Fields_Of_Its_Class()
    {
        const ulong Holder = 0x1F4_000A_0000;

        var store = MemoryHistoryStoreHelper.Build([Block(Holder, 0x20, 1)], [(5, Holder, [1])])
                                            .WithTestLayout("TestSavedHolder|Count|0x08|4|Number||");

        var tree = TraceTree.Build(new FakeTraceRepository(store), Compile, [Compile]);

        tree.GetLinkFields("TestSavedHolder");

        store.Layout.SetUserField("TestSavedHolder", new MemoryField("Saved", 0x10, 8), 1);

        Assert.Contains(tree.GetLinkFields("TestSavedHolder"), f => f.Name == "Saved");
    }

    [Fact]
    public void An_Instruction_Is_Updated_When_Its_Executor_Moves_On_To_It()
    {
        var tree = BuildInRowExecution(isRun: true);

        (bool Load, bool Contains, bool Value) GetUpdated(ulong after)
        {
            var snapshot = tree.GetSnapshot(At(160), 2, flowsAfter: At(after));

            return (snapshot.Nodes.Single(n => n.Address == GetInstruction(0)).IsUpdated,
                    snapshot.Nodes.Single(n => n.Address == GetInstruction(1)).IsUpdated,
                    GetNode(snapshot, RuntimeValue).IsUpdated);
        }

        Assert.Equal(((false, true, false), (true, true, false)), (GetUpdated(154), GetUpdated(150)));
    }

    [Fact]
    public void The_Operand_A_Store_Instruction_Writes_To_Is_Updated_When_The_Instruction_Runs_And_A_Loaded_One_Is_Not()
    {
        var tree = BuildInRowExecution(isRun: true, hasStore: true);

        bool IsUpdated(ulong after, ulong operand)
            => tree.GetSnapshot(At(160), 2, flowsAfter: At(after)).Nodes.Single(n => n.Address == operand).IsUpdated;

        Assert.Equal((true, false, false), (IsUpdated(150, Constant), IsUpdated(150, RuntimeValue), IsUpdated(155, Constant)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Program_Is_Embedded_In_Its_Executor_When_The_Executor_Embeds_It(bool isRun)
    {
        var stage = isRun ? 2 : 1;

        TraceTreeSnapshotNode GetProgram(bool embedsProgram)
            => BuildInRowExecution(isRun: isRun, embedsProgram: embedsProgram).GetSnapshot(At(160), stage)
                                                                             .Nodes
                                                                             .Single(n => n.Address == Compiled);

        Assert.Equal((TraceTreeNodeType.CompiledExpression, TraceTreeNodeType.EmbeddedObject, true),
                     (GetProgram(false).Type, GetProgram(true).Type, GetProgram(true).IsExpression));
    }

    [Fact]
    public void A_Stack_Slot_Is_Updated_With_The_Instruction_That_Pushed_It()
    {
        var tree = BuildInRowExecution(isRun: true);

        bool IsUpdated(ulong after)
            => tree.GetSnapshot(At(155), 2, fields: ShowEvaluationStack, flowsAfter: At(after))
                   .Nodes
                   .Single(n => n.Field == "Evaluation Stack")
                   .IsUpdated;

        Assert.Equal((true, false), (IsUpdated(152), IsUpdated(153)));
    }

    [Fact]
    public void An_Instruction_A_Jump_Passes_Over_Is_Not_Updated()
    {
        var snapshot = BuildJump(isRun: true).GetSnapshot(At(155), 2, flowsAfter: At(151));

        Assert.Equal((true, false),
                     (snapshot.Nodes.Single(n => n.Address == GetInstruction(0)).IsUpdated,
                      snapshot.Nodes.Single(n => n.Address == GetInstruction(1)).IsUpdated));
    }

    private static TraceTree BuildFetch(bool isRowReleased = false, bool isRun = false, ulong? columnsFreedAt = null)
    {
        const ulong Row = Table;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x100, 140),
                           Block(Row, 0x60, 140),
                           Block(Bindings, 0x110, 140, columnsFreedAt + 8),
                           Block(Columns, BindingSize, 140, columnsFreedAt),
                           Block(RowBuffer, 2 * VariantSize, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset)),

                           .. GetFetchWrites(),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           (154, Row + 0x50, BitConverter.GetBytes(RecordAddress)),
                           (158, Row + 0x50, BitConverter.GetBytes(0UL)),
                           .. isRowReleased ? [(158UL, Rowset + 0xB8, BitConverter.GetBytes(0UL))] : Array.Empty<(ulong, ulong, byte[])>(),
                           .. columnsFreedAt is { } freed
                               ? [(freed + 5, Bindings + GetOffset("AccBindings", "Column Bindings"), BitConverter.GetBytes(0UL))]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [Row] = "TestRow" };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetRecordText = (a, p) => a == RecordAddress && p == At(155) ? "(1:100:3)" : null,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                   Fills = [(Rowset + 0xB8, RowBuffer + VariantSize, At(155), null)]
                               },
                               Compile,
                               isRun ? GetRunStages(150) : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. ScanRules, .. FetchRules]));
    }

    private static TraceTree BuildMovingRecord(bool isFilled = false, bool isSlotted = false, ulong rowSize = 0x60)
    {
        const ulong Row = Table;

        const ulong NextRecord = RecordAddress + 0x20;

        const ulong Slot = 0x58;

        (ulong, ulong, byte[])[] moves = isSlotted
            ? [(152, Row + 0x50, BitConverter.GetBytes(PageBuffer)),
               (152, Row + Slot, BitConverter.GetBytes(3)),
               (156, Row + Slot, BitConverter.GetBytes(4))]
            : [(152, Row + 0x50, BitConverter.GetBytes(RecordAddress)),
               (156, Row + 0x50, BitConverter.GetBytes(NextRecord))];

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x100, 140),
                           Block(Row, rowSize, 140),
                           Block(Bindings, 0x110, 140),
                           Block(Columns, BindingSize, 140),
                           Block(RowBuffer, 2 * VariantSize, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset)),
                           .. GetFetchWrites(),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           .. moves])
            .WithTestLayout($"TestRow|Slot|0x{Slot:X}|4|Number||");

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [Row] = "TestRow" };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetRecordText = (a, _) => a == RecordAddress ? "(1:100:3)" : a == NextRecord ? "(1:100:4)" : null,
                                   GetBufferRecordText = (a, slot, _) => a == PageBuffer ? $"(1:100:{slot})" : null,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                   Fills = isFilled
                                       ? [(Rowset + 0xB8, RowBuffer + VariantSize, At(153), null),
                                          (Rowset + 0xB8, RowBuffer + VariantSize, At(158), null)]
                                       : []
                               },
                               Compile,
                               GetRunStages(150),
                               definition: Rules([.. RunStageRules,
                                                  .. ScanRules,
                                                  "Field|TestFetchScan|Source Rowset|On",
                                                  "Field|TestRowset|Row|Own,Container",
                                                  isSlotted ? "Record|TestRow|Record|Slot" : "Record|TestRow|Record"]));
    }

    private static TraceTreeRecordWatch GetRecordWatch(TraceTree tree)
        => tree.GetSnapshot(At(160), 2).Nodes.Single(n => n.Address == Table).Properties.Single(p => p.Name == "Record").RecordWatch!;

    private static TraceTree BuildTopNFetch(bool isRun = false)
    {
        var row = GetOffset("RowsetTopN", "Row");

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x100, 140),
                           Block(Bindings, 0x110, 140),
                           Block(Columns, BindingSize, 140),
                           Block(RowBuffer, 2 * VariantSize, 140)],
                          [(150, Iterator + GetOffset("CQScanSortNew", "Rowset"), BitConverter.GetBytes(Rowset)),
                           .. GetFetchWrites(),
                           (154, Rowset + row, BitConverter.GetBytes(RecordAddress)),
                           (158, Rowset + row, BitConverter.GetBytes(RecordAddress + 0x7E))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetTopN" };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetRecordText = (a, p) => a == RecordAddress && p == At(155) ? SortRecord : null,
                                   Constructions = [Construct(Iterator, "TestSortScan", 140)],
                                   Fills = [(Rowset, RowBuffer, At(155), null)]
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. ScanRules, .. SortRules]));
    }

    private static TraceTree BuildTopNSort(ulong? pagesFreedAt = null,
                                           bool isRun = false,
                                           ulong? lowerPageAt = null,
                                           (ulong At, string Field, ulong Entry)[]? heads = null,
                                           bool isRecordPageTracked = true)
    {
        const ulong LowerPage = SortPage - 0x1000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x100, 140),
                           Block(TopNDescriptor, 0x50, 140),
                           Block(SortDescriptor, 0x260, 140),
                           .. isRecordPageTracked ? [Block(SortPage, 0x1000, 140, pagesFreedAt)] : Array.Empty<MemoryBlock>(),
                           Block(ComparePage, 0x1000, 140, pagesFreedAt),
                           .. lowerPageAt is { } joined ? [Block(LowerPage, 0x1000, joined)] : Array.Empty<MemoryBlock>()],
                          [(150, Iterator + GetOffset("CQScanSortNew", "Rowset"), BitConverter.GetBytes(Rowset)),
                           (150, Rowset + GetOffset("RowsetTopN", "Top N Descriptor"), BitConverter.GetBytes(TopNDescriptor)),
                           (150, TopNDescriptor + GetOffset("TOPNDES", "Sort Descriptor"), BitConverter.GetBytes(SortDescriptor)),
                           (150, SortDescriptor + GetOffset("SORTDES", "Fixed Record Length"), BitConverter.GetBytes((ushort)0x7E)),
                           (151, RecordAddress, [0x10]),
                           (152, ComparePage + GetOffset("SortEntry", "Record"), BitConverter.GetBytes(RecordAddress)),
                           (154, Rowset + GetOffset("RowsetTopN", "Row"), BitConverter.GetBytes(RecordAddress)),
                           .. lowerPageAt is { } written ? [(written + 1, LowerPage, [0x10])] : Array.Empty<(ulong, ulong, byte[])>(),
                           .. (heads ?? []).Select(h => (h.At,
                                                         SortDescriptor + GetOffset("SORTDES", h.Field),
                                                         BitConverter.GetBytes(h.Entry)))],
                          owners: [0,
                                   0,
                                   Iterator,
                                   Iterator,
                                   .. isRecordPageTracked ? new[] { Iterator } : [],
                                   Iterator,
                                   .. lowerPageAt is null ? [] : new[] { Iterator }]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetTopN",
            [TopNDescriptor] = "TOPNDES",
            [SortDescriptor] = "SORTDES"
        };

        List<(int Block, TraceSortPartType Type)> pages =
        [
            .. isRecordPageTracked ? new[] { (GetBlock(store, SortPage), TraceSortPartType.RecordPage) } : [],
            (GetBlock(store, ComparePage), TraceSortPartType.ComparePage),
            .. lowerPageAt is null ? [] : new[] { (GetBlock(store, LowerPage), TraceSortPartType.RecordPage) }
        ];

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetRecordText = (a, _) => a == RecordAddress && isRecordPageTracked ? SortRecord : null,
                                   GetSortPages = i => i == Iterator ? pages : [],
                                   Constructions = [Construct(Iterator, "TestSortScan", 140)]
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. SortRules]));
    }

    private static TraceTree BuildSortInsert(bool isRun = false)
    {
        const ulong SortRow = Name;

        MemoryBlock[] statement = isRun ? [Block(Top, 0x100, 1), Block(Range, 0x200, 140)] : [];

        (ulong, ulong, byte[])[] run = isRun
            ? [(150, Top + 0xC0, BitConverter.GetBytes(Range)),
               (150, Range + 0xA0, BitConverter.GetBytes(Iterator)),
               (160, Top + 0x0C, [1])]
            : [];

        var store = Build([Block(Iterator, 0x220, 140),
                           Block(Rowset, 0x200, 140),
                           Block(SortDescriptor, 0x260, 140),
                           Block(SortPage, 0x1000, 140),
                           Block(ComparePage, 0x1000, 140),
                           Block(Executor, 0x88, 140),
                           Block(Compiled, 0x80, 1),
                           Block(Instructions, 3 * InstructionSize, 1),
                           Block(Inputs, 0x10, 1),
                           Block(SortRow, 0x50, 1),
                           Block(Constant, 0x58, 1),
                           Block(Bindings, 0x80, 1),
                           Block(Columns, BindingSize, 1),
                           .. statement],
                          [(150, Iterator + GetOffset("CQScanSortNew", "Rowset"), BitConverter.GetBytes(Rowset)),
                           (150, Iterator + GetOffset("CQScanSortNew", "Push Row Executor"), BitConverter.GetBytes(Executor)),
                           (150, Rowset + GetOffset("RowsetSorted", "Sort Descriptor"), BitConverter.GetBytes(SortDescriptor)),
                           (150, SortDescriptor + GetOffset("SORTDES", "Fixed Record Length"), BitConverter.GetBytes((ushort)0x7E)),
                           (151, RecordAddress, [0x10]),
                           (152, ComparePage + GetOffset("SortEntry", "Record"), BitConverter.GetBytes(RecordAddress)),
                           (154, Rowset + GetOffset("RowsetSorted", "Row"), BitConverter.GetBytes(RecordAddress)),
                           (150, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                           (5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (5, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(Inputs)),
                           (5, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(2)),
                           (5, Inputs, BitConverter.GetBytes(SortRow)),
                           (5, Inputs + 8, BitConverter.GetBytes(Constant)),
                           (5, GetInstruction(0), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(1), GetCode(StoreHandler, 1)),
                           (4, GetInstruction(2), GetCode(LoadHandler)),
                           (5, GetInstruction(2), GetCode(0)),
                           (5, SortRow + 0x08, [1]),
                           (5, SortRow + 0x28, BitConverter.GetBytes(Bindings)),
                           (5, Bindings + GetOffset("AccBindings", "HoBt Id"), BitConverter.GetBytes(0x10000UL)),
                           (5, Bindings + GetOffset("AccBindings", "Column Count"), BitConverter.GetBytes((ushort)1)),
                           (5, Bindings + GetOffset("AccBindings", "Column Bindings"), BitConverter.GetBytes(Columns)),
                           (5, Columns, GetFetchColumn()),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (40, Compiled + 0x20, [1]),
                           .. run],
                          isRun ? Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)) : null,
                          owners: [0, 0, Iterator, Iterator, Iterator, 0, 0, 0, 0, Iterator, 0, 0, 0, .. statement.Select(_ => 0UL)]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetSorted",
            [SortDescriptor] = "SORTDES",
            [Executor] = "CEsExec",
            [SortRow] = "TestSortRow",
            [Constant] = "TestConstantValue",
            [Bindings] = "AccBindings",
            [Top] = "TestStatement",
            [Range] = "TestQueryScan"
        };

        List<(int Block, TraceSortPartType Type)> pages =
        [
            (GetBlock(store, SortPage), TraceSortPartType.RecordPage),
            (GetBlock(store, ComparePage), TraceSortPartType.ComparePage)
        ];

        TraceStage[] stages = isRun
            ? [Compile,
               Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
               Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
               Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)]
            : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)];

        (ulong, string, uint, TracePosition)[] constructions = isRun
            ? [Construct(Top, "TestStatement", 110), Construct(Range, "TestQueryScan", 140)]
            : [];

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetSymbolText = a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null,
                                   GetRecordText = (a, _) => a == RecordAddress ? SortRecord : null,
                                   GetSortPages = i => i == Iterator ? pages : [],
                                   Constructions = [Construct(Compiled, "CEsComp", 3),
                                                    Construct(Iterator, "TestSortScan", 140),
                                                    .. constructions]
                               },
                               Compile,
                               stages,
                               definition: Rules([.. ExecutionRules,
                                                  .. SortRules,
                                                  "Field|TestSortRow|Bindings|Own,Container",
                                                  "Same Column|ColumnBinding|Ordinal|AccBindings|HoBt Id",
                                                  "Sort Insert|TestSortRow"]));


    }

    private static (ulong, ulong, byte[])[] GetFetchWrites()
        => [(150, Iterator + GetOffset("CQScanRowsetNew", "Prefetch Manager.Prefetch Buffer"), BitConverter.GetBytes(RowBuffer)),
            (150, Iterator + GetOffset("CQScanRowsetNew", "Prefetch Manager.Row Bindings"), BitConverter.GetBytes(Bindings)),
            (150, Bindings + GetOffset("AccBindings", "Column Count"), BitConverter.GetBytes((ushort)1)),
            (150, Bindings + GetOffset("AccBindings", "Column Bindings"), BitConverter.GetBytes(Columns)),
            (150, Columns, GetFetchColumn()),
            (155, RowBuffer + GetOffset("CXVariant", "Value"), BitConverter.GetBytes(42L))];

    private static byte[] GetFetchColumn()
    {
        var binding = TestLayout.ColumnBinding;

        var column = new byte[TestLayout.GetKnownSize("ColumnBinding")];

        BitConverter.GetBytes(4).CopyTo(column, binding.RecordOffsetField.Offset);

        BitConverter.GetBytes((ushort)1).CopyTo(column, binding.OrdinalField.Offset);

        BitConverter.GetBytes(8).CopyTo(column, binding.ValueOffsetField.Offset);

        BitConverter.GetBytes((ushort)4).CopyTo(column, binding.MaximumLengthField.Offset);

        column[binding.TypeField.Offset] = 0x38;

        BitConverter.GetBytes(1u).CopyTo(column, binding.FlagsField.Offset);

        return column;
    }

    private static byte[] GetVariant(byte type, long value, byte status = 0, long length = 0)
    {
        var variant = TestLayout.RowBuffer;

        var bytes = new byte[variant.EntryField.Length];

        bytes[variant.StatusField.Offset] = status;

        bytes[variant.TypeField.Offset] = type;

        BitConverter.GetBytes(value).CopyTo(bytes, variant.ValueField.Offset);

        BitConverter.GetBytes(length).CopyTo(bytes, variant.LengthField.Offset);

        return bytes;
    }

    private static ulong GetInstruction(int index) => Instructions + (ulong)index * InstructionSize;

    private static byte[] GetCode(ulong handler, int stackChange = 0, int parameter = 0, ulong target = 0)
    {
        var code = TestLayout.CodeInstruction;

        var bytes = new byte[code.Size];

        BitConverter.GetBytes(handler).CopyTo(bytes, code.HandlerField.Offset);

        BitConverter.GetBytes(stackChange).CopyTo(bytes, code.StackChangeField.Offset);

        BitConverter.GetBytes(parameter).CopyTo(bytes, code.FirstParameterField.Offset);

        BitConverter.GetBytes(target).CopyTo(bytes, code.SecondParameterField.Offset);

        return bytes;
    }

    [Fact]
    public void A_Pointer_To_A_Second_Virtual_Table_Leads_To_The_Object()
    {
        const ulong Statement = Top;

        var store = Build([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                          [(50, Compiled, BitConverter.GetBytes(PrimaryVtable)),
                           (50, Compiled + 0x08, BitConverter.GetBytes(InterfaceVtable)),
                           (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled + 0x08)),
                           (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                           (160, Statement + 0x0C, [1]),
                           (160, Compiled + 0x20, [2])]);

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       GetSymbolText = v => v is PrimaryVtable or InterfaceVtable ? "CEsComp::`vftable'" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules());

        Assert.Equal("Program", GetNode(tree.GetSnapshot(At(160)), Compiled).Field);
    }

    [Fact]
    public void Memory_Reused_After_A_Compile_Object_Is_Freed_Takes_Its_New_Class()
    {
        const ulong Statement = Top;

        var store = Build([Block(Statement, 0x100, 1), Block(Expression, 0xB0, 2, 100), Block(Expression, 0x88, 140)],
                          [(5, Expression + 0x40, [1]),
                           (130, Statement + 0xD0, BitConverter.GetBytes(Expression)),
                           (150, Expression + 0x08, [1]),
                           (160, Statement + 0x0C, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, p) => a == Statement
                                                                ? "TestStatement"
                                                                : a == Expression && p >= At(140) ? "CEsExec" : null,
                                       Constructions = [Construct(Expression, "TestExpression", 3),
                                                        Construct(Statement, "TestStatement", 110)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules());

        var executor = tree.GetSnapshot(At(160)).Nodes.Single(n => n.Field == "Output Executor");

        Assert.Equal("CEsExec", executor.Name);
    }

    [Fact]
    public void A_Rowset_Is_Named_By_The_Table_Alias_Of_Its_Scans_Plan_Object()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(Range, 0x1E8, 100),
                           Block(ObjectName, 0x90, 100), Block(Name, 0x20, 100), Block(Schema, 0x40, 100)],
                          [(110, Range + 0x170, BitConverter.GetBytes(ObjectName)),
                           (110, ObjectName + 0x68, BitConverter.GetBytes(Name)),
                           (110, ObjectName + 0x70, BitConverter.GetBytes(Schema)),
                           (110, Name, [.. System.Text.Encoding.Unicode.GetBytes("HeapTable"), 0, 0]),
                           (110, Schema, [.. System.Text.Encoding.Unicode.GetBytes("ix_HeapTable_TextField"), 0, 0]),
                           (150, Iterator + 0x10, BitConverter.GetBytes(Range)),
                           (150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0x08, [1])]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [Range] = "TestTablePlanObject", [ObjectName] = "TestAlias" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestRowsetScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      "Field|TestRowsetScan|Rowset|On",
                                                      "Owner Name|TestRowset|Plan Object.Table Alias",
                                                      "Value|TestAlias|{Table},{Index}"]));

        var rowset = tree.GetSnapshot(At(160), 2).Nodes.Single(n => n.Name == "TestRowset");

        Assert.Equal("HeapTable · ix_HeapTable_TextField", rowset.Value);
    }

    [Fact]
    public void A_Multi_Range_Enumerator_Lists_Each_Range_It_Holds()
    {
        var snapshot = BuildMultiRange();

        var owner = snapshot.Nodes.Single(n => n.Name == "TestRangeList");

        var elements = snapshot.Nodes.Where(n => n.Parent == owner.Key).OrderBy(n => n.Index).ToList();

        var ranges = elements.Select(e => snapshot.Nodes.Single(n => n.Parent == e.Key).Address);

        Assert.Equal((true, "0,1,2", $"{Rowset},{Executor},{Value}"),
                     (owner.IsList, string.Join(",", elements.Select(e => e.Index)), string.Join(",", ranges)));
    }

    [Fact]
    public void A_Range_Element_Names_The_Range_It_Leads_To_And_Lists_Its_Range_Index()
    {
        var snapshot = BuildMultiRange();

        var owner = snapshot.Nodes.Single(n => n.Name == "TestRangeList");

        var elements = snapshot.Nodes.Where(n => n.Parent == owner.Key).OrderBy(n => n.Index).ToList();

        string GetCells(string name) => string.Join(",", elements.Select(e => e.Cells.Single(c => c.Name == name).Value));

        var isAddress = elements.Any(e => e.Cells.Single(c => c.Name == "Range").Address is not null);

        Assert.Equal(("TestRangeSingle,TestRangeSingle,TestRangeSingle", "0,1,2", false),
                     (GetCells("Range"), GetCells("Range Index"), isAddress));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(4, 2)]
    [InlineData(-1, -1)]
    public void A_Range_Scan_Marks_The_Element_Whose_Ranges_Hold_Its_Current_Range_And_Lists_The_Range_Once(int current, int expected)
    {
        var snapshot = BuildMultiRange(current, [0, 2, 3], isRun: true);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestRangeList");

        var scan = snapshot.Nodes.Single(n => n.Name == "TestRangeScan");

        Assert.Equal(("Ranges", expected, 1),
                     (owner.CurrentList, owner.CurrentIndex, scan.Properties.Count(p => p.Name == "Current Range")));
    }

    [Fact]
    public void A_Switch_Lists_Each_Value_With_A_Static_Value_Among_Them()
    {
        var snapshot = BuildSwitch(0).GetSnapshot(At(160), 1);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestValueSwitch");

        var values = snapshot.Nodes.Where(n => n.Parent == owner.Key && n.Field == "Values").OrderBy(n => n.Index).ToList();

        Assert.Equal(("0,1,2", "TestOperand,TestNull,TestOperand", "NULL"),
                     (string.Join(",", values.Select(v => v.Index)), string.Join(",", values.Select(v => v.Name)), values[1].Detail));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Switch_Lists_Its_Selector_And_Marks_The_Value_It_Selects(int selected)
    {
        var snapshot = BuildSwitch(selected, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestValueSwitch");

        Assert.Equal(("Values", selected, $"{selected}"),
                     (owner.CurrentList, owner.CurrentIndex, owner.Properties.Single(p => p.Name == "Selector").Value));
    }

    [Fact]
    public void A_Switch_Selector_Is_Watched_At_The_Number_It_Points_To_So_It_Steps_When_The_Selection_Changes()
    {
        var snapshot = BuildSwitch(1, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch);

        var watch = snapshot.Nodes.Single(n => n.Name == "TestValueSwitch").Properties.Single(p => p.Name == "Selector").Watch ?? default;

        Assert.Equal((0x138, sizeof(int)), (watch.Offset, watch.Length));
    }

    [Fact]
    public void A_Switch_Links_Its_Selector_To_The_Field_Of_The_Object_It_Points_Into()
    {
        var snapshot = BuildSwitch(1, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestValueSwitch");

        var iterator = snapshot.Nodes.Single(n => n.Address == Iterator).Key;

        Assert.Equal(("Selector", "Current Input"),
                     (owner.LinkFields.GetValueOrDefault(iterator), owner.LinkTargetFields.GetValueOrDefault(iterator)));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "NULL")]
    public void A_Switch_Takes_The_Value_Of_The_Value_It_Selects(int selected, string? expected)
        => Assert.Equal(expected,
                        BuildSwitch(selected, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch)
                                                          .Nodes
                                                          .Single(n => n.Name == "TestValueSwitch")
                                                          .Value);

    [Fact]
    public void A_Switch_Links_A_Repeated_Value_At_Its_Index()
    {
        var snapshot = BuildSwitch(2, isNullRepeated: true, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestValueSwitch");

        var values = snapshot.Nodes.Where(n => n.Parent == owner.Key && n.Field == "Values").OrderBy(n => n.Index).ToList();

        Assert.Equal(("0,1", "2", "NULL"),
                     (string.Join(",", values.Select(v => v.Index)),
                      string.Join(",", owner.LinkIndexes.GetValueOrDefault(values[1].Key, [])),
                      owner.Value));
    }

    [Fact]
    public void A_Switch_Keeps_Its_Own_Value_Inside_It_Beside_A_Null_It_Shares()
    {
        var snapshot = BuildSwitch(0, isNullRepeated: true).GetSnapshot(At(160), 1);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestValueSwitch");

        var values = snapshot.Nodes.Where(n => n.Parent == owner.Key && n.Field == "Values").OrderBy(n => n.Index).ToList();

        Assert.Equal([TraceTreeNodeType.EmbeddedObject, TraceTreeNodeType.LinkedObject], values.Select(v => v.Type));
    }

    [Theory]
    [InlineData(true, true, TraceTreeNodeType.EmbeddedObject, TraceTreeNodeType.EmbeddedObject)]
    [InlineData(false, true, TraceTreeNodeType.EmbeddedObject, TraceTreeNodeType.LinkedObject)]
    [InlineData(true, false, TraceTreeNodeType.BoundValue, TraceTreeNodeType.EmbeddedObject)]
    public void A_Value_Is_Shown_Inside_Its_Array_With_Its_Index_And_Rows_Beside_The_Other_Elements_When_Its_Class_Has_A_Nest_Line(
        bool isEmbed,
        bool isNest,
        TraceTreeNodeType innerType,
        TraceTreeNodeType otherType)
    {
        var snapshot = BuildInnerSwitch(isEmbed, isNest).GetSnapshot(At(160), 2, ShowTestSwitch);

        var inner = snapshot.Nodes.Single(n => n.Address == Executor);

        var other = snapshot.Nodes.Single(n => n.Address == Rowset);

        Assert.Equal((innerType, isNest, "Values", 1, "1", otherType, true),
                     (inner.Type,
                      inner.IsNested,
                      inner.Field,
                      inner.Index,
                      inner.Properties.SingleOrDefault(p => p.Name == "Selector")?.Value,
                      other.Type,
                      other.IsNested == (otherType == TraceTreeNodeType.EmbeddedObject)));
    }

    private const ulong StaticValue = 0x7FF8_0000_7000;

    private static TraceTreeFields ShowTestSwitch { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["TestSwitchScan"] = new HashSet<string> { "Switch" } },
            new Dictionary<string, IReadOnlySet<string>>());

    private static TraceTree BuildSwitch(int selected, bool isNullRepeated = false, bool isRun = false)
    {
        const ulong Switch = Value;

        const ulong Values = Inputs;

        const ulong First = Rowset;

        const ulong Third = Executor;

        var store = Build([Block(Iterator, 0x200, 140),
                           Block(Switch, 0x20, 140),
                           Block(Values, 0x18, 140),
                           Block(First, 0x20, 140),
                           Block(Third, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Switch)),
                           (150, Switch + 0x08, BitConverter.GetBytes(Values)),
                           (150, Switch + 0x10, BitConverter.GetBytes(Iterator + 0x138)),
                           (150, Values, BitConverter.GetBytes(First)),
                           (150, Values + 0x08, BitConverter.GetBytes(StaticValue)),
                           (150, Values + 0x10, BitConverter.GetBytes(isNullRepeated ? StaticValue : Third)),
                           (150, First, BitConverter.GetBytes(PrimaryVtable)),
                           (150, Third, BitConverter.GetBytes(PrimaryVtable)),
                           (155, Iterator + 0x138, BitConverter.GetBytes(selected))]);

        Dictionary<ulong, string> classes = new()
        {
            [Switch] = "TestValueSwitch",
            [First] = "TestOperand",
            [Third] = "TestOperand"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetStaticClass = a => a == StaticValue ? "TestNull" : null,
                                   Constructions = [Construct(Iterator, "TestSwitchScan", 140),
                                                    Construct(Switch, "TestValueSwitch", 142),
                                                    Construct(First, "TestOperand", 143),
                                                    Construct(Third, "TestOperand", 144)]
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. SwitchRules]));
    }

    private static TraceTree BuildInnerSwitch(bool isEmbed, bool isNest)
    {
        const ulong Switch = Value;

        const ulong Values = Inputs;

        const ulong First = Rowset;

        const ulong Inner = Executor;

        var store = Build([Block(Iterator, 0x200, 140),
                           Block(Switch, 0x20, 140),
                           Block(Values, 0x10, 140),
                           Block(First, 0x20, 140),
                           Block(Inner, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Switch)),
                           (150, Switch + 0x08, BitConverter.GetBytes(Values)),
                           (150, Switch + 0x10, BitConverter.GetBytes(Iterator + 0x138)),
                           (150, Values, BitConverter.GetBytes(First)),
                           (150, Values + 0x08, BitConverter.GetBytes(Inner)),
                           (150, First, BitConverter.GetBytes(PrimaryVtable)),
                           (150, Inner + 0x10, BitConverter.GetBytes(Iterator + 0x138)),
                           (155, Iterator + 0x138, BitConverter.GetBytes(1))]);

        Dictionary<ulong, string> classes = new()
        {
            [Switch] = "TestValueSwitch",
            [First] = "TestOperand",
            [Inner] = "TestValueSwitch"
        };

        string[] rules = [.. SwitchRules.Select(r => isEmbed ? r : r.Replace("|On,Embed", "|On", StringComparison.Ordinal)),
                          .. isNest ? ["Nest|TestValueSwitch"] : Array.Empty<string>()];

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestSwitchScan", 140),
                                                    Construct(Switch, "TestValueSwitch", 142),
                                                    Construct(First, "TestOperand", 143),
                                                    Construct(Inner, "TestValueSwitch", 144)]
                               },
                               Compile,
                               GetRunStages(),
                               definition: Rules([.. RunStageRules, .. rules]));
    }

    [Fact]
    public void An_Object_An_Embed_Line_Leads_To_Shows_Its_Fields_As_Rows_Inside_Its_Owner()
    {
        const ulong Owner = Value;

        const ulong Embedded = Inputs;

        var store = Build([Block(Iterator, 0x200, 140), Block(Owner, 0x20, 140), Block(Embedded, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x08, BitConverter.GetBytes(Embedded)),
                           (150, Embedded + 0x08, BitConverter.GetBytes(7))]);

        Dictionary<ulong, string> classes = new() { [Owner] = "TestEmbedOwner", [Embedded] = "TestEmbedObject" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestEmbedScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules("Field|TestEmbedOwner|Test Key|Embed"));

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestEmbedObject"] = new HashSet<string> { "Test Count" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = tree.GetSnapshot(At(160), 1, fields);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestEmbedOwner");

        var embedded = snapshot.Nodes.Single(n => n.Name == "TestEmbedObject");

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, true, owner.Key, "Test Key", "7", 0),
                     (embedded.Type,
                      embedded.IsNested,
                      embedded.Parent,
                      embedded.Field,
                      embedded.Properties.SingleOrDefault(p => p.Name == "Test Count")?.Value,
                      embedded.Cells.Count));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Object_Inside_Its_Owner_Is_A_Member_Row_Until_An_Embed_Line_Draws_It_There(bool isEmbedded)
    {
        const ulong Owner = Value;

        var store = Build([Block(Iterator, 0x200, 140), Block(Owner, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x10, BitConverter.GetBytes(7))]);

        Dictionary<ulong, string> classes = new() { [Owner] = "TestMemberOwner" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestMemberScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: isEmbedded ? Rules("Field|TestMemberOwner|Test Member|Embed") : Rules());

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestMemberOwner"] = new HashSet<string> { "Test Member" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = tree.GetSnapshot(At(160), 1, fields).Nodes;

        var owner = nodes.Single(n => n.Name == "TestMemberOwner");

        Assert.Equal((isEmbedded ? null : (bool?)true, isEmbedded),
                     (owner.Properties.SingleOrDefault(p => p.Name == "Test Member")?.IsMember,
                      nodes.Any(n => n.Name == "TestMemberObject" && n.Parent == owner.Key && n.Field == "Test Member")));
    }

    [Fact]
    public void A_Field_Turned_On_Or_Off_On_One_Object_Leaves_Other_Objects_Of_Its_Class_As_They_Were()
    {
        const ulong Owner = 0x1F4_0003_8000;

        const ulong First = 0x1F4_0003_A000;

        const ulong Second = 0x1F4_0003_C000;

        const ulong FirstLeaf = 0x1F4_0003_E000;

        const ulong SecondLeaf = 0x1F4_0004_0000;

        var store = Build([Block(Iterator, 0x200, 140),
                           Block(Owner, 0x20, 140),
                           Block(First, 0x20, 140),
                           Block(Second, 0x20, 140),
                           Block(FirstLeaf, 0x20, 140),
                           Block(SecondLeaf, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x08, BitConverter.GetBytes(First)),
                           (150, Owner + 0x10, BitConverter.GetBytes(Second)),
                           (150, First + 0x08, BitConverter.GetBytes(7)),
                           (150, First + 0x10, BitConverter.GetBytes(FirstLeaf)),
                           (150, Second + 0x08, BitConverter.GetBytes(9)),
                           (150, Second + 0x10, BitConverter.GetBytes(SecondLeaf)),
                           (150, FirstLeaf + 0x08, BitConverter.GetBytes(1)),
                           (150, SecondLeaf + 0x08, BitConverter.GetBytes(2))]);

        Dictionary<ulong, string> classes = new()
        {
            [Owner] = "TestPathOwner",
            [First] = "TestPathObject",
            [Second] = "TestPathObject",
            [FirstLeaf] = "TestPathLeaf",
            [SecondLeaf] = "TestPathLeaf"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestPathScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules());

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>(),
                                         new Dictionary<string, IReadOnlySet<string>>(),
                                         new Dictionary<string, IReadOnlySet<string>>
                                         {
                                             ["TestPathScan > Test Owner > First"] = new HashSet<string> { "Test Count" }
                                         },
                                         new Dictionary<string, IReadOnlySet<string>>
                                         {
                                             ["TestPathScan > Test Owner > Second"] = new HashSet<string> { "Test Target" }
                                         });

        var snapshot = tree.GetSnapshot(At(160), 1, fields);

        var first = snapshot.Nodes.Single(n => n.Address == First);

        var second = snapshot.Nodes.Single(n => n.Address == Second);

        Assert.Equal(("7", false, true, false),
                     (first.Properties.SingleOrDefault(p => p.Name == "Test Count")?.Value,
                      second.Properties.Exists(p => p.Name == "Test Count"),
                      snapshot.Nodes.Any(n => n.Address == FirstLeaf),
                      snapshot.Nodes.Any(n => n.Address == SecondLeaf)));
    }

    [Fact]
    public void A_Pointer_Into_An_Object_Leads_To_The_Object()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(Executor, 0x58, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xE8, BitConverter.GetBytes(Executor)),
                           (150, Executor + GetOffset("CEsExec", "Current Instruction"), [1])]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [Executor] = "CEsExec" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestRowsetScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules());

        var snapshot = tree.GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        Assert.Equal((Rowset, "Rowset", rowset.Key, "Predicate"), (rowset.Address, rowset.Field, executor.Parent, executor.Field));
    }

    [Fact]
    public void A_Lock_Is_Drawn_Inside_Its_Lock_Owner_With_Its_Values()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Owner = 0x1F4_0003_A000;

        const ulong Lock = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Owner, 0x40, 140),
                           Block(Lock, 0x80, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0xA8, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x18, BitConverter.GetBytes(Lock)),
                           (150, Lock + 0x5A, [5]),
                           (150, Lock + 0x76, [7])]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Owner] = "TestLockOwner",
            [Lock] = "TestLock"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var snapshot = tree.GetSnapshot(At(160), 2);

        var owner = snapshot.Nodes.Single(n => n.Name == "TestLockOwner");

        var node = snapshot.Nodes.Single(n => n.Name == "TestLock");

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, true, owner.Key, "Lock", "X", "Key"),
                     (node.Type,
                      node.IsNested,
                      node.Parent,
                      node.Field,
                      node.Properties.Single(p => p.Name == "Granted Mode").Value,
                      node.Properties.Single(p => p.Name == "Resource Type").Value));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_Field_Leading_To_An_Object_Whose_Fields_Hold_No_Value_During_The_Run_Starts_Off(bool isModeSet, bool isOff)
    {
        var nodes = BuildLockOwner(isModeSet).GetSnapshot(At(160), 2).Nodes;

        var fragment = nodes.Single(n => n.Name == "TestFragment" && n.Field == "Primary");

        Assert.Equal((isOff, !isOff), (fragment.UnusedFields.Contains("Row Lock Owner"), nodes.Exists(n => n.Name == "TestLockOwner")));
    }

    [Theory]
    [InlineData("", "", false)]
    [InlineData("TestFragment", "Row Lock Owner", true)]
    [InlineData("TestLockOwner", "Lock", true)]
    public void A_Field_Turned_On_Keeps_An_Object_That_Holds_No_Value_During_The_Run(string className, string field, bool isVisible)
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>> { [className] = new HashSet<string> { field } },
                                         new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildLockOwner(isModeSet: false).GetSnapshot(At(160), 2, fields).Nodes;

        Assert.Equal(isVisible, nodes.Exists(n => n.Name == "TestLockOwner"));
    }

    [Theory]
    [InlineData("Show Class|TestLockOwner", true)]
    [InlineData("Show Class|TestPageHandle", false)]
    [InlineData("Show|TestFragment|Row Lock Owner", true)]
    [InlineData("Show|TestHeapRow|Row Lock Owner", false)]
    public void A_Template_Turns_On_The_Fields_Its_Rules_Match(string rule, bool isVisible)
    {
        var nodes = BuildLockOwner(isModeSet: false).GetSnapshot(At(160), 2, GetTemplateFields(rule)).Nodes;

        Assert.Equal(isVisible, nodes.Exists(n => n.Name == "TestLockOwner"));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("Show Class|TestLockOwner", true)]
    public void A_Template_That_Shows_A_Class_Turns_On_An_Optional_Field_Leading_To_It(string rule, bool isVisible)
    {
        var nodes = BuildLockOwner(true, "Field|TestFragment|Row Lock Owner|Optional").GetSnapshot(At(160), 2, GetTemplateFields(rule))
                                                                                     .Nodes;

        Assert.Equal(isVisible, nodes.Exists(n => n.Name == "TestLockOwner"));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("Expand|TestLockOwner", false)]
    [InlineData("Expand|TestLock", true)]
    public void A_Template_Expands_The_Rows_Leading_To_A_Class_It_Expands(string rule, bool isCollapsed)
    {
        var owner = BuildLockOwner(isModeSet: true).GetSnapshot(At(160), 2, GetTemplateFields(rule))
                                                   .Nodes.Single(n => n.Name == "TestLockOwner");

        Assert.Equal(isCollapsed, owner.IsCollapsed);
    }

    [Theory]
    [InlineData("", "TestFragment", TraceTreeNodeType.EmbeddedObject)]
    [InlineData("No Embed|TestFrag*", "TestFragment", TraceTreeNodeType.LinkedObject)]
    [InlineData("No Embed|TestPageHandle", "TestFragment", TraceTreeNodeType.EmbeddedObject)]
    [InlineData("", "TestLockOwner", TraceTreeNodeType.EmbeddedObject)]
    [InlineData("No Embed|TestLock*", "TestLockOwner", TraceTreeNodeType.LinkedObject)]
    public void A_Template_No_Embed_Rule_Draws_Objects_Of_Matching_Classes_As_Boxes_Of_Their_Own(string rule,
                                                                                                string name,
                                                                                                TraceTreeNodeType expected)
    {
        var nodes = BuildLockOwner(true, "Embed|TestLockOwner").GetSnapshot(At(160), 2, GetTemplateFields(rule)).Nodes;

        Assert.Equal([expected], nodes.Where(n => n.Name == name).Select(n => n.Type).Distinct());
    }

    [Fact]
    public void A_Field_Turned_Off_On_One_Object_Stays_Off_When_A_Template_Turns_It_On_For_Its_Class()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>(),
                                         new Dictionary<string, IReadOnlySet<string>>(),
                                         objectHidden: new Dictionary<string, IReadOnlySet<string>>
                                         {
                                             ["Off"] = new HashSet<string> { "Row Lock Owner" }
                                         },
                                         templates: GetTemplateLayer("Show Class|TestLockOwner")).Bind(BuildLockOwner(isModeSet: false));

        Assert.Equal((false, true, true),
                     (fields.IsShown("Off", "TestFragment", "Row Lock Owner"),
                      fields.IsShown("On", "TestFragment", "Row Lock Owner"),
                      fields.IsShown("On", "TestFragment", "Page Lock Owner")));
    }

    private static TraceTreeFields GetTemplateFields(params string[] rules)
        => new(new Dictionary<string, IReadOnlySet<string>>(),
               new Dictionary<string, IReadOnlySet<string>>(),
               templates: GetTemplateLayer(rules));

    private static TraceTreeTemplateLayer GetTemplateLayer(params string[] rules)
        => new([.. rules.Where(r => r.Length > 0).Select(r => TraceTreeTemplateFile.ReadRule(r)!)]);

    private static TraceTree BuildLockOwner(bool isModeSet, params string[] rules)
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Owner = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0x308, 140), Block(Rowset, 0x110, 140), Block(HeapRow, 0x658, 140), Block(Owner, 0x40, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xC8, BitConverter.GetBytes(RowsetHoBtId)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x58, BitConverter.GetBytes(PageBuffer)),
                           (150, HeapRow + 0xA8, BitConverter.GetBytes(Owner)),
                           .. isModeSet ? [(150UL, Owner + 0x36, new byte[] { 0 })] : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Owner] = "TestLockOwner"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               GetRunStages(),
                               definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules, .. rules]));
    }

    [Fact]
    public void A_Page_Handle_Is_Drawn_Inside_Its_Heap_Fragment_With_The_Latch_State_Of_Its_Buffer_On_The_Right()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong Buffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(Buffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(Buffer)),
                           (150, Buffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Handle] = "TestPageHandle",
            [Buffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var snapshot = tree.GetSnapshot(At(160), 2);

        var fragment = snapshot.Nodes.Single(n => n.Name == "TestFragment" && n.Address == HeapRow + 0x30);

        var handle = snapshot.Nodes.Single(n => n.Name == "TestPageHandle");

        var buffer = snapshot.Nodes.Single(n => n.Name == "TestBuffer");

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, true, fragment.Key, "Page Handle", handle.Key, "Buffer", true, true),
                     (handle.Type,
                      handle.IsNested,
                      handle.Parent,
                      handle.Field,
                      buffer.Parent,
                      buffer.Field,
                      buffer.Properties.Exists(p => p.Name == "Latch State"),
                      buffer.IsRight));
    }

    [Fact]
    public void An_Object_Is_Its_Declared_Class_Only_When_Its_Class_Is_The_One_Its_Field_Declares()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong Buffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(Buffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(Buffer)),
                           (150, Buffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Handle] = "TestPageHandle",
            [Buffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        Assert.Equal((false, true, true),
                     (nodes.Single(n => n.Name == "TestHeapRow").IsDeclaredClass,
                      nodes.Single(n => n.Name == "TestPageHandle").IsDeclaredClass,
                      nodes.Single(n => n.Name == "TestBuffer").IsDeclaredClass));
    }

    [Fact]
    public void A_Page_Handle_Shows_Its_Pages_With_Their_Page_Addresses()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x88, [0x22, 0x0B, 0, 0, 1, 0]),
                           (150, Handle + 0x90, [0x24, 0x4A, 0, 0, 1, 0])]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Handle] = "TestPageHandle"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. FetchRules, .. HeapRules]));

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestPageHandle"] = new HashSet<string> { "IAM Page", "Page" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var handle = tree.GetSnapshot(At(160), 1, fields).Nodes.Single(n => n.Name == "TestPageHandle");

        var pages = handle.Properties.Where(p => p.Name is "Page" or "IAM Page").Select(p => (p.Name, p.Value, p.Page)).ToList();

        Assert.Equal([("IAM Page", "1:2850", new PageAddress(1, 2850)), ("Page", "1:18980", new PageAddress(1, 18980))],
                     pages.OrderBy(p => p.Name).ToList());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(170UL, false)]
    public void A_Page_Starts_Off_When_It_Is_Not_Set_At_Any_Point_Of_The_Run(ulong? setAt, bool isOff)
    {
        var buffer = BuildPageBuffer(setAt).GetSnapshot(At(160), 2).Nodes.Single(n => n.Name == "TestBuffer");

        Assert.Equal((isOff, !isOff), (buffer.UnusedFields.Contains("Page"), buffer.Properties.Exists(p => p.Name == "Page")));
    }

    [Fact]
    public void A_Page_Field_Has_The_Page_Value_Type_Before_And_After_It_Is_Set()
    {
        var tree = BuildPageBuffer(170);

        TraceTreeProperty GetPage(ulong at)
            => tree.GetSnapshot(At(at), 2).Nodes.Single(n => n.Name == "TestBuffer").Properties.Single(p => p.Name == "Page");

        var (unset, set) = (GetPage(160), GetPage(180));

        Assert.Equal((TraceTreeValueType.Page, "1:18980", TraceTreeValueType.Page), (unset.ValueType, set.Value, set.ValueType));
    }

    [Fact]
    public void A_Selected_Pointer_That_Is_Empty_Still_Has_Its_Row()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(0UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Handle] = "TestPageHandle"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. FetchRules, .. HeapRules]));

        var handle = tree.GetSnapshot(At(160), 1).Nodes.Single(n => n.Name == "TestPageHandle");

        Assert.Equal(("Buffer", false), (string.Join(",", handle.EmptyFields), handle.Properties.Exists(p => p.Name == "Buffer")));
    }

    [Fact]
    public void An_Object_Reached_Through_A_Field_Keeps_Its_Key_When_The_Field_Points_At_Another_Object()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong First = 0x1F4_0003_C000;

        const ulong Second = 0x1F4_0003_E000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(First, 0xC0, 140),
                           Block(Second, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(First)),
                           (150, First + 0xA8, BitConverter.GetBytes(0x10UL)),
                           (150, Second + 0xA8, BitConverter.GetBytes(0x10UL)),
                           (170, Handle + 0x18, BitConverter.GetBytes(Second))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Handle] = "TestPageHandle",
            [First] = "TestBuffer",
            [Second] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. FetchRules, .. HeapRules]));

        var before = tree.GetSnapshot(At(160), 1).Nodes.Single(n => n.Name == "TestBuffer");

        var after = tree.GetSnapshot(At(180), 1).Nodes.Single(n => n.Name == "TestBuffer");

        Assert.Equal((First, Second, before.Key), (before.Address, after.Address, after.Key));
    }

    [Theory]
    [InlineData(1, "Active Row Scanner")]
    [InlineData(2, null)]
    public void The_Row_Scanner_Is_Drawn_Inside_Its_Heap_Session_And_The_Active_Row_Scanner_Links_To_It_Until_The_Run(int root,
                                                                                                                    string? activeLink)
    {
        const ulong Session = 0x1F4_0003_8000;

        const ulong Scanner = 0x1F4_0003_A000;

        const ulong RowScanner = Session + 0x330;

        const ulong IamBuffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Session, 0xB90, 140),
                           Block(Scanner, 0x2A0, 140),
                           Block(IamBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA78, BitConverter.GetBytes(RowScanner)),
                           (150, RowScanner + 0x28, BitConverter.GetBytes(Scanner)),
                           (150, Scanner, BitConverter.GetBytes(0x10UL)),
                           (150, Scanner + 0xE0, BitConverter.GetBytes(IamBuffer)),
                           (150, IamBuffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Session] = "TestHeapSession",
            [RowScanner] = "TestHeapRowScanner",
            [Scanner] = "TestPageScanner",
            [IamBuffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var snapshot = tree.GetSnapshot(At(160), root);

        var session = snapshot.Nodes.Single(n => n.Name == "TestHeapSession");

        var rowScanner = snapshot.Nodes.Single(n => n.Name == "TestHeapRowScanner");

        var scanner = snapshot.Nodes.Single(n => n.Name == "TestPageScanner");

        Assert.Equal((TraceTreeNodeType.EmbeddedObject,
                      true,
                      session.Key,
                      "Row Scanner",
                      activeLink,
                      rowScanner.Key,
                      "Page Scanner"),
                     (rowScanner.Type,
                      rowScanner.IsNested,
                      rowScanner.Parent,
                      rowScanner.Field,
                      session.LinkFields.GetValueOrDefault(rowScanner.Key),
                      scanner.Parent,
                      scanner.Field));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Page_Scanner_Is_Drawn_Inside_Its_Row_Scanner_With_Its_IAM_Page_Buffer_Inside_It(int root)
    {
        const ulong Session = 0x1F4_0003_8000;

        const ulong Scanner = 0x1F4_0003_A000;

        const ulong RowScanner = Session + 0x330;

        const ulong IamBuffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Session, 0xB90, 140),
                           Block(Scanner, 0x2A0, 140),
                           Block(IamBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA78, BitConverter.GetBytes(RowScanner)),
                           (150, RowScanner + 0x28, BitConverter.GetBytes(Scanner)),
                           (150, Scanner, BitConverter.GetBytes(0x10UL)),
                           (150, Scanner + 0xE0, BitConverter.GetBytes(IamBuffer)),
                           (150, IamBuffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Session] = "TestHeapSession",
            [RowScanner] = "TestHeapRowScanner",
            [Scanner] = "TestPageScanner",
            [IamBuffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var snapshot = tree.GetSnapshot(At(160), root);

        var rowScanner = snapshot.Nodes.Single(n => n.Name == "TestHeapRowScanner");

        var scanner = snapshot.Nodes.Single(n => n.Name == "TestPageScanner");

        var buffer = snapshot.Nodes.Single(n => n.Address == IamBuffer);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject,
                      true,
                      rowScanner.Key,
                      TraceTreeNodeType.EmbeddedObject,
                      true,
                      scanner.Key,
                      "IAM Page"),
                     (scanner.Type, scanner.IsNested, scanner.Parent, buffer.Type, buffer.IsNested, buffer.Parent, buffer.Field));
    }

    [Fact]
    public void A_Heap_Row_Is_Drawn_Inside_Its_Session_With_The_Current_Row_Turned_On_Linking_To_It_And_The_Rowset_Row_Off()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestHeapSession"] = new HashSet<string> { "Current Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true).GetSnapshot(At(160), 1, fields);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var session = snapshot.Nodes.Single(n => n.Name == "TestHeapSession");

        var row = snapshot.Nodes.Single(n => n.Name == "TestHeapRow");

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, session.Key, "Heap Row", "Current Row", false, true, false),
                     (row.Type,
                      row.Parent,
                      row.Field,
                      session.LinkFields.GetValueOrDefault(row.Key),
                      rowset.LinkFields.ContainsKey(row.Key),
                      rowset.UnusedFields.Contains("Row"),
                      rowset.Properties.Any(p => p.Name == "Row")));
    }

    [Fact]
    public void A_Rowset_Row_Turned_On_Links_To_The_Heap_Row_Its_Session_Set()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestRowset"] = new HashSet<string> { "Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true).GetSnapshot(At(160), 1, fields);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var session = snapshot.Nodes.Single(n => n.Name == "TestHeapSession");

        var row = snapshot.Nodes.Single(n => n.Name == "TestHeapRow");

        Assert.Equal((session.Key, "Heap Row", "Row", false),
                     (row.Parent, row.Field, rowset.LinkFields.GetValueOrDefault(row.Key), rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Rowset_Row_Links_To_The_Heap_Row_Inside_Its_Session_Before_The_Session_Sets_Its_Current_Row()
    {
        var snapshot = BuildHeapRowCopies(isCurrentRowSet: false).GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var session = snapshot.Nodes.Single(n => n.Name == "TestHeapSession");

        var row = snapshot.Nodes.Single(n => n.Name == "TestHeapRow");

        Assert.Equal((session.Key, "Heap Row", "Row", false),
                     (row.Parent, row.Field, rowset.LinkFields.GetValueOrDefault(row.Key), rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Heap_Row_Only_The_Rowset_Reaches_Hangs_From_The_Rowset_Row()
    {
        const ulong HeapRow = 0x1F4_0003_A000;

        var snapshot = BuildHeapRowCopies(isCurrentRowSet: false, HeapRow).GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var row = snapshot.Nodes.Single(n => n.Name == "TestHeapRow" && n.Address == HeapRow);

        Assert.Equal((rowset.Key, "Row", false), (row.Parent, row.Field, rowset.UnusedFields.Contains("Row")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Rowset_Takes_Its_Values_From_The_Heap_Row_Its_Row_Field_Points_At(bool isInSession)
    {
        var tree = isInSession
            ? BuildHeapRowCopies(isCurrentRowSet: true, isRun: true)
            : BuildHeapRowCopies(isCurrentRowSet: false, 0x1F4_0003_A000, isRun: true);

        var snapshot = tree.GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var fragment = snapshot.Nodes.Single(n => n.Name == "TestFragment" && n.Value == "(1:100:3)");

        var row = snapshot.Nodes.Single(n => n.Key == fragment.Parent);

        Assert.Equal(("TestHeapRow", "Primary", true, isInSession, true),
                     (row.Name,
                      fragment.Field,
                      row.Sources.Contains(fragment.Key),
                      rowset.UnusedFields.Contains("Row"),
                      rowset.Sources.Contains(row.Key)));
    }

    [Fact]
    public void The_Record_Of_A_Heap_Row_Is_Shown_As_A_Row_Identifier()
    {
        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true, isRun: true).GetSnapshot(At(160), 2);

        var fragment = snapshot.Nodes.Single(n => n.Name == "TestFragment" && n.Value == "(1:100:3)");

        Assert.True(fragment.Properties.Single(p => p.Name == "Record").IsId);
    }

    [Fact]
    public void A_Heap_Row_Keeps_Its_Record_Row_Once_It_Lets_The_Record_Go()
    {
        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true, isRun: true, recordAt: 165, releasedAt: 170).GetSnapshot(At(180), 2);

        var fragment = snapshot.Nodes.Single(n => n.Name == "TestFragment" && n.Field == "Primary");

        Assert.Equal(string.Empty, fragment.Properties.Single(p => p.Name == "Record").Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Buffer_The_Run_Lets_Go_Stays_Drawn_Idle_With_Blank_Values(bool isCleared)
    {
        const ulong Session = 0x1F4_0003_8000;

        const ulong Scanner = 0x1F4_0003_A000;

        const ulong RowScanner = Session + 0x330;

        const ulong IamBuffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Session, 0xB90, 140),
                           Block(Scanner, 0x2A0, 140),
                           Block(IamBuffer, 0xC0, 140, isCleared ? null : 170)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA78, BitConverter.GetBytes(RowScanner)),
                           (150, RowScanner + 0x28, BitConverter.GetBytes(Scanner)),
                           (150, Scanner, BitConverter.GetBytes(0x10UL)),
                           (150, Scanner + 0xE0, BitConverter.GetBytes(IamBuffer)),
                           (150, IamBuffer + 0xA8, BitConverter.GetBytes(0x10UL)),
                           .. isCleared ? [(170UL, Scanner + 0xE0, BitConverter.GetBytes(0UL))] : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Session] = "TestHeapSession",
            [RowScanner] = "TestHeapRowScanner",
            [Scanner] = "TestPageScanner",
            [IamBuffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var buffer = tree.GetSnapshot(At(180), 2).Nodes.Single(n => n.Address == IamBuffer);

        Assert.Equal((buffer.Key, "Latch State="),
                     (buffer.IdleRoot, string.Join(",", buffer.Properties.Select(p => $"{p.Name}={p.Value}"))));
    }

    [Fact]
    public void Before_The_Run_The_Snapshot_Keeps_The_Run_Structure_With_Objects_Not_Yet_Created_Idle_And_Blank()
    {
        const ulong Session = 0x1F4_0003_8000;

        const ulong Scanner = 0x1F4_0003_A000;

        const ulong RowScanner = Session + 0x330;

        const ulong IamBuffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 125),
                           Block(Rowset, 0x110, 140),
                           Block(Session, 0xB90, 140),
                           Block(Scanner, 0x2A0, 140),
                           Block(IamBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA78, BitConverter.GetBytes(RowScanner)),
                           (150, RowScanner + 0x28, BitConverter.GetBytes(Scanner)),
                           (150, Scanner, BitConverter.GetBytes(0x10UL)),
                           (150, Scanner + 0xE0, BitConverter.GetBytes(IamBuffer)),
                           (150, IamBuffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Session] = "TestHeapSession",
            [RowScanner] = "TestHeapRowScanner",
            [Scanner] = "TestPageScanner",
            [IamBuffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 125)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var start = tree.GetSnapshot(At(160), 2).Nodes;

        var before = tree.GetSnapshot(At(130), 2).Nodes;

        string GetKeys(List<TraceTreeSnapshotNode> nodes) => string.Join(",", nodes.Select(n => n.Key).Order());

        string GetProperties(List<TraceTreeSnapshotNode> nodes)
            => string.Join(",", nodes.Single(n => n.Address == IamBuffer).Properties.Select(p => $"{p.Name}={p.Value}"));

        Assert.Equal((GetKeys(start), (long?)null, true, "Latch State=", false),
                     (GetKeys(before),
                      before.Single(n => n.Address == Iterator).IdleRoot,
                      before.Single(n => n.Address == IamBuffer).IdleRoot is not null,
                      GetProperties(before),
                      GetProperties(start) == GetProperties(before)));
    }

    [Fact]
    public void A_Heap_Session_Only_Holds_The_Heap_Row_The_Rowset_Fills_From()
    {
        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true, isRun: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var session = snapshot.Nodes.Single(n => n.Name == "TestHeapSession");

        var row = snapshot.Nodes.Single(n => n.Name == "TestHeapRow");

        Assert.Equal((false, false, true), (rowset.IsHoldingOnly, row.IsHoldingOnly, session.IsHoldingOnly));
    }

    [Theory]
    [InlineData(false, 150, true)]
    [InlineData(true, 150, false)]
    [InlineData(false, 162, true)]
    [InlineData(true, 162, false)]
    public void A_Predicate_Result_Is_Off_Unless_An_Evaluation_Sets_It_During_The_Run(bool isEvaluated,
                                                                                       ulong sessionLinkedAt,
                                                                                       bool isUnused)
    {
        var tree = BuildHeapRowCopies(isCurrentRowSet: true,
                                      isRun: true,
                                      isPredicateEvaluated: isEvaluated,
                                      sessionLinkedAt: sessionLinkedAt);

        var sessions = new[] { At(160), At(170) }.Select(a => tree.GetSnapshot(a, 2).Nodes.Single(n => n.Name == "TestHeapSession"))
                                                 .ToList();

        Assert.All(sessions,
                   s => Assert.Equal((isUnused, !isUnused),
                                     (s.UnusedFields.Contains("Predicate Result"), s.Properties.Any(p => p.Name == "Predicate Result"))));
    }

    private static TraceTree BuildHeapRowCopies(bool isCurrentRowSet,
                                                ulong? heapRowBlock = null,
                                                bool isRun = false,
                                                bool isPredicateEvaluated = false,
                                                ulong sessionLinkedAt = 150,
                                                ulong recordAt = 150,
                                                ulong? releasedAt = null)
    {
        const ulong Session = 0x1F4_0003_8000;

        const ulong PageBuffer = 0x1F4_0003_C000;

        const byte NullStatus = 3;

        const byte BitType = 0x68;

        const ulong PredicateResult = Session + 0xB28;

        var heapRow = heapRowBlock ?? Session + 0x368;

        var blocks = new List<MemoryBlock> { Block(Iterator, 0x308, 140), Block(Rowset, 0x110, 140), Block(Session, 0xB90, 140) };

        if (heapRowBlock is { } block)
        {
            blocks.Add(Block(block, 0x658, 140));
        }

        if (isRun)
        {
            blocks.AddRange([Block(RowBuffer, 2 * VariantSize, 140), Block(Bindings, 0x110, 140), Block(Columns, BindingSize, 140)]);
        }

        var store = Build([.. blocks],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (sessionLinkedAt, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA88, BitConverter.GetBytes(isCurrentRowSet ? heapRow : 0UL)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(heapRow)),
                           (150, heapRow + 0x70, BitConverter.GetBytes(5UL)),
                           .. isRun
                               ? [.. GetFetchWrites(),
                                  (150UL, heapRow + 0x50, BitConverter.GetBytes(3)),
                                  (recordAt, heapRow + 0x58, BitConverter.GetBytes(PageBuffer)),
                                  (150UL, PredicateResult, GetVariant(0, 0, NullStatus))]
                               : Array.Empty<(ulong, ulong, byte[])>(),
                           .. isPredicateEvaluated
                               ? [(165UL, PredicateResult, GetVariant(BitType, 1))]
                               : Array.Empty<(ulong, ulong, byte[])>(),
                           .. releasedAt is { } released
                               ? [(released, heapRow + 0x58, BitConverter.GetBytes(0UL))]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Session] = "TestHeapSession",
            [heapRow] = "TestHeapRow"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetBufferRecordText = (a, slot, _) => a == PageBuffer && slot == 3 ? "(1:100:3)" : null,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                   Fills = isRun ? [(Rowset + 0xB8, RowBuffer + VariantSize, At(155), null)] : []
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. ScanRules, .. FetchRules, .. HeapRules]));
    }

    [Theory]
    [InlineData(1, "Active Row Scanner")]
    [InlineData(2, null)]
    public void An_Index_Row_Scanner_Hangs_From_Its_Session_With_Its_Row_Inside_And_The_Other_Fields_Link_To_Them(int root,
                                                                                                                 string? activeLink)
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestIndexSession"] = new HashSet<string> { "Current Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), root, fields);

        var session = snapshot.Nodes.Single(n => n.Name == "TestIndexSession");

        var scanner = snapshot.Nodes.Single(n => n.Name == "TestIndexRowScanner");

        var row = snapshot.Nodes.Single(n => n.Name == "TestIndexRow" && n.Address == RowScanner + 0xB0);

        Assert.Equal((session.Key,
                      "Row Scanner",
                      activeLink,
                      TraceTreeNodeType.EmbeddedObject,
                      scanner.Key,
                      "Row",
                      "Current Row"),
                     (scanner.Parent,
                      scanner.Field,
                      session.LinkFields.GetValueOrDefault(scanner.Key),
                      row.Type,
                      row.Parent,
                      row.Field,
                      session.LinkFields.GetValueOrDefault(row.Key)));
    }

    [Fact]
    public void An_Index_Lookup_Row_Hangs_From_Its_Session_And_The_Rowset_Row_Starts_Off()
    {
        var snapshot = BuildIndexSession().GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var session = snapshot.Nodes.Single(n => n.Name == "TestIndexSession");

        var row = snapshot.Nodes.Single(n => n.Name == "TestIndexRow" && n.Address == Table);

        Assert.Equal((session.Key, "Row", false, true),
                     (row.Parent, row.Field, rowset.LinkFields.ContainsKey(row.Key), rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Rowset_Takes_Its_Values_From_The_Row_Inside_Its_Row_Scanner_With_Its_Row_Field_Off()
    {
        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var row = snapshot.Nodes.Single(n => n.Name == "TestIndexRow" && n.Address == RowScanner + 0xB0);

        Assert.Equal(("(1:100:3)", true, true), (row.Value, rowset.UnusedFields.Contains("Row"), rowset.Sources.Contains(row.Key)));
    }

    [Fact]
    public void An_Index_Session_And_Row_Scanner_Only_Hold_The_Row_The_Rowset_Fills_From()
    {
        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var session = snapshot.Nodes.Single(n => n.Name == "TestIndexSession");

        var scanner = snapshot.Nodes.Single(n => n.Name == "TestIndexRowScanner");

        Assert.Equal((false, true, true), (rowset.IsHoldingOnly, session.IsHoldingOnly, scanner.IsHoldingOnly));
    }

    [Fact]
    public void A_Row_Scanner_Whose_Row_Holds_No_Record_During_The_Run_Starts_Off()
    {
        var nodes = BuildIndexSession().GetSnapshot(At(160), 2).Nodes;

        var session = nodes.Single(n => n.Name == "TestIndexSession");

        Assert.Equal((true, false), (session.UnusedFields.Contains("Row Scanner"), nodes.Exists(n => n.Name == "TestIndexRowScanner")));
    }

    [Fact]
    public void A_Copy_From_The_Row_Inside_A_Row_Scanner_Comes_From_That_Row()
    {
        var row = RowScanner + 0xB0;

        var snapshot = BuildIndexSession(isScannerRowFetched: true, fillSource: row).GetSnapshot(At(160), 2);

        var scanner = snapshot.Nodes.Single(n => n.Name == "TestIndexRowScanner");

        var source = snapshot.Nodes.Single(n => n.Name == "TestIndexRow" && n.Address == row);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        Assert.Equal((true, false), (buffer.Sources.Contains(source.Key), buffer.Sources.Contains(scanner.Key)));
    }

    [Fact]
    public void An_Index_Session_Does_Not_Take_The_Row_From_Its_Row_Scanner()
    {
        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), 2);

        var session = snapshot.Nodes.Single(n => n.Name == "TestIndexSession");

        var scanner = snapshot.Nodes.Single(n => n.Name == "TestIndexRowScanner");

        Assert.DoesNotContain(scanner.Key, session.Sources);
    }

    [Theory]
    [InlineData(165)]
    [InlineData(175)]
    [InlineData(185)]
    public void A_Rowset_Row_Set_Only_While_The_Scanner_Is_On_A_Row_Starts_Off_With_No_Empty_Copy_Of_The_Scanner_Row(ulong at)
    {
        var snapshot = BuildIndexSession(isScannerRowFetched: true, rowSetAt: 170, rowClearedAt: 180).GetSnapshot(At(at), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        Assert.Equal((true, false),
                     (rowset.UnusedFields.Contains("Row"), snapshot.Nodes.Exists(n => n.Parent == rowset.Key && n.Field == "Row")));
    }

    [Theory]
    [InlineData(160)]
    [InlineData(175)]
    public void A_Rowset_Row_Turned_On_Holds_The_Lookup_Row_It_Set_While_The_Session_Has_It_And_While_It_Is_In_Use(ulong at)
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestRowset"] = new HashSet<string> { "Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildIndexSession(lookupRowTakenAt: 170, rules: RowsetRowOriginRules).GetSnapshot(At(at), 2, fields);

        var rowset = snapshot.Nodes.Single(n => n.Name == "TestRowset");

        var row = snapshot.Nodes.Single(n => n.Name == "TestIndexRow" && n.Address == Table);

        Assert.Equal((rowset.Key, "Row", "(1:100:3)", false),
                     (row.Parent, row.Field, row.Value, rowset.Properties.Exists(p => p.Name == "Row")));
    }

    [Fact]
    public void A_Lookup_Row_Stays_In_Its_Session_While_The_Rowset_Row_That_Set_It_Is_Off()
    {
        var snapshot = BuildIndexSession(lookupRowTakenAt: 170, rules: RowsetRowOriginRules).GetSnapshot(At(160), 2);

        var session = snapshot.Nodes.Single(n => n.Name == "TestIndexSession");

        var row = snapshot.Nodes.Single(n => n.Name == "TestIndexRow" && n.Address == Table);

        Assert.Equal((session.Key, "Row", TraceTreeNodeType.EmbeddedObject), (row.Parent, row.Field, row.Type));
    }

    private static TraceTree BuildIndexSession(bool isScannerRowFetched = false,
                                               ulong rowSetAt = 150,
                                               ulong? rowClearedAt = null,
                                               ulong? fillSource = null,
                                               ulong? lookupRowTakenAt = null,
                                               string[]? rules = null)
    {
        const ulong LookupRow = Table;

        var row = RowScanner + 0xB0;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x4C8, 140),
                           Block(RowScanner, 0xD78, 140),
                           Block(LookupRow, 0xBD0, 140),
                           Block(RowBuffer, 2 * VariantSize, 140),
                           Block(Bindings, 0x110, 140),
                           Block(Columns, BindingSize, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (rowSetAt, Rowset + 0xB8, BitConverter.GetBytes(isScannerRowFetched ? row : LookupRow)),
                           (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + 0x350, BitConverter.GetBytes(RowScanner)),
                           (rowSetAt, DataSetSession + 0x360, BitConverter.GetBytes(row)),
                           (150, DataSetSession + 0x3B8, BitConverter.GetBytes(LookupRow)),
                           (150, row + 0x70, BitConverter.GetBytes(5UL)),
                           (150, LookupRow + 0x70, BitConverter.GetBytes(5UL)),
                           .. isScannerRowFetched
                               ? [.. GetFetchWrites(), (150UL, row + 0x50, BitConverter.GetBytes(RecordAddress))]
                               : new[] { (150UL, LookupRow + 0x50, BitConverter.GetBytes(RecordAddress)) },
                           .. rowClearedAt is { } cleared
                               ? [(cleared, Rowset + 0xB8, BitConverter.GetBytes(0UL)),
                                  (cleared, DataSetSession + 0x360, BitConverter.GetBytes(0UL))]
                               : Array.Empty<(ulong, ulong, byte[])>(),
                           .. lookupRowTakenAt is { } taken
                               ? [(taken, DataSetSession + 0x3B8, BitConverter.GetBytes(0UL))]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [row] = "TestIndexRow",
            [LookupRow] = "TestIndexRow"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetRecordText = (a, _) => a == RecordAddress ? "(1:100:3)" : null,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                   Fills = isScannerRowFetched
                                               ? [(fillSource ?? Rowset + 0xB8, RowBuffer + VariantSize, At(155), null)]
                                               : []
                               },
                               Compile,
                               GetRunStages(),
                               definition: Rules([.. RunStageRules, .. ScanRules, .. FetchRules, .. rules ?? IndexRules]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Pointer_To_Memory_The_Tree_Cannot_Read_Is_Listed_As_Its_Address(bool isClassKnown)
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Owner = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0xD8, BitConverter.GetBytes(Owner))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow"
        };

        if (isClassKnown)
        {
            classes[Owner] = "TestLockOwner";
        }

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. FetchRules, .. HeapRules]));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var fragment = snapshot.Nodes.Single(n => n.Name == "TestFragment" && n.Address == HeapRow + 0x30);

        Assert.Equal((Owner, false),
                     (fragment.Properties.Single(p => p.Name == "Page Lock Owner").Address,
                      snapshot.Nodes.Any(n => n.Address == Owner)));
    }

    [Fact]
    public void A_Profile_With_No_Recorded_Memory_Still_Leads_To_The_Iterator_It_Profiles_Through_Inputs()
    {
        var store = Build([Block(Operator, 0x180, 140), Block(Wrapped, 0xE8, 140)],
                          [(150, Operator + 0xA0, BitConverter.GetBytes(Wrapper))]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Operator, "TestQueryScan", 140), Construct(Wrapped, "TestIterator", 140)],
                                       IteratorWrappers = new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>
                                       {
                                           [Wrapper] = (Wrapped, "TestProfile", At(140))
                                       }
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. RunStageRules, .. ProfileRules, "Field|TestQueryScan|Root Iterator|On"]));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var profile = snapshot.Nodes.Single(n => n.Address == Wrapper);

        var iterator = snapshot.Nodes.Single(n => n.Address == Wrapped);

        Assert.Equal(("TestProfile", profile.Key, "Inputs"), (profile.Name, iterator.Parent, iterator.Field));
    }

    [Fact]
    public void A_Column_Binding_Is_Named_After_Its_Column_And_Its_Bindings_Leave_Their_HoBt_Id_Off()
    {
        var nodes = BuildBindings().GetSnapshot(At(160), 1, ShowRowBindings).Nodes;

        var properties = nodes.Single(n => n.Address == Bindings).Properties;

        Assert.Equal(("TextField", ""),
                     (nodes.Single(n => n.Name == "ColumnBinding").Title, string.Join(",", properties.Select(p => $"{p.Name}={p.Value}"))));
    }

    [Fact]
    public void A_Column_Binding_Stays_Drawn_Idle_Once_Its_Array_Is_Freed()
    {
        var nodes = BuildBindings(columnsFreedAt: 170).GetSnapshot(At(180), 2, ShowRowBindings).Nodes;

        var binding = nodes.Single(n => n.Name == "ColumnBinding");

        Assert.Equal((binding.Key, nodes.Single(n => n.Address == Bindings).Key), (binding.IdleRoot, binding.Parent));
    }

    [Fact]
    public void Row_Bindings_Are_Left_Out_Until_They_Are_Turned_On()
        => Assert.Equal((false, true),
                        (BuildBindings().GetSnapshot(At(160), 1).Nodes.Any(n => n.Address == Bindings),
                         BuildBindings().GetSnapshot(At(160), 1, ShowRowBindings).Nodes.Any(n => n.Address == Bindings)));

    [Fact]
    public void A_Field_Turned_Off_Is_Left_Out_With_What_It_Leads_To()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CPrefetchMgr"] = new HashSet<string> { "Row Bindings" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["AccBindings"] = new HashSet<string> { "HoBt Id", "Column Bindings" }
                                            });

        var nodes = BuildBindings().GetSnapshot(At(160), 1, fields).Nodes;

        Assert.Equal((0, false), (nodes.Single(n => n.Address == Bindings).Properties.Count, nodes.Any(n => n.Name == "ColumnBinding")));
    }

    [Fact]
    public void A_Field_Turned_On_With_Nothing_In_It_Shows_Empty()
    {
        var store = Build([Block(Iterator, 0xE8, 140)], [(150, Iterator + 0x10, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store) { Constructions = [Construct(Iterator, "TestScan", 140)] },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(BindingRules));

        var manager = tree.GetSnapshot(At(160), 1, ShowRowBindings).Nodes.Single(n => n.Field == "Prefetch Manager");

        Assert.Equal((true, false),
                     (manager.EmptyFields.Contains("Row Bindings"), manager.Properties.Exists(p => p.Name == "Row Bindings")));
    }

    [Fact]
    public void A_Field_Turned_On_For_A_Table_Is_A_Column_With_A_Cell_In_Each_Row()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CPrefetchMgr"] = new HashSet<string> { "Row Bindings" },
                                                ["ColumnBinding"] = new HashSet<string> { "Maximum Length" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var binding = BuildBindings().GetSnapshot(At(160), 1, fields).Nodes.Single(n => n.Name == "ColumnBinding");

        Assert.Equal(("Column,Type,Offset,Maximum Length", "4,8"),
                     (string.Join(",", binding.Headings), string.Join(",", binding.Cells.Select(c => c.Value))));
    }

    [Fact]
    public void A_Pointer_Column_Shows_Its_Address_In_Full_And_Carries_It()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CPrefetchMgr"] = new HashSet<string> { "Row Bindings" },
                                                ["ColumnBinding"] = new HashSet<string> { "Column Attributes" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var cell = BuildBindings().GetSnapshot(At(160), 1, fields)
                                  .Nodes.Single(n => n.Name == "ColumnBinding")
                                  .Cells.Single(c => c.Name == "Column Attributes");

        Assert.Equal(($"0x{Bindings:X16}", (ulong?)Bindings), (cell.Value, cell.Address));
    }

    [Fact]
    public void A_Field_Turned_On_For_A_Listed_Object_Without_Headings_Is_A_Column()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestColumn"] = new HashSet<string> { "Type Id" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var column = BuildSentRow(isRun: true).GetSnapshot(At(180), 2, fields: fields).Nodes.Single(n => n.Name == "TestColumn");

        Assert.Equal(("Type Id=56", 0), (string.Join(",", column.Cells.Select(c => $"{c.Name}={c.Value}")), column.Headings.Count));
    }

    [Fact]
    public void A_Field_Selected_By_Default_For_A_Listed_Object_Is_A_Column_Described_As_In_The_Memory_View_Until_It_Is_Turned_Off()
    {
        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Operator, 0x1E8, 140),
                           Block(Columns, 0x10, 140),
                           Block(Column, 0x70, 140)],
                          [(150, Iterator + 0x10, BitConverter.GetBytes(Operator)),
                           (150, Operator + 0x80, BitConverter.GetBytes(Columns)),
                           (150, Columns, BitConverter.GetBytes(Column)),
                           (150, Column + 0x20, [1]),
                           (150, Column + 0x30, BitConverter.GetBytes(Operator))]);

        Dictionary<ulong, string> classes = new() { [Operator] = "TestRowsetPlanObject", [Column] = "TestColumnValue" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestIterator", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. PlanObjectRules, "Field|TestRowsetPlanObject|Rowset Columns|Table"]));

        Dictionary<string, IReadOnlySet<string>> shown = new()
        {
            ["TestIterator"] = new HashSet<string> { "Plan Object" },
            ["TestRowsetPlanObject"] = new HashSet<string> { "Rowset Columns" }
        };

        string GetCells(IReadOnlySet<string> hidden)
            => string.Join(",", tree.GetSnapshot(At(160), 1, new TraceTreeFields(shown, new Dictionary<string, IReadOnlySet<string>>
                                                                                            {
                                                                                                ["TestColumnValue"] = hidden
                                                                                            }))
                                    .Nodes.Single(n => n.Address == Column)
                                    .Cells.Select(c => $"{c.Name}={c.Value}"));

        var producer = $"0x{Operator:X16} {tree.Labels.GetPointerDescription(Operator, At(160))}";

        Assert.Equal(($"Producer={producer}", string.Empty),
                     (GetCells(new HashSet<string> { "Name" }), GetCells(new HashSet<string> { "Name", "Producer" })));
    }

    [Fact]
    public void A_Table_Type_Lists_Its_Columns_Before_Its_Other_Fields()
    {
        var choices = BuildBindings().GetFieldChoices("ColumnBinding", 1);

        Assert.Equal((("Type", true), ("Offset", true), false),
                     ((choices[0].Name, choices[0].IsDefault),
                      (choices[1].Name, choices[1].IsDefault),
                      choices.Any(c => c.Name == "Column")));
    }

    [Fact]
    public void In_The_Query_Run_A_Field_No_Line_Names_Is_Listed_But_Starts_Off()
    {
        var tree = TraceTree.Build(new FakeTraceRepository(Build([], [])) { Constructions = [] },
                                   Compile,
                                   [Compile,
                                    Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
                                    Stage("Query Run", 160, 190, TraceStageRole.Run, 1)],
                                   definition: Rules([.. RunStageRules, "Field|TestQueryScan|Root Iterator|On"]));

        var run = tree.Stages.ToList().FindIndex(s => s.Role == TraceStageRole.Run);

        bool? IsDefault(string className, string field, int root)
            => tree.GetFieldChoices(className, root).SingleOrDefault(c => c.Name == field)?.IsDefault;

        Assert.Equal((true, false, true),
                     (IsDefault("TestQueryScan", "Query Scan Context", TraceTree.AllStages),
                      IsDefault("TestQueryScan", "Query Scan Context", run),
                      IsDefault("TestQueryScan", "Root Iterator", run)));
    }

    [Fact]
    public void A_Type_Lists_Its_Fields_With_What_Shows_By_Default()
    {
        var tree = BuildBindings();

        var scan = tree.GetFieldChoices("TestScan", 1).ToDictionary(c => c.Name, c => c.IsDefault);

        var manager = tree.GetFieldChoices("CPrefetchMgr", 1).ToDictionary(c => c.Name, c => c.IsDefault);

        Assert.Equal((true, true, false, true),
                     (scan["Rowset"], scan["Prefetch Manager"], manager["Row Bindings"], manager["Prefetch Buffer"]));
    }

    [Fact]
    public void A_Field_Skipped_In_A_Stage_Starts_On_In_Execution_Setup_And_Off_In_That_Stage()
    {
        var tree = TraceTree.Build(new FakeTraceRepository(Build([], [])) { Constructions = [] },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, "Field|TestTop|Top Count Expression|Own,Skip:Query Run"]));

        bool? IsDefault(int root)
            => tree.GetFieldChoices("TestTop", root).SingleOrDefault(c => c.Name == "Top Count Expression")?.IsDefault;

        Assert.Equal((true, false), (IsDefault(1), IsDefault(2)));
    }

    [Fact]
    public void A_Page_Scanner_Starts_With_Its_IAM_And_PFS_Pages_On_In_The_Run()
    {
        var tree = TraceTree.Build(new FakeTraceRepository(Build([], [])) { Constructions = [] },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules(HeapRules));

        bool? IsDefault(string field)
            => tree.GetFieldChoices("TestPageScanner", 2).SingleOrDefault(c => c.Name == field)?.IsDefault;

        Assert.Equal((true, true), (IsDefault("IAM Page"), IsDefault("PFS Page")));
    }

    [Fact]
    public void A_Run_Turns_Off_The_Inputs_Of_An_Iterator_That_Never_Sets_Them()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Children, 0x10, 140), Block(Child, 0xE8, 140)],
                          [(150, Iterator + 0x08, BitConverter.GetBytes(Children)),
                           (150, Iterator + 0x20, [1]),
                           (150, Children, BitConverter.GetBytes(Child)),
                           (150, Child + 0x20, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Iterator, "TestTop", 140), Construct(Child, "TestIterator", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, "Field|TestIterator|Inputs|On"]));

        var snapshot = tree.GetSnapshot(At(170), 2);

        Assert.Equal((false, true),
                     (GetNode(snapshot, Iterator).UnusedFields.Contains("Inputs"),
                      GetNode(snapshot, Child).UnusedFields.Contains("Inputs")));
    }

    private const ulong BindingsHoBtId = 72057594047234048;

    private static TraceTreeFields ShowRowBindings { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CPrefetchMgr"] = new HashSet<string> { "Row Bindings" } },

            new Dictionary<string, IReadOnlySet<string>>());

    private static TraceTree BuildBindings(ulong? columnsFreedAt = null)
    {
        const ulong hobtId = BindingsHoBtId;

        var column = new byte[BindingSize];

        BitConverter.GetBytes(4).CopyTo(column, (int)GetOffset("ColumnBinding", "Record Offset"));

        BitConverter.GetBytes((ushort)2).CopyTo(column, (int)GetOffset("ColumnBinding", "Ordinal"));

        BitConverter.GetBytes((ushort)8).CopyTo(column, (int)GetOffset("ColumnBinding", "Maximum Length"));

        BitConverter.GetBytes(Bindings).CopyTo(column, (int)GetOffset("ColumnBinding", "Column Attributes"));

        var store = Build([Block(Iterator, 0xE8, 140), Block(Bindings, 0x110, 140), Block(Columns, BindingSize, 140, columnsFreedAt)],
                          [(150, Iterator + GetOffset("CQScanRowsetNew", "Prefetch Manager.Row Bindings"), BitConverter.GetBytes(Bindings)),
                           (150, Bindings + GetOffset("AccBindings", "HoBt Id"), BitConverter.GetBytes(hobtId)),
                           (150, Bindings + GetOffset("AccBindings", "Column Count"), BitConverter.GetBytes((ushort)1)),
                           (150, Bindings + GetOffset("AccBindings", "Column Bindings"), BitConverter.GetBytes(Columns)),
                           (150, Columns, column)]);

        var schema = SchemaProviderHelper.Create([SchemaProviderHelper.Unit((long)hobtId, (long)hobtId, "HeapTable", objectId: 1)],
                                                 columns: [SchemaProviderHelper.Column(1, 2, "TextField")]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Bindings ? "AccBindings" : null,
                                       Schema = schema,
                                       Constructions = [Construct(Iterator, "TestScan", 140)]
                                   },
                                   Compile,
                                   columnsFreedAt is null
                                       ? [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)]
                                       : GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. BindingRules]));

        return tree;
    }

    [Fact]
    public void A_Rowset_Shows_Its_HoBt_Id_As_An_Id_Without_The_Name_Of_Its_HoBt()
    {
        var rowset = BuildRowset().GetSnapshot(At(160), 1).Nodes.Single(n => n.Name == "TestRowset");

        var hobt = rowset.Properties.Single(p => p.Name == "HoBt Id");

        Assert.Equal(("HoBt Id", $"{RowsetHoBtId}", true, (ulong?)null),
                     (hobt.Name, hobt.Value, hobt.IsId, hobt.Address));
    }

    [Fact]
    public void A_Scan_Marks_The_Line_To_Its_Prefetch_Buffer_As_An_Object_Link()
    {
        var nodes = BuildExecution(isVariant: true).GetSnapshot(At(160)).Nodes;

        var (buffer, instruction) = (nodes.Single(n => n.Name == "Prefetch Buffer"), nodes.Single(n => n.Address == Instructions));

        Assert.Equal((true, false), (buffer.IsObjectLink, instruction.IsObjectLink));
    }

    [Fact]
    public void A_Scan_Marks_Its_Prefetch_Buffer_For_The_Bottom_Right_Of_Its_Container()
    {
        var nodes = BuildExecution(isVariant: true).GetSnapshot(At(160)).Nodes;

        var (buffer, instruction) = (nodes.Single(n => n.Name == "Prefetch Buffer"), nodes.Single(n => n.Address == Instructions));

        Assert.Equal((true, false), (buffer.IsBottomRight, instruction.IsBottomRight));
    }

    [Fact]
    public void An_Id_Is_One_Field_In_The_Menu_With_No_Name_Field_Beside_It()
    {
        var choices = BuildRowset().GetFieldChoices("TestRowset", 1).ToList();

        Assert.Equal((true, false), (choices.Single(c => c.Name == "HoBt Id").IsDefault, choices.Exists(c => c.Name == "HoBt Name")));
    }

    [Fact]
    public void A_Heap_Row_Leaves_Its_HoBt_To_Its_Rowset_And_Its_Execution_Context_Off()
    {
        var tree = BuildRowset();

        var nodes = tree.GetSnapshot(At(160), 1).Nodes;

        var rowset = nodes.Single(n => n.Name == "TestRowset");

        var row = nodes.Single(n => n.Name == "TestHeapRow");

        var fragment = nodes.Single(n => n.Name == "TestFragment" && n.Address == Bindings + 0x30);

        var choices = tree.GetFieldChoices("TestHeapRow", 1).ToDictionary(c => c.Name, c => c.IsDefault);

        Assert.Equal(($"{RowsetHoBtId}", false, false, false),
                     (rowset.Properties.Single(p => p.Name == "HoBt Id").Value,
                      fragment.Properties.Exists(p => p.Name == "HoBt Id"),
                      row.Properties.Exists(p => p.Name == "Execution Context"),
                      choices["Execution Context"]));
    }

    [Fact]
    public void Both_Fragments_Of_A_Heap_Row_Are_Drawn_Nested_In_It_At_Their_Own_Addresses()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        var store = Build([Block(Iterator, 0x308, 140), Block(Rowset, 0x110, 140), Block(HeapRow, 0x658, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x70, BitConverter.GetBytes(RowsetHoBtId)),
                           (150, HeapRow + 0x58, BitConverter.GetBytes(PageBuffer)),
                           (150, HeapRow + 0x2E8, BitConverter.GetBytes(PageBuffer))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [HeapRow] = "TestHeapRow" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        var row = nodes.Single(n => n.Name == "TestHeapRow");

        var fragments = nodes.Where(n => n.Name == "TestFragment")
                             .Select(n => (n.Type, n.IsNested, n.Parent, n.Field, n.Address))
                             .ToList();

        var choices = tree.GetFieldChoices("TestHeapRow", 2).ToDictionary(c => c.Name, c => c.IsDefault);

        Assert.Equal([(TraceTreeNodeType.EmbeddedObject, true, row.Key, "Primary", HeapRow + 0x30),
                      (TraceTreeNodeType.EmbeddedObject, true, row.Key, "Secondary", HeapRow + 0x2C0)],
                     fragments);

        Assert.Equal((true, true), (choices["Primary"], choices["Secondary"]));
    }

    [Fact]
    public void An_Iterator_Leaves_Its_Plan_Object_Off_And_Draws_It_As_A_Node_Once_Turned_On()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Operator, 0x60, 140)],
                          [(150, Iterator + 0x10, BitConverter.GetBytes(Operator))]);

        Dictionary<ulong, string> classes = new() { [Operator] = "TestPlanObject" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestIterator", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(PlanObjectRules));

        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestIterator"] = new HashSet<string> { "Plan Object" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = tree.GetSnapshot(At(160), 1, fields).Nodes;

        var (iterator, plan) = (nodes.Single(n => n.Address == Iterator), nodes.Single(n => n.Address == Operator));

        var choice = tree.GetFieldChoices("TestIterator", 1).Single(c => c.Name == "Plan Object");

        var isShownByDefault = tree.GetSnapshot(At(160), 1).Nodes.Any(n => n.Address == Operator);

        Assert.Equal((false, iterator.Key, "Plan Object", TraceTreeNodeType.LinkedObject, false),
                     (choice.IsDefault, plan.Parent, plan.Field, plan.Type, isShownByDefault));
    }

    [Fact]
    public void A_Plan_Object_Drawn_In_A_Run_Follows_Only_The_Fields_Turned_On_In_Its_Menu()
    {
        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Operator, 0x1E8, 140),
                           Block(Columns, 0x10, 140),
                           Block(Column, 0x70, 140),
                           Block(Value, 0x70, 140)],
                          [(150, Iterator + 0x10, BitConverter.GetBytes(Operator)),
                           (150, Operator + 0x80, BitConverter.GetBytes(Columns)),
                           (150, Columns, BitConverter.GetBytes(Column)),
                           (150, Columns + 0x08, BitConverter.GetBytes(Value)),
                           (150, Column + 0x20, [1]),
                           (150, Value + 0x20, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Operator] = "TestRowsetPlanObject",
            [Column] = "TestColumnValue",
            [Value] = "TestColumnValue"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestIterator", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(PlanObjectRules));

        var planOnly = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                              {
                                                  ["TestIterator"] = new HashSet<string> { "Plan Object" }
                                              },
                                              new Dictionary<string, IReadOnlySet<string>>());

        var withColumns = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                                 {
                                                     ["TestIterator"] = new HashSet<string> { "Plan Object" },
                                                     ["TestRowsetPlanObject"] = new HashSet<string> { "Rowset Columns" }
                                                 },
                                                 new Dictionary<string, IReadOnlySet<string>>());

        string GetColumns(TraceTreeFields fields)
            => string.Join(",", tree.GetSnapshot(At(160), 1, fields).Nodes.Where(n => n.Field == "Rowset Columns").Select(n => n.Address));

        bool IsDefault(int root) => tree.GetFieldChoices("TestRowsetPlanObject", root).Single(c => c.Name == "Rowset Columns").IsDefault;

        Assert.Equal((string.Empty, $"{Column},{Value}", false, true),
                     (GetColumns(planOnly), GetColumns(withColumns), IsDefault(1), IsDefault(TraceTree.AllStages)));
    }

    [Fact]
    public void A_Class_Hidden_In_A_Stage_Is_Shown_Through_A_Field_Turned_On_In_Its_Menu()
    {
        const ulong Outputs = Columns;

        var store = Build([Block(Iterator, 0xE8, 140), Block(Operator, 0x1E8, 140), Block(Outputs, 0x50, 140)],
                          [(150, Iterator + 0x10, BitConverter.GetBytes(Operator)),
                           (150, Operator + 0x30, BitConverter.GetBytes(Outputs)),
                           (150, Outputs + 0x0C, [1])]);

        Dictionary<ulong, string> classes = new() { [Operator] = "TestPlanObject", [Outputs] = "TestOutputs" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestIterator", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(PlanObjectRules));

        var planOnly = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                              {
                                                  ["TestIterator"] = new HashSet<string> { "Plan Object" }
                                              },
                                              new Dictionary<string, IReadOnlySet<string>>());

        var withOutputs = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                                 {
                                                     ["TestIterator"] = new HashSet<string> { "Plan Object" },
                                                     ["TestPlanObject"] = new HashSet<string> { "Output Columns" }
                                                 },
                                                 new Dictionary<string, IReadOnlySet<string>>());

        bool IsShown(TraceTreeFields fields)
            => tree.GetSnapshot(At(160), 1, fields).Nodes.Any(n => n.Address == Outputs && n.Field == "Output Columns");

        Assert.Equal((false, true), (IsShown(planOnly), IsShown(withOutputs)));
    }

    [Fact]
    public void A_Field_Named_Like_A_Text_Key_Shows_Its_Own_Value()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestFragment"] = new HashSet<string> { "Slot" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildRowset().GetSnapshot(At(160), 1, fields).Nodes;

        var fragment = nodes.Single(n => n.Name == "TestFragment" && n.Address == Bindings + 0x30);

        Assert.Equal("7", fragment.Properties.Single(p => p.Name == "Slot").Value);
    }

    [Fact]
    public void A_Pointer_Into_A_Buffer_Page_Is_Described_As_The_Memory_View_Describes_It()
    {
        var tree = BuildIndexRow();

        var pages = new ReplayBufferPool();

        pages.AddSighting(new TraceBufferPage(PageFrame, new PageAddress(1, 312), (ushort)QueryDatabase, At(100)));

        var trace = new TraceResult(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            BufferPool = pages.Build()
        };

        var labels = new MemoryHistoryLabelResolver(tree.Store, trace, QueryDatabase);

        var row = tree.GetSnapshot(At(160), 1, IndexRowFields, labels).Nodes.Single(n => n.Name == "TestIndexRow");

        Assert.Equal($"0x{PageFrame:X16} {labels.GetPointerDescription(PageFrame, At(160))}",
                     row.Properties.Single(p => p.Name == "Page").Value);
    }

    [Fact]
    public void A_Page_Field_Shows_Its_File_And_Page()
    {
        var row = BuildIndexRow().GetSnapshot(At(160), 1, IndexRowFields).Nodes.Single(n => n.Name == "TestIndexRow");

        Assert.Equal("1:312", row.Properties.Single(p => p.Name == "Saved Page").Value);
    }

    private const ulong PageFrame = 0x1F5_0000_2000;

    private const short QueryDatabase = 5;

    private static TraceTreeFields IndexRowFields { get; } = new(new Dictionary<string, IReadOnlySet<string>>
                                                                    {
                                                                        ["TestIndexRow"] = new HashSet<string> { "Page", "Saved Page" }

                                                                    },
                                                                    new Dictionary<string, IReadOnlySet<string>>());

    private static TraceTree BuildIndexRow()
    {
        var store = Build([Block(Iterator, 0x308, 140), Block(Rowset, 0x110, 140), Block(Bindings, 0x170, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Bindings)),
                           (150, Bindings + 0x20, BitConverter.GetBytes(PageFrame)),
                           (150, Bindings + 0x100, [.. BitConverter.GetBytes(312), .. BitConverter.GetBytes((ushort)1)])]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [Bindings] = "TestIndexRow" };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. FetchRules, .. IndexRules]));
    }

    private const ulong RowsetHoBtId = 72057594047234048;

    [Fact]
    public void An_Object_Reached_Through_A_Field_That_Starts_Off_Hangs_From_Where_It_Is_Shown()
    {
        var nodes = BuildInRowAccessor().GetSnapshot(At(160), 1).Nodes;

        Assert.Equal(nodes.Single(n => n.Name == "TestFilterValue").Key, nodes.Single(n => n.Name == "TestAccessor").Parent);
    }

    private static TraceTree BuildInRowAccessor()
    {
        const ulong Accessor = Bindings;

        const ulong Filter = RuntimeValue;

        var store = Build([Block(Iterator, 0x308, 140), Block(Rowset, 0x160, 140), Block(Accessor, 0x30, 140), Block(Filter, 0x80, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0x140, BitConverter.GetBytes(Accessor)),
                           (150, Rowset + 0x150, BitConverter.GetBytes(Filter)),
                           (150, Filter + 0x70, BitConverter.GetBytes(Accessor)),
                           (150, Accessor + 0x08, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Accessor] = "TestAccessor",
            [Filter] = "TestFilterValue"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. FetchRules,
                                                  "Field|TestRowset|First Accessor|Optional",
                                                  "Field|TestFilterValue|Accessor|Own,Collapse"]));
    }

    private static TraceTree BuildRowset()
    {
        var store = Build([Block(Iterator, 0x308, 140), Block(Rowset, 0x110, 140), Block(Bindings, 0x80, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xC8, BitConverter.GetBytes(RowsetHoBtId)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Bindings)),
                           (150, Bindings + 0x50, BitConverter.GetBytes(7)),
                           (150, Bindings + 0x70, BitConverter.GetBytes(RowsetHoBtId))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "TestRowset", [Bindings] = "TestHeapRow" };

        var schema = SchemaProviderHelper.Create([SchemaProviderHelper.Unit((long)RowsetHoBtId,
                                                                            (long)RowsetHoBtId,
                                                                            "ClusteredTable",
                                                                            "pk_ClusteredTable")]);

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Schema = schema,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. FetchRules,
                                                  .. HeapRules,
                                                  "Field|TestRowset|HoBt Id|Value",
                                                  "Field|TestHeapRow|Execution Context|Optional"]));
    }

    [Fact]
    public void A_Container_Line_With_A_Badge_Gives_The_Object_That_Starts_The_Container_Its_Badge()
    {
        var nodes = BuildRowsetGroup("Container|TestRowset|{Value?'Rowset'}|#FCF0F0|Database|Test Badge|Storage")
                    .GetSnapshot(At(160), 1)
                    .Nodes;

        var (rowset, session) = (nodes.Single(n => n.Address == Rowset), nodes.Single(n => n.Address == DataSetSession));

        Assert.Equal(("Test Badge", ObjectStage.Storage, true),
                     (rowset.ContainerBadge?.Name, rowset.ContainerBadge?.Stage ?? default, session.ContainerBadge is null));
    }

    [Fact]
    public void A_Hide_Badge_Line_Hides_The_Badge_In_The_Tree()
        => Assert.Equal((true, false),
                        (BuildRowsetGroup("Hide Badge|Test Badge").IsBadgeHidden("Test Badge"),
                         BuildRowsetGroup().IsBadgeHidden("Test Badge")));

    [Fact]
    public void A_Container_Line_Titles_Its_Container_With_Its_Fallback_When_The_Object_Has_No_Name()
    {
        var rowset = BuildRowsetGroup().GetSnapshot(At(160), 1).Nodes.Single(n => n.Address == Rowset);

        Assert.Equal((rowset.Key, "Rowset", "#FCF0F0", "Database"),
                     (rowset.Container, rowset.ContainerTitle, rowset.ContainerColour, rowset.ContainerIcon));
    }

    [Fact]
    public void A_Rowset_Holds_Its_Data_Set_Session_Row_Scanner_Key_Range_And_Row_In_Its_Container()
    {
        var nodes = BuildRowsetGroup().GetSnapshot(At(160), 1).Nodes;

        var rowset = nodes.Single(n => n.Address == Rowset);

        var containers = new[] { DataSetSession, RowScanner, KeyRange, RowScanner + 0xB0 }
                         .Select(a => nodes.Single(n => n.Address == a).Container);

        Assert.Equal([rowset.Key, rowset.Key, rowset.Key, rowset.Key], containers);
    }

    [Fact]
    public void A_Rowset_Row_Starts_Off_When_It_Copies_The_Current_Row_Inside_The_Row_Scanner()
    {
        var nodes = BuildRowsetGroup().GetSnapshot(At(160), 1).Nodes;

        var row = nodes.Single(n => n.Address == RowScanner + 0xB0);

        var rowset = nodes.Single(n => n.Address == Rowset);

        Assert.Equal((nodes.Single(n => n.Address == RowScanner).Key, "Row", true),
                     (row.Parent, row.Field, rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Row_Scanner_Hangs_From_Its_Data_Set_Session_And_Shows_Its_Root_Page()
    {
        var nodes = BuildRowsetGroup().GetSnapshot(At(160), 1).Nodes;

        var scanner = nodes.Single(n => n.Address == RowScanner);

        Assert.Equal((nodes.Single(n => n.Address == DataSetSession).Key, "Row Scanner", "1:312"),
                     (scanner.Parent, scanner.Field, scanner.Properties.Single(p => p.Name == "Root Page").Value));
    }

    [Fact]
    public void A_Key_Range_Hangs_From_The_Session_That_Set_It_With_Only_The_Value_Of_Each_Key_Inside()
    {
        var nodes = BuildKeyRange().GetSnapshot(At(160), 1).Nodes;

        var keyRange = nodes.Single(n => n.Address == KeyRange);

        var start = nodes.Single(n => n.Address == Bindings);

        Assert.Equal((nodes.Single(n => n.Address == DataSetSession).Key,
                      "Key Range",
                      true,
                      "Yes"),
                     (keyRange.Parent,
                      keyRange.Field,
                      nodes.Single(n => n.Address == RowScanner).UnusedFields.Contains("Key Range"),
                      keyRange.Properties.Single(p => p.Name == "Is Equality").Value));

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, keyRange.Key, "Start Key", "Key Value", RuntimeValue, false),
                     (start.Type,
                      start.Parent,
                      start.Field,
                      string.Join(",", start.Properties.Select(p => p.Name)),
                      start.Properties.Single().Address,
                      nodes.Exists(n => n.Parent == start.Key)));
    }

    [Fact]
    public void A_Key_Range_Stays_With_The_Session_That_Set_It_While_The_Query_Runs()
    {
        var nodes = BuildKeyRange(isRun: true).GetSnapshot(At(170), 2).Nodes;

        var keyRange = nodes.Single(n => n.Address == KeyRange);

        var scanner = nodes.Single(n => n.Address == RowScanner);

        Assert.Equal((nodes.Single(n => n.Address == DataSetSession).Key, true),
                     (keyRange.Parent, scanner.UnusedFields.Contains("Key Range")));
    }

    [Fact]
    public void A_Key_Value_Reads_As_The_First_Key_Column_Of_The_Session_HoBt_And_Is_Empty_While_No_Column_Is_Bound()
    {
        var keyType = new TypeInfo { DataType = SqlDbType.Int, MaxLength = sizeof(int) };

        var nodes = BuildKeyRange(GetKeySchema(keyType)).GetSnapshot(At(160), 1).Nodes;

        string GetKeyValue(ulong address) => nodes.Single(n => n.Address == address).Properties.Single(p => p.Name == "Key Value").Value;

        Assert.Equal(("1000", string.Empty), (GetKeyValue(Bindings), GetKeyValue(Bindings + 0x100)));
    }

    [Theory]
    [InlineData(SqlDbType.Int, sizeof(int), new byte[] { 0x83, 0xE8 }, "1000")]
    [InlineData(SqlDbType.BigInt, sizeof(long), new byte[] { 0x81, 0x86, 0xA0 }, "100000")]
    public void A_Key_Value_Of_A_Compressed_HoBt_Reads_In_The_Compressed_Format(SqlDbType dataType,
                                                                                 short maxLength,
                                                                                 byte[] key,
                                                                                 string expected)
    {
        var keyType = new TypeInfo { DataType = dataType, MaxLength = maxLength };

        var nodes = BuildKeyRange(GetKeySchema(keyType, CompressionType.Row), key: key)
                    .GetSnapshot(At(160), 1)
                    .Nodes;

        Assert.Equal(expected, nodes.Single(n => n.Address == Bindings).Properties.Single(p => p.Name == "Key Value").Value);
    }

    [Fact]
    public void A_B_Tree_Row_Holds_Its_Page_Context_And_The_Context_Holds_Its_Buffer_On_The_Right()
    {
        var nodes = BuildPageContext().GetSnapshot(At(170), 2).Nodes;

        var context = nodes.Single(n => n.Address == PageContext);

        var buffer = nodes.Single(n => n.Address == PageBuffer);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, true, nodes.Single(n => n.Address == Table).Key, "Page Context"),
                     (context.Type, context.IsNested, context.Parent, context.Field));
        Assert.Equal((context.Key, "Buffer", true, true, false),
                     (buffer.Parent,
                      buffer.Field,
                      buffer.IsRight,
                      buffer.Properties.Exists(p => p.Name == "Latch State"),
                      nodes.Any(n => n.Address == PageHandle)));
    }

    [Theory]
    [InlineData(164, false, false)]
    [InlineData(174, true, true)]
    public void A_Local_Object_Shows_Under_Its_Owner_Until_A_Field_Also_Leads_To_It_And_Then_Links_To_It(ulong position,
                                                                                                        bool isInRow,
                                                                                                        bool isLinked)
    {
        var nodes = BuildPageContext([new(Rowset, "Page Context", PageContext, At(162), At(166)),
                                      new(Rowset, "Page Context", PageContext, At(172), At(176))],
                                     ["Local|TestRowset|Page Context|TestPageContext"],
                                     rowAt: 168)
                    .GetSnapshot(At(position), 2)
                    .Nodes;

        var context = nodes.Single(n => n.Address == PageContext);

        var rowset = nodes.Single(n => n.Address == Rowset);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, true, isInRow ? nodes.Single(n => n.Address == Table).Key : rowset.Key, isLinked),
                     (context.Type, context.IsNested, context.Parent, rowset.LinkFields.ContainsKey(context.Key)));
    }

    [Fact]
    public void A_Local_Object_Of_The_Class_Its_Local_Line_Names_Is_Of_Its_Declared_Class()
    {
        var nodes = BuildPageContext([new(Rowset, "Page Context", PageContext, At(162), At(166))],
                                     ["Local|TestRowset|Page Context|TestPageContext"],
                                     rowAt: 168)
                    .GetSnapshot(At(164), 2)
                    .Nodes;

        Assert.True(nodes.Single(n => n.Address == PageContext).IsDeclaredClass);
    }

    [Fact]
    public void A_Page_Context_With_Its_Page_Handle_Turned_On_Hangs_The_Buffer_From_The_Handle_That_Set_It()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestPageContext"] = new HashSet<string> { "Page Handle" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildPageContext().GetSnapshot(At(170), 2, fields).Nodes;

        var context = nodes.Single(n => n.Address == PageContext);

        var buffer = nodes.Single(n => n.Address == PageBuffer);

        Assert.Equal((nodes.Single(n => n.Address == PageHandle).Key, "Buffer", true, false),
                     (buffer.Parent, buffer.Field, context.UnusedFields.Contains("Buffer"), context.LinkFields.ContainsKey(buffer.Key)));
    }

    [Fact]
    public void A_Shared_Object_Two_Containers_Lead_To_Is_A_Node_On_The_Right_Outside_Both_That_Each_Links_To()
    {
        var nodes = BuildTwoScansOfOnePage(["Shared|TestBuffer"]).GetSnapshot(At(170), 2).Nodes;

        var buffer = nodes.Single(n => n.Address == PageBuffer);

        var contexts = nodes.Where(n => n.Field == "Page Context").ToList();

        var linking = contexts.Single(c => c.Key != buffer.Parent);

        Assert.Equal((TraceTreeNodeType.LinkedObject, (long?)null, TraceTreeNodePosition.Right, true, true),
                     (buffer.Type,
                      buffer.Container,
                      buffer.NodePosition,
                      contexts.Exists(c => c.Key == buffer.Parent),
                      linking.Links.Contains(buffer.Key)));
    }

    [Fact]
    public void A_Run_Keeps_The_Value_Type_Of_A_Record_While_It_Is_Blank()
    {
        var tree = BuildInRowExecution(isRun: true);

        TraceTreeProperty GetRecord(ulong at)
            => GetNode(tree.GetSnapshot(At(at), 2), RuntimeValue).Properties.Single(p => p.Name == "Record");

        var (blank, read) = (GetRecord(150), GetRecord(160));

        Assert.Equal((string.Empty, TraceTreeValueType.Record, "(1:100:3)", TraceTreeValueType.Record),
                     (blank.Value, blank.ValueType, read.Value, read.ValueType));
    }

    [Fact]
    public void A_Run_Maps_Its_Structure_At_The_First_Two_And_The_Last_Changes_Made_By_Each_Code_Path()
    {
        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1)
        ];

        var store = Build([Block(Top, 0xB0, 1)],
                          [(50, Top + 0x0C, [1]),
                           (162, Top + 0x0C, [2]),
                           (164, Top + 0x0C, [3]),
                           (166, Top + 0x0C, [4]),
                           (168, Top + 0x0C, [5]),
                           (170, Top + 0x0C, [6])],
                          Memory.History.MemoryHistoryStoreHelper.Calls((40, 60),
                                                                        (161, 163),
                                                                        (163, 165),
                                                                        (165, 167),
                                                                        (167, 169),
                                                                        (169, 171)));

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a == Top ? "TestPlanObject" : null,
                                       Constructions = [Construct(Top, "TestPlanObject", 50)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules(RunStageRules));

        var positions = tree.GetStructurePositions(2, tree.GetRunMap(2, TraceTreeFields.Default));

        Assert.Equal([At(162), At(164), At(170)], positions.Where(p => At(160) < p && p < At(190)));
    }

    [Fact]
    public void A_Run_Has_The_Same_Nodes_And_Rows_At_Every_Position()
    {
        var reads = BuildInRowExecution(isRun: true);

        var releases = BuildTwoScansOfOnePage(["Shared|TestBuffer"], releasedAt: 165);

        ulong[] positions = [150, 154, 156, 160, 166, 175, 190, 260];

        Assert.Equal((1, 1),
                     (positions.Select(p => GetShape(reads.GetSnapshot(At(p), 2))).Distinct().Count(),
                      positions.Select(p => GetShape(releases.GetSnapshot(At(p), 2))).Distinct().Count()));
    }

    [Fact]
    public void Pointers_Released_From_One_Object_In_Two_Containers_Keep_Leading_To_Its_Shared_Node()
    {
        var tree = BuildTwoScansOfOnePage(["Shared|TestBuffer"], releasedAt: 165);

        var before = tree.GetSnapshot(At(162), 2).Nodes.Single(n => n.Address == PageBuffer);

        var nodes = tree.GetSnapshot(At(170), 2).Nodes;

        var buffer = nodes.Single(n => n.Address == PageBuffer);

        var contexts = nodes.Where(n => n.Field == "Page Context").ToList();

        Assert.Equal((before.Key, true, true, true),
                     (buffer.Key,
                      contexts.Exists(c => c.Key == buffer.Parent),
                      contexts.Exists(c => c.Key != buffer.Parent && c.Links.Contains(buffer.Key)),
                      buffer.IdleRoot is not null));
    }

    [Fact]
    public void A_Shared_Object_One_Container_Leads_To_Twice_Stays_Embedded_In_The_Object_That_Set_It()
    {
        var fields = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["TestPageContext"] = new HashSet<string> { "Page Handle" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildPageContext("Shared|TestBuffer").GetSnapshot(At(170), 2, fields).Nodes;

        var buffer = nodes.Single(n => n.Address == PageBuffer);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, nodes.Single(n => n.Address == PageHandle).Key),
                     (buffer.Type, buffer.Parent));
    }

    private static TraceTree BuildIteratorWithExecutor(bool isSharedWithInput, string[]? rules = null)
    {
        var store = Build([Block(Wrapper, 0xE8, 140),
                           Block(Wrapped, 0x10, 140),
                           Block(Iterator, 0xE8, 140),
                           Block(Children, 0x10, 140),
                           Block(Child, 0xE8, 140),
                           Block(Executor, 0x58, 140)],
                          [(150, Wrapper + 0x08, BitConverter.GetBytes(Wrapped)),
                           (150, Wrapped, BitConverter.GetBytes(Iterator)),
                           (150, Iterator + 0x20, [1]),
                           (150, Iterator + 0x90, BitConverter.GetBytes(Executor)),
                           (150, Executor + 0x18, BitConverter.GetBytes(0x1F4_0009_0000UL)),
                           .. isSharedWithInput
                               ? [(150, Iterator + 0x08, BitConverter.GetBytes(Children)),
                                  (150, Children, BitConverter.GetBytes(Child)),
                                  (150, Child + 0x20, [1]),
                                  (150, Child + 0x90, BitConverter.GetBytes(Executor))]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => a == Executor ? "CEsExec" : null,
                                   Constructions = [Construct(Wrapper, "TestProfile", 140),
                                                    Construct(Iterator, "TestTop", 140),
                                                    Construct(Child, "TestTop", 140)]
                               },
                               Compile,
                               [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. ProfileRules, "Container Fields|TestIterator", .. rules ?? []]));
    }

    private static TraceTree BuildTwoScansOfOnePage(string[] rules, ulong? releasedAt = null)
    {
        const ulong Row = Table;

        const ulong OtherIterator = 0x1F4_0007_0000;

        const ulong OtherRowset = 0x1F4_0007_2000;

        const ulong OtherRow = 0x1F4_0007_4000;

        const ulong OtherPageContext = 0x1F4_0007_6000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Row, 0x170, 140),
                           Block(PageContext, 0xA8, 140),
                           Block(OtherIterator, 0x308, 140),
                           Block(OtherRowset, 0x110, 140),
                           Block(OtherRow, 0x170, 140),
                           Block(OtherPageContext, 0xA8, 140),
                           Block(PageBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           (150, Row + 0x18, BitConverter.GetBytes(PageContext)),
                           (150, PageContext + 0x30, BitConverter.GetBytes(PageBuffer)),
                           (150, OtherIterator + 0x300, BitConverter.GetBytes(OtherRowset + 0x70)),
                           (150, OtherRowset + 0xB8, BitConverter.GetBytes(OtherRow)),
                           (150, OtherRow + 0x18, BitConverter.GetBytes(OtherPageContext)),
                           (150, OtherPageContext + 0x30, BitConverter.GetBytes(PageBuffer)),
                           (150, PageBuffer + 0xA8, BitConverter.GetBytes(0x1000UL)),
                           .. releasedAt is { } released
                               ? [(released, PageContext + 0x30, BitConverter.GetBytes(0UL)),
                                  (released, OtherPageContext + 0x30, BitConverter.GetBytes(0UL))]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Row] = "TestIndexRow",
            [PageContext] = "TestPageContext",
            [OtherRowset] = "TestRowset",
            [OtherRow] = "TestIndexRow",
            [OtherPageContext] = "TestPageContext",
            [PageBuffer] = "TestBuffer"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1)
        ];

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140),
                                                    Construct(OtherIterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               stages,
                               definition: Rules([.. RunStageRules, .. FetchRules, .. IndexRules, .. rules]));
    }

    private static TraceTree BuildPageContext(params string[] rules) => BuildPageContext([], rules);

    private static TraceTree BuildPageContext(List<TraceTreeLocal> locals, string[] rules, ulong rowAt = 150)
    {
        const ulong Row = Table;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Row, 0x170, 140),
                           Block(PageContext, 0xA8, 140),
                           Block(PageHandle, 0xC0, 140),
                           Block(PageBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (rowAt, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           (150, Row + 0x18, BitConverter.GetBytes(PageContext)),
                           (150, PageContext + 0x20, BitConverter.GetBytes(PageHandle)),
                           (150, PageContext + 0x30, BitConverter.GetBytes(PageBuffer)),
                           (150, PageHandle + 0x18, BitConverter.GetBytes(PageBuffer)),
                           (150, PageBuffer + 0xA8, BitConverter.GetBytes(0x1000UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [Row] = "TestIndexRow",
            [PageContext] = "TestPageContext",
            [PageHandle] = "TestPageHandle",
            [PageBuffer] = "TestBuffer"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1)
        ];

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                   Locals = locals
                               },
                               Compile,
                               stages,
                               definition: Rules([.. RunStageRules, .. FetchRules, .. IndexRules, .. rules]));
    }

    private static TraceTree BuildRowsetGroup(params string[] rules)
    {
        const ulong Row = RowScanner + 0xB0;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x3D0, 140),
                           Block(RowScanner, 0xD58, 140),
                           Block(KeyRange, 0x18, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + 0x350, BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + 0x360, BitConverter.GetBytes(Row)),
                           (150, Row + 0x50, BitConverter.GetBytes(RecordAddress)),
                           (150, RowScanner + 0x58, BitConverter.GetBytes(KeyRange)),
                           (150, KeyRange + 0x08, BitConverter.GetBytes(Bindings)),
                           (150, RowScanner + 0xD20, [.. BitConverter.GetBytes(312), .. BitConverter.GetBytes((ushort)1)])]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [KeyRange] = "TestKeyRange",
            [Row] = "TestIndexRow"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. FetchRules, .. IndexRules, .. rules]));
    }

    [Theory]
    [InlineData("Position:Right", TraceTreeNodePosition.Right)]
    [InlineData("Position:Left", TraceTreeNodePosition.Left)]
    [InlineData("Position:Split", TraceTreeNodePosition.Split)]
    [InlineData("On", TraceTreeNodePosition.Bottom)]
    public void An_Object_Takes_The_Position_The_Field_That_Leads_To_It_Names(string rule, TraceTreeNodePosition expected)
    {
        var nodes = BuildRowsetGroup($"Field|TestIndexSession|Row Scanner|{rule}").GetSnapshot(At(160), 1).Nodes;

        Assert.Equal((expected, TraceTreeNodePosition.Bottom),
                     (nodes.Single(n => n.Address == RowScanner).NodePosition, nodes.Single(n => n.Address == DataSetSession).NodePosition));
    }

    [Theory]
    [InlineData(170, "(1:400:111)")]
    [InlineData(180, null)]
    public void A_B_Tree_Manager_Hangs_From_Its_Session_With_The_Entry_Its_Seek_Followed_To_The_Leaf_Until_It_Lets_Go(ulong position,
                                                                                                                     string? record)
    {
        var nodes = BuildBTreeManager().GetSnapshot(At(position), 2).Nodes;

        var session = nodes.Single(n => n.Name == "TestIndexSession");

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal((session.Key, "B-Tree Manager", record), (manager.Parent, manager.Field, manager.Value));
    }

    [Fact]
    public void An_Object_Shown_Inside_A_Box_Does_Not_Count_Towards_The_Link_Depth()
    {
        const ulong Parameters = 0x1F4_0004_1000;
        const ulong PageManager = 0x1F4_0004_2000;
        const ulong PageHandle = 0x1F4_0004_3000;

        var store = MemoryHistoryStoreHelper.Build([Block(Iterator, 0x308, 140),
                                                    Block(Rowset, 0x110, 140),
                                                    Block(DataSetSession, 0x4C8, 140),
                                                    Block(RowScanner, 0xD78, 140),
                                                    Block(Parameters, 0x28, 140),
                                                    Block(PageManager, 0xC0, 140),
                                                    Block(PageHandle, 0xC0, 140),
                                                    Block(PageBuffer, 0x80, 140)],
                                                   [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                                                    (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                                                    (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                                                    (150, RowScanner + 0x20, BitConverter.GetBytes(Parameters)),
                                                    (150, Parameters + 0x10, BitConverter.GetBytes(PageManager)),
                                                    (150, PageManager + 0x20, BitConverter.GetBytes(PageHandle)),
                                                    (150, PageHandle + 0x18, BitConverter.GetBytes(PageBuffer)),
                                                    (150, PageBuffer + 0x70, [.. BitConverter.GetBytes(400), .. BitConverter.GetBytes((ushort)1)])])
                                            .WithTestLayout("TestIndexRowScanner|B-Tree Parameters|0x20|8|*TestBTreeParams||",
                                                            "Size|TestBTreeParams|0x28",
                                                            "TestBTreeParams|Page Manager|0x10|8|*TestIndexPageManager||",
                                                            "Size|TestIndexPageManager|0xC0",
                                                            "TestIndexPageManager|Page Handle|0x20|8|*TestPageHandle||");

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [Parameters] = "TestBTreeParams",
            [PageManager] = "TestIndexPageManager",
            [PageHandle] = "TestPageHandle",
            [PageBuffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. FetchRules,
                                                      .. IndexRules,
                                                      "Field|TestIndexRowScanner|B-Tree Parameters|Embed,Container",
                                                      "Field|TestBTreeParams|Page Manager|Own,Right,Container",
                                                      "Field|TestIndexPageManager|Page Handle|Own,Right,Container"]));

        var nodes = tree.GetSnapshot(At(160), 1).Nodes;

        Assert.Equal(nodes.Single(n => n.Address == PageHandle).Key, nodes.Single(n => n.Address == PageBuffer).Parent);
    }

    [Theory]
    [InlineData(165, "First,")]
    [InlineData(172, "First,Second")]
    [InlineData(185, ",")]
    public void A_Page_Manager_Lists_Each_Page_Handle_It_Holds_Inside_Its_Box(ulong position, string handles)
    {
        var nodes = BuildPageHandleList(false).GetSnapshot(At(position), 2).Nodes;

        var manager = nodes.Single(n => n.Address == PageHandleListManager);

        var elements = nodes.Where(n => n.Parent == manager.Key && n is { Field: "Page Handles", Type: TraceTreeNodeType.EmbeddedObject })
                            .OrderBy(n => n.Index)
                            .Select(n => n.Address switch
                            {
                                PageHandleListFirst => "First",
                                PageHandleListSecond => "Second",
                                _ => string.Empty
                            });

        Assert.Equal(handles, string.Join(",", elements));
    }

    [Theory]
    [InlineData("Embed", TraceTreeNodeType.EmbeddedObject, true, 0)]
    [InlineData("Table", TraceTreeNodeType.EmbeddedObject, false, 2)]
    [InlineData("Reference", TraceTreeNodeType.LinkedObject, false, 0)]
    public void A_List_Field_Shows_Its_Elements_As_Its_Display_Type_Says(string displayType,
                                                                       TraceTreeNodeType type,
                                                                       bool isNested,
                                                                       int cells)
    {
        var nodes = BuildPageHandleList(false, displayType).GetSnapshot(At(172), 2).Nodes;

        var handles = nodes.Where(n => n.Address is PageHandleListFirst or PageHandleListSecond).ToList();

        Assert.Equal((2, 2, cells),
                     (handles.Count(n => n.Type == type), handles.Count(n => n.IsNested == isNested), handles.Sum(n => n.Cells.Count)));
    }

    [Fact]
    public void A_Reference_Field_Draws_An_Object_Of_An_Embedded_Class_As_A_Box_Of_Its_Own()
    {
        var nodes = BuildPageHandleList(false, "Reference", rules: "Embed|TestPageHandle").GetSnapshot(At(172), 2).Nodes;

        var handles = nodes.Where(n => n.Address is PageHandleListFirst or PageHandleListSecond).ToList();

        Assert.Equal(2, handles.Count(n => n.Type == TraceTreeNodeType.LinkedObject));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("Embed", true)]
    public void A_List_Of_A_Class_With_A_Columns_Line_Is_A_Table_Unless_Its_Field_Says_Otherwise(string displayType, bool isNested)
    {
        var nodes = BuildPageHandleList(false, displayType, rules: ["Embed|TestPageHandle", "Columns|TestPageHandle|Handle|Detail"])
            .GetSnapshot(At(172), 2)
            .Nodes;

        var handles = nodes.Where(n => n.Address is PageHandleListFirst or PageHandleListSecond).ToList();

        Assert.Equal(2, handles.Count(n => n is { Type: TraceTreeNodeType.EmbeddedObject } && n.IsNested == isNested));
    }

    [Theory]
    [InlineData("Own,Right,Container", false, true)]
    [InlineData("Own,Left,Container", true, false)]
    [InlineData("Own,Container", false, false)]
    public void A_Field_Takes_The_Direction_Its_Line_Gives(string managerRules, bool isLeft, bool isRight)
    {
        var manager = BuildPageHandleList(false, managerRules: managerRules).GetSnapshot(At(172), 2)
                                                                             .Nodes.Single(n => n.Address == PageHandleListManager);

        Assert.Equal((isLeft, isRight), (manager.IsLeft, manager.IsRight));
    }

    [Fact]
    public void A_Field_Offers_Only_The_Display_Types_Its_Layout_Allows()
    {
        var tree = BuildPageHandleList(false);

        Assert.Equal(("Reference,Embed,Table,Value", "Reference,Embed,Value", "Value"),
                     (string.Join(",", tree.GetDisplayTypes("TestIndexPageManager", "Page Handles")),
                      string.Join(",", tree.GetDisplayTypes("TestBTreeParams", "Page Manager")),
                      string.Join(",", tree.GetDisplayTypes("TestPageHandle", "Previous Page Handle"))));
    }

    [Theory]
    [InlineData(165)]
    [InlineData(172)]
    public void A_Page_Handle_Another_Object_Also_Holds_Stays_Inside_The_List_Its_Origin_Is(ulong position)
    {
        var nodes = BuildPageHandleList(true).GetSnapshot(At(position), 2).Nodes;

        var handle = nodes.Single(n => n.Address == PageHandleListFirst);

        Assert.Equal((TraceTreeNodeType.EmbeddedObject, "Page Handles", 0), (handle.Type, handle.Field, handle.Index));
    }

    [Theory]
    [InlineData(165, "First Page Handle")]
    [InlineData(172, "First Page Handle,Last Page Handle")]
    [InlineData(185, "")]
    public void A_Second_Pointer_To_An_Origin_Object_Shows_Its_Own_Object_While_It_Differs_And_An_Empty_List_Head_Leads_Nowhere(
        ulong position,
        string fields)
    {
        const ulong Parameters = 0x1F4_0004_1000;
        const ulong PageManager = 0x1F4_0004_2000;
        const ulong First = 0x1F4_0004_3000;
        const ulong Second = 0x1F4_0004_4000;
        const ulong SecondBuffer = 0x1F4_0004_5000;

        byte[] empty = [.. BitConverter.GetBytes(PageManager + 0x20), .. BitConverter.GetBytes(PageManager + 0x20)];

        byte[] firstOnly = [.. BitConverter.GetBytes(First), .. BitConverter.GetBytes(First)];

        byte[] firstPage = [.. BitConverter.GetBytes(400), .. BitConverter.GetBytes((ushort)1)];

        byte[] secondPage = [.. BitConverter.GetBytes(401), .. BitConverter.GetBytes((ushort)1)];

        var store = MemoryHistoryStoreHelper.Build([Block(Iterator, 0x308, 140),
                                                    Block(Rowset, 0x110, 140),
                                                    Block(DataSetSession, 0x4C8, 140),
                                                    Block(RowScanner, 0xD78, 140),
                                                    Block(Parameters, 0x28, 140),
                                                    Block(PageManager, 0xC0, 140),
                                                    Block(First, 0xC0, 140),
                                                    Block(Second, 0xC0, 140),
                                                    Block(PageBuffer, 0x80, 140),
                                                    Block(SecondBuffer, 0x80, 140)],
                                                   [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                                                    (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                                                    (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                                                    (150, RowScanner + 0x20, BitConverter.GetBytes(Parameters)),
                                                    (150, Parameters + 0x10, BitConverter.GetBytes(PageManager)),
                                                    (150, PageManager + 0x20, empty),
                                                    (162, PageManager + 0x20, firstOnly),
                                                    (162, First + 0x18, BitConverter.GetBytes(PageBuffer)),
                                                    (162, PageBuffer + 0x70, firstPage),
                                                    (170, PageManager + 0x28, BitConverter.GetBytes(Second)),
                                                    (170, Second + 0x18, BitConverter.GetBytes(SecondBuffer)),
                                                    (170, SecondBuffer + 0x70, secondPage),
                                                    (175, PageManager + 0x20, BitConverter.GetBytes(Second)),
                                                    (182, PageManager + 0x20, empty)])
                                            .WithTestLayout("TestIndexRowScanner|B-Tree Parameters|0x20|8|*TestBTreeParams||",
                                                            "Size|TestBTreeParams|0x28",
                                                            "TestBTreeParams|Page Manager|0x10|8|*TestIndexPageManager||",
                                                            "Size|TestIndexPageManager|0xC0",
                                                            "TestIndexPageManager|First Page Handle|0x20|8|*TestPageHandle||",
                                                            "TestIndexPageManager|Last Page Handle|0x28|8|*TestPageHandle||");

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [Parameters] = "TestBTreeParams",
            [PageManager] = "TestIndexPageManager",
            [First] = "TestPageHandle",
            [Second] = "TestPageHandle",
            [PageBuffer] = "TestBuffer",
            [SecondBuffer] = "TestBuffer"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      .. FetchRules,
                                                      .. IndexRules,
                                                      "Field|TestIndexRowScanner|B-Tree Parameters|Embed,Container",
                                                      "Field|TestBTreeParams|Page Manager|Own,Right,Container",
                                                      "Field|TestIndexPageManager|First Page Handle|Own,Right,Container,Origin",
                                                      "Field|TestIndexPageManager|Last Page Handle|Own,Right,Container"]));

        var nodes = tree.GetSnapshot(At(position), 2).Nodes;

        var manager = nodes.Single(n => n.Address == PageManager);

        var handles = nodes.Where(n => n.Parent == manager.Key && n.Address != 0).OrderBy(n => n.Field).Select(n => n.Field);

        Assert.Equal(fields, string.Join(",", handles));
    }

    [Fact]
    public void A_Record_Line_With_A_Name_Shows_Its_Record_In_A_Row_Of_That_Name()
    {
        var nodes = BuildBTreeManager(rules: ["Record|TestBTreeManager|Buffer|Slot|Non-Leaf Record"]).GetSnapshot(At(170), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal(("Non-Leaf Record", "(1:400:111)"), (manager.Properties[0].Name, manager.Properties[0].Value));
    }

    [Theory]
    [InlineData(163, "")]
    [InlineData(165, "1:400:7")]
    [InlineData(171, "")]
    public void A_Probe_Row_After_The_Record_Holds_The_Record_A_Search_Last_Read_Until_It_Returns(ulong position, string probe)
    {
        var manager = BuildProbingBTreeManager().GetSnapshot(At(position), 2).Nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal(("Record", "Probe", probe, false),
                     (manager.Properties[0].Name, manager.Properties[1].Name, manager.Properties[1].Value, manager.Properties[1].IsData));
    }

    [Theory]
    [InlineData(true, "Record,Probe")]
    [InlineData(false, "Record")]
    public void A_Box_Has_A_Probe_Row_Only_When_A_Search_Reads_A_Record_For_It_During_The_Run(bool hasRecords, string expected)
    {
        var nodes = BuildProbingBTreeManager(hasRecords: hasRecords).GetSnapshot(At(150), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal(expected, string.Join(",", manager.Properties.Take(2).Select(p => p.Name)));
    }

    [Fact]
    public void A_Probe_Line_With_A_Name_Shows_The_Record_In_A_Row_Of_That_Name_That_Takes_Breakpoints()
    {
        var tree = BuildProbingBTreeManager(probeLine: "Probe|TestBTreeManager|PageRef::SearchPage|Non-Leaf Search");

        var nodes = tree.GetSnapshot(At(165), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal(("Non-Leaf Search", "1:400:7", "167,170"),
                     (manager.Properties[1].Name,
                      manager.Properties[1].Value,
                      string.Join(",", GetBreakpointHits(tree, nodes, manager, "Non-Leaf Search", At(165)).Select(p => p.Sequence))));
    }

    [Fact]
    public void A_Probe_Row_Can_Take_A_Breakpoint_Before_Its_Object_Is_Reached()
    {
        var tree = BuildProbingBTreeManager(managerFrom: 175);

        var nodes = tree.GetSnapshot(At(165), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal(0UL, manager.Address);

        Assert.Equal([At(164), At(167), At(170)], GetBreakpointHits(tree, nodes, manager, "Probe", At(160)));
    }

    [Fact]
    public void A_Search_Inside_A_Call_On_An_Object_With_Its_Own_Probe_Row_Shows_Only_On_That_Object()
    {
        var fetch = new TraceTreeStackCall(DataSetSession,
                                           "TestIndexSession",
                                           "GetRowByKeyValue",
                                           new TraceSpan(new TracePoint(At(155), 0), new TracePoint(At(190), 0), 4, 0, default));

        var seek = GetStackCall(BTreeManager, "TestBTreeManager", "Seek", 5);

        List<TracePageProbe> descent = [new(new TracePoint(At(164), 0), new RowIdentifier(1, 400, 7), SearchPageNode, 0),
                                        new(new TracePoint(At(170), 0), null, SearchPageNode, 0)];

        List<TracePageProbe> leaf = [new(new TracePoint(At(184), 0), new RowIdentifier(1, 418, 2), SearchPageNode, 1),
                                     new(new TracePoint(At(186), 0), null, SearchPageNode, 1)];

        List<TracePageProbe> GetProbes(TraceSpan span, Func<TraceSpan, bool> isClaimed)
            => span == seek.Span ? descent
               : span == fetch.Span ? [.. isClaimed(seek.Span) ? [] : descent, .. leaf]
               : [];

        var tree = BuildBTreeManager(calls: [],
                                     rules: ["Probe|TestIndexSession|PageRef::SearchPage", "Probe|TestBTreeManager|PageRef::SearchPage"],
                                     classCalls: isClass => [.. new[] { fetch, seek }.Where(c => isClass(c.ClassName))],
                                     getProbes: (span, _, isClaimed) => GetProbes(span, isClaimed));

        Assert.Equal([At(184), At(186)], tree.GetProbes(DataSetSession, "TestIndexSession").Select(p => p.Point.Position));

        Assert.Equal([At(164), At(170)], tree.GetProbes(BTreeManager, "TestBTreeManager").Select(p => p.Point.Position));
    }

    [Fact]
    public void Each_Probe_Change_Is_A_Step_On_The_Search_That_Read_It()
    {
        var steps = BuildProbingBTreeManager().GetProbeSteps([(BTreeManager, "TestBTreeManager")], At(150), At(200));

        Assert.Equal([(At(164), SearchPageNode), (At(167), SearchPageNode), (At(170), SearchPageNode)],
                     steps.Select(s => (s.Point.Position, s.ReplayNodeIndex)));
    }

    [Fact]
    public void A_Breakpoint_On_A_Probe_Row_Stops_At_Each_Record_The_Search_Reads_And_At_Its_Return()
    {
        var tree = BuildProbingBTreeManager();

        var nodes = tree.GetSnapshot(At(150), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal([At(164), At(167), At(170)], GetBreakpointHits(tree, nodes, manager, "Probe", At(150)));
    }

    [Theory]
    [InlineData(161, 0UL, false, "")]
    [InlineData(165, SearchInfo, false, "Yes")]
    [InlineData(180, SearchInfo, true, "")]
    public void A_Stack_Object_Shows_Under_The_Object_It_Was_Handed_To_And_Clears_Once_Its_Call_Returns(ulong position,
                                                                                                       ulong address,
                                                                                                       bool isIdle,
                                                                                                       string isKeyFound)
    {
        var nodes = BuildBTreeManager([new(BTreeManager, "Search", SearchInfo, At(162), At(172))]).GetSnapshot(At(position), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        var search = nodes.Single(n => n.Field == "Search");

        Assert.Equal((manager.Key, true, address, isIdle, isKeyFound),
                     (search.Parent,
                      search.IsEmbedded,
                      search.Address,
                      search.IdleRoot == search.Key,
                      search.Properties.Single(p => p.Name == "Is Key Found").Value));
    }

    [Fact]
    public void A_Stack_Object_Field_Is_Unused_When_No_Call_In_The_Run_Hands_The_Manager_One()
    {
        var nodes = BuildBTreeManager([new(BTreeManager, "Search", SearchInfo, At(130), At(140))]).GetSnapshot(At(165), 2).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        Assert.Equal((false, true), (nodes.Exists(n => n.Field == "Search"), manager.UnusedFields.Contains("Search")));
    }

    [Fact]
    public void A_Breakpoint_On_A_Cleared_Stack_Object_Watches_The_Memory_It_Had_In_Its_Call()
    {
        var tree = BuildBTreeManager([new(BTreeManager, "Search", SearchInfo, At(162), At(172))]);

        var nodes = tree.GetSnapshot(At(180), 2).Nodes;

        var search = nodes.Single(n => n.Field == "Search");

        var chain = new TraceTreeWatchMap(nodes).GetWatchChains(TraceTreeBreakpoint.Create(search, "Is Key Found", -1)).Single();

        Assert.Equal((SearchInfo + 0x15, 1), GetWatchAddress(tree, chain.Watches[0]));
    }

    [Fact]
    public void A_Breakpoint_On_A_Stack_Object_Field_Stops_Where_Each_Call_That_Hands_The_Owner_One_Changes_It()
    {
        var tree = BuildBTreeManager([new(BTreeManager, "Search", SearchInfo, At(162), At(172)),
                                      new(BTreeManager, "Search", SecondSearchInfo, At(176), At(186))]);

        var nodes = tree.GetSnapshot(At(161), 2).Nodes;

        var search = nodes.Single(n => n.Field == "Search");

        Assert.Equal([At(164), At(178)], GetBreakpointHits(tree, nodes, search, "Is Key Found", At(161)));
    }

    [Fact]
    public void A_Breakpoint_On_A_Stack_Object_Is_The_Same_Breakpoint_When_Its_Address_Changes()
    {
        var tree = BuildBTreeManager([new(BTreeManager, "Search", SearchInfo, At(162), At(172)),
                                      new(BTreeManager, "Search", SecondSearchInfo, At(176), At(186))]);

        var (first, second) = (GetSearch(165), GetSearch(180));

        Assert.Equal((SearchInfo, SecondSearchInfo, true),
                     (first.Address,
                      second.Address,
                      TraceTreeBreakpoint.Create(first, "Is Key Found", -1) == TraceTreeBreakpoint.Create(second, "Is Key Found", -1)));

        TraceTreeSnapshotNode GetSearch(ulong at) => tree.GetSnapshot(At(at), 2).Nodes.Single(n => n.Field == "Search");
    }

    private static TraceTreeFields ShowArgument { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { [HandleRoot] = new HashSet<string> { "Argument 2" } },
            new Dictionary<string, IReadOnlySet<string>>());

    [Theory]
    [InlineData(161, false, "", "", "")]
    [InlineData(165, false, "0", "5", "")]
    [InlineData(172, false, "0", "5", "Searched Root")]
    [InlineData(180, true, "", "", "")]
    public void A_Call_Shows_In_The_Node_Of_Its_Object_With_Its_Arguments_And_Return_Value_And_Clears_Once_It_Returns(ulong position,
                                                                                                                  bool isIdle,
                                                                                                                  string mode,
                                                                                                                  string argument,
                                                                                                                  string status)
    {
        var nodes = BuildBTreeManager(calls: [GetHandleRoot(162, 172)], rules: CallRules).GetSnapshot(At(position), 2, ShowArgument).Nodes;

        var manager = nodes.Single(n => n.Name == "TestBTreeManager");

        var call = nodes.Single(n => n.Field == "Root");

        string GetValue(string name) => call.Properties.Single(p => p.Name == name).Value;

        Assert.Equal((manager.Key, true, isIdle, mode, argument, status),
                     (call.Parent,
                      call.IsEmbedded,
                      call.IdleRoot == call.Key,
                      GetValue("Traversal Mode"),
                      GetValue("Argument 2"),
                      GetValue("Status")));
    }

    [Theory]
    [InlineData(163, SearchInfo + 0x15, "Not Found")]
    [InlineData(165, SearchInfo + 0x15, "Found")]
    [InlineData(165, 0x1F4_0009_0000UL, "0x1F400090000")]
    public void A_Formatted_Pointer_Argument_Reads_The_Memory_It_Points_At_Or_Else_Shows_The_Address(ulong position,
                                                                                                   ulong pointer,
                                                                                                   string expected)
    {
        var call = GetHandleRoot(162, 172) with { Arguments = [new("1", "unsigned char &", pointer)] };

        string[] rules = ["Call|TestBTreeManager|Root|TestBTreeManager::HandleRoot",
                          "Parameter|TestBTreeManager::HandleRoot|1|Key Status|{0:byte:names[0=Not Found;1=Found]}",
                          "Field|TestBTreeManager::HandleRoot|Key Status|Value"];

        var nodes = BuildBTreeManager(calls: [call], rules: rules).GetSnapshot(At(position), 2).Nodes;

        Assert.Equal(expected, nodes.Single(n => n.Field == "Root").Properties.Single(p => p.Name == "Key Status").Value);
    }

    [Fact]
    public void A_Lock_Resource_Field_Reads_As_What_It_Locks()
    {
        var store = MemoryHistoryStoreHelper.Build([Block(Iterator, 0x308, 140)],
                                                   [(150, Iterator + LockResourceOffset, GetLockResourceBytes(6, 0x188, 0x1, 0x0))])
                                            .WithTestLayout($"TestFetchScan|Lock Resource|0x{LockResourceOffset:X}|16|LockResource||");

        var tree = TraceTree.Build(new FakeTraceRepository(store) { Constructions = [Construct(Iterator, "TestFetchScan", 140)] },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, "Field|TestFetchScan|Lock Resource|Value"]));

        var scan = tree.GetSnapshot(At(160), 2).Nodes.Single(n => n.Name == "TestFetchScan");

        Assert.Equal("Page (1:392)", scan.Properties.Single(p => p.Name == "Lock Resource").Value);
    }

    [Fact]
    public void A_Display_Field_Marks_Its_Property_As_The_One_To_Display()
    {
        var store = MemoryHistoryStoreHelper.Build([Block(Iterator, 0x308, 140)],
                                                   [(150, Iterator + LockResourceOffset, GetLockResourceBytes(6, 0x188, 0x1, 0x0)),
                                                    (150, Iterator + 0x100, BitConverter.GetBytes(7L))])
                                            .WithTestLayout($"TestFetchScan|Lock Resource|0x{LockResourceOffset:X}|16|LockResource||",
                                                            "TestFetchScan|Row Count|0x100|8|Number||");

        var tree = TraceTree.Build(new FakeTraceRepository(store) { Constructions = [Construct(Iterator, "TestFetchScan", 140)] },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      "Field|TestFetchScan|Lock Resource|Value,Display",
                                                      "Field|TestFetchScan|Row Count|Value"]));

        var scan = tree.GetSnapshot(At(160), 2).Nodes.Single(n => n.Name == "TestFetchScan");

        Assert.Equal("Lock Resource:True,Row Count:False", string.Join(",", scan.Properties.Select(p => $"{p.Name}:{p.IsDisplay}")));
    }

    [Theory]
    [InlineData(160, "0:0x1F400A00000,1:0x1F400A01000")]
    [InlineData(170, "0:0x1F400A01000")]
    public void A_Linked_List_Field_Lists_Its_Objects_In_Link_Order_Until_A_Link_Comes_Back_To_The_Field(ulong position,
                                                                                                         string expected)
    {
        const ulong First = 0x1F4_00A0_0000;

        const ulong Second = 0x1F4_00A0_1000;

        const int Head = 0x100;

        const int Next = 0x08;

        var store = MemoryHistoryStoreHelper.Build([Block(Iterator, 0x308, 140), Block(First, 0x40, 140), Block(Second, 0x40, 140)],
                                                   [(150, Iterator + Head, BitConverter.GetBytes(First + Next)),
                                                    (150, First + Next, BitConverter.GetBytes(Second + Next)),
                                                    (150, Second + Next, BitConverter.GetBytes(Iterator + Head)),
                                                    (165, Iterator + Head, BitConverter.GetBytes(Second + Next))])
                                            .WithTestLayout($"TestFetchScan|Listed Owners|0x{Head:X}|8|*TestListedOwner(Next Owner)||",
                                                            $"TestListedOwner|Next Owner|0x{Next:X}|8|Pointer||");

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => a is First or Second ? "TestListedOwner" : null,
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules, "Field|TestFetchScan|Listed Owners|On"]));

        var owners = tree.GetSnapshot(At(position), 2).Nodes.Where(n => n.Field == "Listed Owners" && n.Address != 0).OrderBy(n => n.Index);

        Assert.Equal(expected, string.Join(",", owners.Select(n => $"{n.Index}:0x{n.Address:X}")));
    }

    [Fact]
    public void A_Call_Argument_That_Points_To_A_Lock_Resource_Reads_As_What_It_Locks()
    {
        const string Lock = "TestFetchScan::Lock";

        var store = Build([Block(Iterator, 0x308, 140), Block(LockResource, 0x10, 140)],
                          [(150, Iterator + 0x2F8, BitConverter.GetBytes(1)),
                           (150, LockResource, GetLockResourceBytes(9, 0x4A21, 0x2B0001, 0x0))]);

        var call = new TraceTreeCall(Iterator,
                                     Lock,
                                     new TracePoint(At(162), 0),
                                     new TracePoint(At(172), 0),
                                     [new("1", "LockRes const *", LockResource)],
                                     null);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                       CallMap = GetCallMap([call])
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      $"Call|TestFetchScan|Lock|{Lock}",
                                                      $"Parameter|{Lock}|1|Resource",
                                                      $"Field|{Lock}|Resource|Value"]));

        var node = tree.GetSnapshot(At(165), 2).Nodes.Single(n => n.Field == "Lock");

        Assert.Equal("RID (1:18977:43)", node.Properties.Single(p => p.Name == "Resource").Value);
    }

    [Fact]
    public void A_Call_Box_Is_Marked_As_A_Call_With_The_Call_Tree_Node_Of_Its_Call()
    {
        const string Lock = "TestFetchScan::Lock";

        var store = Build([Block(Iterator, 0x308, 140), Block(LockResource, 0x10, 140)],
                          [(150, Iterator + 0x2F8, BitConverter.GetBytes(1))]);

        var call = new TraceTreeCall(Iterator,
                                     Lock,
                                     new TracePoint(At(162), 0),
                                     new TracePoint(At(172), 0),
                                     [new("1", "LockRes const *", LockResource)],
                                     null)
        {
            ReplayNodeIndex = 7
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                       CallMap = GetCallMap([call])
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      $"Call|TestFetchScan|Lock|{Lock}",
                                                      $"Parameter|{Lock}|1|Resource",
                                                      $"Field|{Lock}|Resource|Value"]));

        var nodes = tree.GetSnapshot(At(165), 2).Nodes;

        var box = nodes.Single(n => n.Field == "Lock");

        var owner = nodes.Single(n => n.Key == box.Parent);

        Assert.Equal((true, 7, false, -1), (box.IsCall, box.CallReplayNodeIndex, owner.IsCall, owner.CallReplayNodeIndex));
    }

    [Fact]
    public void A_Display_Field_Marks_A_Call_Argument_As_The_One_To_Display()
    {
        const string Lock = "TestFetchScan::Lock";

        var store = Build([Block(Iterator, 0x308, 140), Block(LockResource, 0x10, 140)],
                          [(150, Iterator + 0x2F8, BitConverter.GetBytes(1))]);

        var call = new TraceTreeCall(Iterator,
                                     Lock,
                                     new TracePoint(At(162), 0),
                                     new TracePoint(At(172), 0),
                                     [new("1", "LockRes const *", LockResource)],
                                     null);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                       CallMap = GetCallMap([call])
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      $"Call|TestFetchScan|Lock|{Lock}",
                                                      $"Parameter|{Lock}|1|Resource",
                                                      $"Field|{Lock}|Resource|Value,Display"]));

        var box = tree.GetSnapshot(At(165), 2).Nodes.Single(n => n.Field == "Lock");

        Assert.True(box.Properties.Single(p => p.Name == "Resource").IsDisplay);
    }

    [Theory]
    [InlineData("Status", "172,186")]
    [InlineData("Traversal Mode", "162,176")]
    public void A_Breakpoint_On_A_Call_Row_Stops_Where_Each_Call_Returns_Its_Value_Or_Starts_With_Its_Argument(string field,
                                                                                                             string expected)
    {
        var tree = BuildBTreeManager(calls: [GetHandleRoot(162, 172), GetHandleRoot(176, 186)], rules: CallRules);

        var nodes = tree.GetSnapshot(At(161), 2).Nodes;

        var call = nodes.Single(n => n.Field == "Root");

        Assert.Equal(expected, string.Join(",", GetBreakpointHits(tree, nodes, call, field, At(161)).Select(p => p.Sequence)));
    }

    [Theory]
    [InlineData("Status", "172")]
    [InlineData("Traversal Mode", "162")]
    public void A_Breakpoint_On_A_Call_Row_Passes_Calls_That_Leave_It_Blank(string field, string expected)
    {
        var blank = new TraceTreeCall(BTreeManager, HandleRoot, new TracePoint(At(176), 0), new TracePoint(At(186), 0), [], null);

        var tree = BuildBTreeManager(calls: [GetHandleRoot(162, 172), blank], rules: CallRules);

        var nodes = tree.GetSnapshot(At(161), 2).Nodes;

        var call = nodes.Single(n => n.Field == "Root");

        Assert.Equal(expected, string.Join(",", GetBreakpointHits(tree, nodes, call, field, At(161)).Select(p => p.Sequence)));
    }

    [Fact]
    public void A_Breakpoint_On_A_Call_Row_Stops_Only_At_Calls_On_The_Object_Its_Box_Belongs_To()
    {
        const string Lock = "TestFetchScan::Lock";

        const ulong OtherIterator = 0x1F4_0007_0000;

        var store = Build([Block(Iterator, 0x308, 140), Block(OtherIterator, 0x308, 140)],
                          [(150, Iterator + 0x2F8, BitConverter.GetBytes(1)), (150, OtherIterator + 0x2F8, BitConverter.GetBytes(1))]);

        List<TraceTreeCall> calls =
        [
            new(Iterator, Lock, new TracePoint(At(162), 0), new TracePoint(At(172), 0), [new("1", "int", 3)], null),
            new(OtherIterator, Lock, new TracePoint(At(176), 0), new TracePoint(At(186), 0), [new("1", "int", 4)], null)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [Construct(Iterator, "TestFetchScan", 140),
                                                        Construct(OtherIterator, "TestFetchScan", 140)],
                                       CallMap = GetCallMap(calls)
                                   },
                                   Compile,
                                   GetRunStages(),
                                   definition: Rules([.. RunStageRules,
                                                      $"Call|TestFetchScan|Lock|{Lock}",
                                                      $"Parameter|{Lock}|1|Mode",
                                                      $"Field|{Lock}|Mode|Value"]));

        var nodes = tree.GetSnapshot(At(161), 2).Nodes;

        var (first, second) = (GetLock(Iterator), GetLock(OtherIterator));

        Assert.Equal((false, "162"),
                     (TraceTreeBreakpoint.Create(first, "Mode", -1) == TraceTreeBreakpoint.Create(second, "Mode", -1),
                      string.Join(",", GetBreakpointHits(tree, nodes, first, "Mode", At(161)).Select(p => p.Sequence))));

        TraceTreeSnapshotNode GetLock(ulong owner) => nodes.Single(n => n.Field == "Lock" && n.Parent == (long)owner);
    }

    [Fact]
    public void A_Breakpoint_On_A_Call_Box_Stops_Where_Each_Call_Starts_And_Returns()
    {
        var tree = BuildBTreeManager(calls: [GetHandleRoot(162, 172), GetHandleRoot(176, 186)], rules: CallRules);

        var nodes = tree.GetSnapshot(At(161), 2).Nodes;

        var call = nodes.Single(n => n.Field == "Root");

        Assert.Equal([At(162), At(172), At(176), At(186)],
                     GetBreakpointHits(tree, nodes, TraceTreeBreakpoint.Create(call, TraceTreeBreakpointType.Object), At(161)));
    }

    [Theory]
    [InlineData("", "", "Traversal Mode,Status")]
    [InlineData("Argument 2", "", "Traversal Mode,Argument 2,Status")]
    [InlineData("", "Traversal Mode", "Status")]
    [InlineData("", "Traversal Mode,Status", "")]
    public void A_Call_Node_Holds_The_Rows_That_Are_On_And_Has_No_Node_When_None_Are(string shown, string hidden, string expected)
    {
        static Dictionary<string, IReadOnlySet<string>> GetFields(string names)
            => new() { [HandleRoot] = names.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet() };

        var nodes = BuildBTreeManager(calls: [GetHandleRoot(162, 172)], rules: CallRules)
                    .GetSnapshot(At(165), 2, new TraceTreeFields(GetFields(shown), GetFields(hidden)))
                    .Nodes;

        Assert.Equal(expected, string.Join(",", nodes.Where(n => n.Field == "Root").SelectMany(n => n.Properties).Select(p => p.Name)));
    }

    [Theory]
    [InlineData(true, "Root")]
    [InlineData(false, "HandleRoot")]
    public void A_Call_Is_Named_By_Its_Call_Line_Or_Else_By_Its_Method_Name(bool hasCallLine, string expected)
    {
        var rules = CallRules.Where(r => hasCallLine || !r.StartsWith("Call|", StringComparison.Ordinal)).ToArray();

        var tree = BuildBTreeManager(calls: [GetHandleRoot(162, 172)], rules: rules);

        Assert.Equal((expected, expected),
                     (tree.GetSnapshot(At(165), 2).Nodes.Single(n => n.LayoutClass == HandleRoot).Field,
                      tree.GetCallFields("TestBTreeManager").Single(c => c.Function == HandleRoot).Field));
    }

    [Fact]
    public void A_Caller_Call_Is_Named_By_Its_Caller_Call_Line()
    {
        const string LockFunction = "TestBTreeManager::lck_testInternal";

        var tree = BuildBTreeManager(calls: [new TraceTreeCall(BTreeManager,
                                                               LockFunction,
                                                               new TracePoint(At(162), 0),
                                                               new TracePoint(At(172), 0),
                                                               [],
                                                               null)],
                                     rules: ["Caller Call|*lck_test*|Test Lock"]);

        Assert.Equal("Test Lock", tree.GetCallFields("TestBTreeManager").Single(c => c.Function == LockFunction).Field);
    }

    [Fact]
    public void A_Class_Lists_Its_Calls_With_Their_Arguments_And_Return_Apart_From_Its_Fields()
    {
        var tree = BuildBTreeManager(calls: [GetHandleRoot(162, 172)], rules: CallRules);

        var call = tree.GetCallChoices("TestBTreeManager").Single();

        Assert.Equal(("Root",
                      HandleRoot,
                      "Traversal Mode:True,Argument 2:False",
                      "Status:True",
                      false,
                      "Traversal Mode:True,Argument 2:False,Status:True"),
                     (call.Field,
                      call.Function,
                      string.Join(",", call.Arguments.Select(a => $"{a.Name}:{a.IsDefault}")),
                      $"{call.Return?.Name}:{call.Return?.IsDefault}",
                      tree.GetFieldChoices("TestBTreeManager", 2).Any(c => c.Name == "Root"),
                      string.Join(",", tree.GetFieldChoices(HandleRoot, 2).Select(c => $"{c.Name}:{c.IsDefault}"))));
    }

    [Fact]
    public void A_Call_Node_Is_Measured_For_The_Longest_Value_Of_Its_Calls_Before_The_First_Call_Starts()
    {
        TraceTreeCall[] calls = [GetHandleRoot(166, 170) with { Arguments = [new("2", "int", 12345)] },
                                 GetHandleRoot(171, 174) with { Arguments = [new("2", "int", 1)] }];

        var nodes = BuildBTreeManager(calls: [.. calls], rules: CallRules).GetSnapshot(At(161), 2, ShowArgument).Nodes;

        var argument = nodes.Single(n => n.Field == "Root").Properties.Single(p => p.Name == "Argument 2");

        Assert.Equal((string.Empty, "12345".Length), (argument.Value, argument.MaximumLength));
    }

    [Fact]
    public void The_Current_Calls_Of_An_Object_Are_The_Calls_On_It_From_Its_Own_Classes_Outermost_First()
    {
        List<TraceTreeStackCall> stack = [GetStackCall(BTreeManager, "TestBTreeManager", "Find", 0),
                                          GetStackCall(BTreeManager, "TestBTreeManager", "HandleRoot", 1),
                                          GetStackCall(BTreeManager, "TestRowset", "Fetch", 2),
                                          GetStackCall(Rowset, "TestBTreeManager", "Search", 3)];

        var tree = BuildBTreeManager(calls: [], stack: p => p == At(165) ? stack : []);

        string GetCalls(ulong address, string className, ulong position)
            => string.Join(" ", tree.GetCurrentCalls(address, className, At(position))
                                    .Select(c => $"{c.MethodName}:{c.Span.ReplayNodeIndex}"));

        Assert.Equal(("Find:0 HandleRoot:1", "", ""),
                     (GetCalls(BTreeManager, "TestBTreeManager", 165),
                      GetCalls(BTreeManager, "TestBTreeManager", 170),
                      GetCalls(DataSetSession, "TestIndexSession", 165)));
    }

    [Fact]
    public void A_Box_Showing_Its_Current_Calls_Return_Has_It_Once_The_Call_Returns()
    {
        var running = GetStackCall(BTreeManager, "TestBTreeManager", "HandleRoot", 1) with
        {
            Span = new TraceSpan(new TracePoint(At(162), 0), new TracePoint(At(172), 0), 1, 0, default),
            Function = HandleRoot
        };

        var tree = BuildBTreeManager(calls: [GetHandleRoot(162, 172)],
                                     rules: CallRules,
                                     stack: p => At(162) <= p && p <= At(172) ? [running] : []);

        var shown = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                        {
                                            ["TestBTreeManager"] = new HashSet<string> { TraceTreeFields.CurrentCallReturnField }
                                        },
                                        new Dictionary<string, IReadOnlySet<string>>());

        string? GetReturn(ulong position, TraceTreeFields fields)
            => tree.GetSnapshot(At(position), 2, fields).Nodes.Single(n => n.Address == BTreeManager).CurrentCallReturn;

        Assert.Equal((string.Empty, "Searched Root", (string?)null),
                     (GetReturn(165, shown), GetReturn(172, shown), GetReturn(172, TraceTreeFields.Default)));
    }

    [Fact]
    public void A_Breakpoint_On_A_Current_Call_Return_Stops_Where_Each_Call_On_The_Object_Returns_A_Value()
    {
        var tree = BuildReturningBTreeManager();

        var nodes = tree.GetSnapshot(At(165), 2, ShowCurrentCallReturn).Nodes;

        var manager = nodes.Single(n => n.Address == BTreeManager);

        Assert.Equal([At(172), At(186)], GetBreakpointHits(tree, nodes, manager, TraceTreeFields.CurrentCallReturnField, At(160)));
    }

    [Fact]
    public void Each_Return_Of_A_Call_On_The_Object_With_A_Value_Is_A_Step_On_Its_Current_Call_Return()
    {
        var steps = BuildReturningBTreeManager().GetCallReturnSteps([(BTreeManager, "TestBTreeManager")], At(150), At(200));

        Assert.Equal([At(172), At(186)], steps.Select(s => s.Point.Position));
    }

    [Theory]
    [InlineData(165, 172, true)]
    [InlineData(172, 180, false)]
    [InlineData(180, 186, true)]
    [InlineData(186, 200, false)]
    public void A_Current_Call_Return_Changes_Where_A_Call_On_The_Object_Returns_A_Value(ulong after, ulong to, bool isChanged)
    {
        var tree = BuildReturningBTreeManager();

        var frame = tree.GetSnapshot(At(165), 2, ShowCurrentCallReturn).Nodes.Single(n => n.Address == BTreeManager).CurrentCallWatch!;

        Assert.Equal(isChanged, tree.IsCallReturned(frame, At(after), At(to)));
    }

    [Fact]
    public void A_Call_Through_An_Interface_Inside_An_Object_Or_From_A_Class_Derived_From_It_Is_A_Call_On_The_Object()
    {
        List<TraceTreeStackCall> stack = [GetStackCall(Rowset + 0x70, "TestRowset", "FetchNextRow", 0),
                                          GetStackCall(Rowset + 0x110, "TestRowset", "Release", 1),
                                          GetStackCall(DataSetSession, "TestIndexSession", "StartScan", 2)];

        var tree = BuildBTreeManager(calls: [], stack: _ => stack);

        Assert.Equal(("FetchNextRow", "StartScan"),
                     (string.Join(" ", tree.GetCurrentCalls(Rowset, "TestRowset", At(165)).Select(c => c.MethodName)),
                      string.Join(" ", tree.GetCurrentCalls(DataSetSession, "TestDataSetSession", At(165)).Select(c => c.MethodName))));
    }

    [Fact]
    public void The_Nearest_Call_Of_An_Object_Is_Its_Last_Call_Since_It_Was_Created_Or_Else_Its_First_Call_To_Come()
    {
        TraceTreeStackCall Call(ulong instance, string methodName, ulong from, int replayNodeIndex)
            => new(instance,
                   "TestBTreeManager",
                   methodName,
                   new TraceSpan(new TracePoint(At(from), 0), new TracePoint(At(from + 1), 0), replayNodeIndex, 0, default));

        List<TraceTreeStackCall> calls = [Call(BTreeManager, "Seek", 175, 3),
                                          Call(BTreeManager, "Find", 150, 0),
                                          Call(BTreeManager, "Release", 130, 4),
                                          Call(Rowset, "Fetch", 158, 2),
                                          Call(BTreeManager + 0x10, "HandleRoot", 155, 1)];

        var tree = BuildBTreeManager(calls: [], classCalls: isClass => isClass("TestBTreeManager") ? calls : []);

        string GetNearest(ulong address, string className, ulong position)
            => tree.GetNearestCall(address, className, At(position)) is { } call ? $"{call.MethodName}:{call.Span.ReplayNodeIndex}" : "";

        Assert.Equal(("Find:0", "HandleRoot:1", "Seek:3", ""),
                     (GetNearest(BTreeManager, "TestBTreeManager", 145),
                      GetNearest(BTreeManager, "TestBTreeManager", 160),
                      GetNearest(BTreeManager, "TestBTreeManager", 180),
                      GetNearest(DataSetSession, "TestIndexSession", 160)));
    }

    [Fact]
    public void A_Current_Call_Line_Turns_The_Call_Bar_On_For_Classes_Matching_Its_Pattern_And_The_Classes_Derived_From_Them()
    {
        var tree = BuildBTreeManager(calls: [], rules: ["Current Call|TestBTree*", "Current Call|TestDataSetSession"]);

        Assert.Equal((true, true, false),
                     (tree.IsCurrentCallOn("TestBTreeManager"),
                      tree.IsCurrentCallOn("TestIndexSession"),
                      tree.IsCurrentCallOn("TestRowset")));
    }

    [Fact]
    public void A_Summary_Line_Starts_Boxes_As_A_Summary_For_Classes_Matching_Its_Pattern_And_The_Classes_Derived_From_Them()
    {
        var tree = BuildBTreeManager(calls: [], rules: ["Summary|TestBTree*", "Summary|TestDataSetSession"]);

        Assert.Equal((true, true, false),
                     (tree.IsSummary("TestBTreeManager", TraceTreeTemplateLayer.Empty),
                      tree.IsSummary("TestIndexSession", TraceTreeTemplateLayer.Empty),
                      tree.IsSummary("TestRowset", TraceTreeTemplateLayer.Empty)));
    }

    [Fact]
    public void A_Template_Summary_Rule_Starts_Boxes_Of_Matching_Classes_As_A_Summary_Unless_A_Template_Expands_Them()
    {
        var tree = BuildBTreeManager(calls: [], rules: ["Summary|TestRowset"]);

        var summary = GetTemplateLayer("Summary|TestBTree*", "Expand|TestRowset");

        var expanded = GetTemplateLayer("Summary|*", "Expand|TestDataSetSession");

        Assert.Equal((false, true, false, true, false),
                     (tree.IsSummary("TestBTreeManager", TraceTreeTemplateLayer.Empty),
                      tree.IsSummary("TestBTreeManager", summary),
                      tree.IsSummary("TestIndexSession", expanded),
                      tree.IsSummary("TestRowset", TraceTreeTemplateLayer.Empty),
                      tree.IsSummary("TestRowset", summary)));
    }

    [Fact]
    public void The_Call_Chains_Of_A_Class_Are_Its_Calls_With_The_Calls_That_Enclose_Them_On_The_Same_Object()
    {
        List<List<TraceTreeStackCall>> nested = [[GetStackCall(BTreeManager, "TestBTreeManager", "Find", 0)],
                                                 [GetStackCall(BTreeManager, "TestBTreeManager", "Find", 0),
                                                  GetStackCall(BTreeManager + 0x10, "TestBTreeManager", "HandleRoot", 1)],
                                                 [GetStackCall(BTreeManager, "TestBTreeManager", "Find", 0),
                                                  GetStackCall(Rowset + 0x70, "TestBTreeManager", "Search", 2)],
                                                 [GetStackCall(BTreeManager + 0x10, "TestBTreeManager", "Find", 3)]];

        var tree = BuildBTreeManager(calls: [], nested: (_, _, isClass) => isClass("TestBTreeManager") ? nested : []);

        string GetChains(string className) => string.Join("; ", tree.GetCallChains(className, 2).Select(c => string.Join(" ", c)));

        Assert.Equal(("Find; Find HandleRoot; Search", ""), (GetChains("TestBTreeManager"), GetChains("TestRowset")));
    }

    [Theory]
    [InlineData(SqlDbType.Int, "1000")]
    [InlineData(SqlDbType.NVarChar, "0x00000000000003E8")]
    public void A_Key_Held_In_A_Field_Reads_As_The_First_Key_Column_When_Its_Type_Has_A_Fixed_Length(SqlDbType type, string expected)
    {
        var keyType = new TypeInfo { DataType = type, MaxLength = sizeof(int) };

        var tree = BuildBTreeManager([new(BTreeManager, "Search", SearchInfo, At(162), At(172))],
                                     schema: GetKeySchema(keyType),
                                     rules: ["Field|TestSearchInfo|Key|Value", "Key Value|TestSearchInfo|Key|TestIndexSession|HoBt Id"]);

        var search = tree.GetSnapshot(At(165), 2).Nodes.Single(n => n.Field == "Search");

        Assert.Equal(expected, search.Properties.Single(p => p.Name == "Key").Value);
    }

    [Fact]
    public void A_Key_Value_Node_Shows_The_Type_Of_The_Key_Column()
    {
        var keyType = new TypeInfo { DataType = SqlDbType.Int, MaxLength = sizeof(int) };

        var nodes = BuildKeyRange(GetKeySchema(keyType)).GetSnapshot(At(160), 1).Nodes;

        Assert.Equal(("int", null),
                     (nodes.Single(n => n.Address == Bindings).ValueType, nodes.Single(n => n.Address == Bindings + 0x100).ValueType));
    }

    private static List<TracePosition> GetBreakpointHits(TraceTree tree,
                                                         List<TraceTreeSnapshotNode> nodes,
                                                         TraceTreeSnapshotNode node,
                                                         string field,
                                                         TracePosition at)
        => GetBreakpointHits(tree, nodes, TraceTreeBreakpoint.Create(node, field, -1), at);

    private static List<TracePosition> GetBreakpointHits(TraceTree tree,
                                                         List<TraceTreeSnapshotNode> nodes,
                                                         TraceTreeBreakpoint breakpoint,
                                                         TracePosition at)
    {
        var paths = new TraceTreeWatchMap(nodes).GetWatchChains(breakpoint)
                                                .Select(c => tree.GetWatchPath(c, at))
                                                .OfType<TraceTreeWatchPath>()
                                                .ToList();

        return [.. tree.GetHits(paths, at, At(200)).Select(h => h.Point.Position)];
    }

    private static TraceTreeCall GetHandleRoot(ulong from, ulong to)
        => new(BTreeManager,
               HandleRoot,
               new TracePoint(At(from), 0),
               new TracePoint(At(to), 0),
               [new("1", "int", 0), new("2", "int", 5)],
               new("Return", "int", 2));

    private static byte[] GetLockResourceBytes(byte resourceType, uint resource0, uint resource1, uint resource2)
        => [.. BitConverter.GetBytes(resource0),
            .. BitConverter.GetBytes(resource1),
            .. BitConverter.GetBytes(resource2),
            .. BitConverter.GetBytes((ushort)5),
            resourceType,
            0];

    private static TraceTree BuildBTreeManager(List<TraceTreeLocal>? locals = null,
                                               List<TraceTreeCall>? calls = null,
                                               SchemaProvider? schema = null,
                                               string[]? rules = null,
                                               Func<TracePosition, List<TraceTreeStackCall>>? stack = null,
                                               Func<TracePosition,
                                                    TracePosition,
                                                    Func<string, bool>,
                                                    List<List<TraceTreeStackCall>>>? nested = null,
                                               Func<Func<string, bool>, List<TraceTreeStackCall>>? classCalls = null,
                                               Func<TraceSpan, GlobPattern, Func<TraceSpan, bool>, List<TracePageProbe>>? getProbes = null,
                                               ulong managerFrom = 150)
    {
        const int Slot = 111;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x4C8, 140),
                           Block(BTreeManager, 0x178, 140),
                           Block(PageBuffer, 0x80, 140),
                           Block(SearchInfo, 0x50, 162, 172),
                           Block(SecondSearchInfo, 0x50, 176, 186)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (managerFrom, DataSetSession + 0x338, BitConverter.GetBytes(BTreeManager)),
                           (150, DataSetSession + 0x1B8, BitConverter.GetBytes(BindingsHoBtId)),
                           (150, BTreeManager + 0x30, BitConverter.GetBytes(-1)),
                           (150, PageBuffer + 0x70, [.. BitConverter.GetBytes(400), .. BitConverter.GetBytes((ushort)1)]),
                           (165, BTreeManager + 0x18, BitConverter.GetBytes(PageBuffer)),
                           (165, BTreeManager + 0x30, BitConverter.GetBytes(Slot)),
                           (162, SearchInfo, new byte[0x50]),
                           (164, SearchInfo + 0x15, [1]),
                           (164, SearchInfo + 0x38, BitConverter.GetBytes(1000L)),
                           (176, SecondSearchInfo, new byte[0x50]),
                           (178, SecondSearchInfo + 0x15, [1]),
                           (175, BTreeManager + 0x18, BitConverter.GetBytes(0UL)),
                           (175, BTreeManager + 0x30, BitConverter.GetBytes(-1))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [BTreeManager] = "TestBTreeManager"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetBufferRecordText = (a, slot, _) => a == PageBuffer && slot == Slot ? "(1:400:111)" : null,
                                   Schema = schema,
                                   GetProbes = getProbes,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)],
                                   Locals = locals ?? [],
                                   CallMap = calls is null ? TraceTreeCallMapHelper.Empty : GetCallMap(calls, stack, nested, classCalls)
                               },
                               Compile,
                               GetRunStages(),
                               definition: Rules([.. RunStageRules, .. FetchRules, .. IndexRules, .. LocalRules, .. rules ?? []]));
    }

    private const int SearchPageNode = 9;

    private static TraceTree BuildProbingBTreeManager(ulong managerFrom = 150,
                                                      bool hasRecords = true,
                                                      string probeLine = "Probe|TestBTreeManager|PageRef::SearchPage")
    {
        var seek = GetStackCall(BTreeManager, "TestBTreeManager", "Seek", 5);

        List<TracePageProbe> probes = hasRecords
            ? [new(new TracePoint(At(164), 0), new RowIdentifier(1, 400, 7), SearchPageNode, 0),
               new(new TracePoint(At(167), 0), new RowIdentifier(1, 400, 3), SearchPageNode, 0),
               new(new TracePoint(At(170), 0), null, SearchPageNode, 0)]
            : [new(new TracePoint(At(170), 0), null, SearchPageNode, 0)];

        return BuildBTreeManager(calls: [],
                                 rules: [probeLine],
                                 classCalls: _ => [seek],
                                 getProbes: (span, probe, _) => span == seek.Span && probe.Matches("PageRef::SearchPage") ? probes : [],
                                 managerFrom: managerFrom);
    }

    private static TraceTreeCallMap GetCallMap(List<TraceTreeCall> calls,
                                               Func<TracePosition, List<TraceTreeStackCall>>? stack = null,
                                               Func<TracePosition,
                                                    TracePosition,
                                                    Func<string, bool>,
                                                    List<List<TraceTreeStackCall>>>? nested = null,
                                               Func<Func<string, bool>, List<TraceTreeStackCall>>? classCalls = null)
        => new(c => [.. calls.Select(f => f.Function).Where(f => f.StartsWith($"{c}::", StringComparison.Ordinal)).Distinct()],
               f => calls.Find(c => c.Function == f) is { } call ? GetParameters(call) : [],
               f => calls.FindAll(c => c.Function == f),
               stack ?? (_ => []),
               nested ?? ((_, _, _) => []),
               classCalls ?? (_ => []));

    private static TraceTreeFields ShowCurrentCallReturn { get; } =
        new(new Dictionary<string, IReadOnlySet<string>>
            {
                ["TestBTreeManager"] = new HashSet<string> { TraceTreeFields.CurrentCallReturnField }
            },
            new Dictionary<string, IReadOnlySet<string>>());

    private static TraceTree BuildReturningBTreeManager()
    {
        TraceTreeStackCall GetCall(ulong instance, string function, ulong from, ulong to)
            => GetStackCall(instance, "TestBTreeManager", function.Split("::")[^1], 1) with
            {
                Span = new TraceSpan(new TracePoint(At(from), 0), new TracePoint(At(to), 0), 1, 0, default),
                Function = function
            };

        List<TraceTreeStackCall> calls = [GetCall(BTreeManager, HandleRoot, 162, 172),
                                          GetCall(BTreeManager, "TestBTreeManager::Release", 174, 176),
                                          GetCall(BTreeManager, HandleRoot, 180, 186),
                                          GetCall(Rowset, HandleRoot, 188, 190)];

        return BuildBTreeManager(calls: [GetHandleRoot(162, 172), GetHandleRoot(180, 186)],
                                 rules: CallRules,
                                 classCalls: isClass => [.. calls.Where(c => isClass(c.ClassName))]);
    }

    private static TraceTreeStackCall GetStackCall(ulong instance, string className, string methodName, int replayNodeIndex)
        => new(instance,
               className,
               methodName,
               new TraceSpan(new TracePoint(At(160), 0), new TracePoint(At(180), 0), replayNodeIndex, 0, default));

    private static List<string> GetParameters(TraceTreeCall call)
        => [.. call.Arguments.Select(a => a.Parameter), .. call.Return is { } returned ? new[] { returned.Parameter } : []];

    private static SchemaProvider GetKeySchema(TypeInfo keyType, CompressionType compression = CompressionType.None)
        => SchemaProviderHelper.Create([SchemaProviderHelper.Unit((long)BindingsHoBtId,
                                                                  (long)BindingsHoBtId,
                                                                  "KeyTable",
                                                                  compression: compression)],
                                       columnLayouts: [SchemaProviderHelper.KeyColumn((long)BindingsHoBtId, 1, keyType)]);

    private static TraceTree BuildKeyRange(SchemaProvider? schema = null, bool isRun = false, byte[]? key = null)
    {
        const ulong EndKey = Bindings + 0x100;

        var value = key ?? BitConverter.GetBytes(1000);

        const ulong Key = RuntimeValue;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x4C8, 140),
                           Block(RowScanner, 0xD78, 140),
                           Block(KeyRange, 0x20, 140),
                           Block(Bindings, 0x28, 140),
                           Block(EndKey, 0x28, 140),
                           Block(Key, 4, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (150, DataSetSession + 0x3C8, BitConverter.GetBytes(KeyRange)),
                           (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + 0x1B8, BitConverter.GetBytes(BindingsHoBtId)),
                           (155, RowScanner + 0x58, BitConverter.GetBytes(KeyRange)),
                           (150, RowScanner + 0xD20, [.. BitConverter.GetBytes(312), .. BitConverter.GetBytes((ushort)1)]),
                           (150, KeyRange + 0x08, BitConverter.GetBytes(Bindings)),
                           (150, KeyRange + 0x10, BitConverter.GetBytes(EndKey)),
                           (150, KeyRange + 0x18, [1]),
                           (150, Bindings + 0x08, BitConverter.GetBytes(1)),
                           (150, Bindings + 0x18, BitConverter.GetBytes(Key)),
                           (150, Bindings + 0x24, BitConverter.GetBytes((ushort)value.Length)),
                           (150, EndKey + 0x08, BitConverter.GetBytes(0)),
                           (150, EndKey + 0x18, BitConverter.GetBytes(Key)),
                           (150, EndKey + 0x24, BitConverter.GetBytes((ushort)4)),
                           (150, Key, value)]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [KeyRange] = "TestKeyRange",
            [Bindings] = "TestKeyBindings",
            [EndKey] = "TestKeyBindings"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Schema = schema,
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, .. FetchRules, .. IndexRules]));
    }

    [Fact]
    public void A_Variant_Load_Leads_To_The_Operand_After_Those_The_Stores_Write()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 3 * InstructionSize, 1), Block(Inputs, 0x10, 1),
                           Block(Name, 0x20, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (5, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(Inputs)),
                           (5, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(2)),
                           (5, Inputs, BitConverter.GetBytes(Name)),
                           (5, Inputs + 8, BitConverter.GetBytes(Constant)),
                           (5, GetInstruction(0), GetCode(LoadHandler, -1)),
                           (4, GetInstruction(1), GetCode(LoadHandler)),
                           (5, GetInstruction(1), GetCode(0)),
                           (5, GetInstruction(2), GetCode(StoreHandler, 1)),
                           (5, Name + 0x08, [1]),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Name] = "TestOperand", [Constant] = "TestConstantValue" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       GetSymbolText = a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ProgramRules));

        var snapshot = tree.GetSnapshot(At(10));

        TraceTreeSnapshotNode GetAt(ulong address) => snapshot.Nodes.Single(n => n.Address == address);

        ulong[] addresses = [GetInstruction(0), GetInstruction(1), GetInstruction(2)];

        var rows = string.Join("; ", addresses.Select(a => $"{GetAt(a).Title} | {GetAt(a).Detail}"));

        Assert.Equal(("GetDataFromXvar | Operand 1; End | ; SetMultData | TestOperand",
                      GetAt(GetInstruction(0)).Key,
                      GetAt(GetInstruction(2)).Key,
                      "Push 1,,Pop 1"),
                     (rows,
                      GetAt(Constant).Parent,
                      GetAt(Name).Parent,
                      string.Join(",", addresses.Select(a => GetAt(a).Stack))));
    }

    [Fact]
    public void A_Variant_Load_Leads_To_The_Operand_Its_Program_Marks_As_Direct()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 3 * InstructionSize, 1), Block(Inputs, 0x18, 1),
                           Block(Name, 0x20, 1), Block(Value, 0x58, 1), Block(Constant, 0x58, 1), Block(DirectOperands, 0x08, 1)],
                          [(5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (5, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(Inputs)),
                           (5, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(3)),
                           (5, Compiled + GetOffset("Expression", "Direct Operand Count"), BitConverter.GetBytes(1)),
                           (5, Compiled + GetOffset("Expression", "Direct Operand Bitmap"), BitConverter.GetBytes(DirectOperands)),
                           (5, DirectOperands, [0b100]),
                           (5, Inputs, BitConverter.GetBytes(Name)),
                           (5, Inputs + 8, BitConverter.GetBytes(Value)),
                           (5, Inputs + 0x10, BitConverter.GetBytes(Constant)),
                           (5, GetInstruction(0), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(1), GetCode(StoreHandler, 1)),
                           (5, Name + 0x08, [1]),
                           (5, Value + 0x30, BitConverter.GetBytes(0x138UL)),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Name] = "TestOperand",
            [Value] = "TestConstantValue",
            [Constant] = "TestConstantValue"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       GetSymbolText = a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ProgramRules));

        var snapshot = tree.GetSnapshot(At(10));

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal((load.Key, false),
                     (snapshot.Nodes.Single(n => n.Address == Constant).Parent,
                      snapshot.Nodes.Any(n => n.Address == Value && n.Parent == load.Key)));
    }

    [Fact]
    public void A_Branch_And_A_Jump_Show_The_Instruction_They_Go_To()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 4 * InstructionSize, 1), Block(Inputs, 0x10, 1),
                           Block(Name, 0x20, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (5, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(Inputs)),
                           (5, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(2)),
                           (5, Inputs, BitConverter.GetBytes(Name)),
                           (5, Inputs + 8, BitConverter.GetBytes(Constant)),
                           (5, GetInstruction(0), GetCode(LoadHandler, -1)),
                           (5, GetInstruction(1), GetCode(ContainsHandler, 1, target: 3)),
                           (5, GetInstruction(2), GetCode(StoreHandler, target: 3)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Name] = "TestOperand", [Constant] = "TestConstantValue" };

        Dictionary<ulong, string> symbols = new()
        {
            [LoadHandler] = "GetDataFromXvar",
            [ContainsHandler] = "BranchPopXcXcBl",
            [StoreHandler] = "ESJump"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       GetSymbolText = symbols.GetValueOrDefault,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules([.. ProgramRules, .. JumpRules]));

        var snapshot = tree.GetSnapshot(At(10));

        string GetDetail(ulong address) => snapshot.Nodes.Single(n => n.Address == address).Detail;

        Assert.Equal((false, "true → 3", "→ 3"),
                     (GetDetail(GetInstruction(0)).Contains('→'), GetDetail(GetInstruction(1)), GetDetail(GetInstruction(2))));
    }

    [Fact]
    public void Instructions_Appear_Under_Their_Compiled_Expression_As_They_Are_Written()
    {
        var handler = GetOffset("CXCodeInst", "Handler");

        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 3 * InstructionSize, 1)],
                          [(5, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
                           (10, GetInstruction(0) + handler, BitConverter.GetBytes(LoadHandler)),
                           (10, GetInstruction(0) + GetOffset("CXCodeInst", "Parameter 1"), BitConverter.GetBytes(3)),
                           (30, GetInstruction(1) + handler, BitConverter.GetBytes(StoreHandler)),
                           (40, Compiled + 0x20, [1])]);

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetSymbolText = a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null,
                                       Constructions = [Construct(Compiled, "CEsComp", 3)]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules(ProgramRules));

        string GetInstructions(ulong position)
            => string.Join("; ",
                           tree.GetSnapshot(At(position))
                               .Nodes
                               .Where(n => n.Parent == (long)Compiled)
                               .Select(n => $"{n.Title} | {n.Detail}"));

        const string load = "GetDataFromXvar | Operand 3";

        Assert.Equal((load, $"{load}; SetMultData | "), (GetInstructions(20), GetInstructions(35)));
    }

    [Fact]
    public void A_Shared_Column_Makes_Every_Column_Of_Its_List_A_Node()
    {
        const ulong OtherOutputs = Table;

        const ulong OtherColumns = ObjectName;

        var store = Build([Block(Top, 0xB0, 1), Block(Range, 0xB0, 1), Block(Inputs, 0x10, 1), Block(Outputs, 0x50, 1),
                           Block(Children, 0x10, 1), Block(Column, 0x70, 1), Block(Child, 0x70, 1), Block(OtherOutputs, 0x50, 1),
                           Block(OtherColumns, 0x10, 1)],
                          [(50, Top + 0x18, BitConverter.GetBytes(Inputs)),
                           (50, Inputs, BitConverter.GetBytes(Range)),
                           (50, Top + 0x30, BitConverter.GetBytes(Outputs)),
                           (50, Outputs + 0x08, BitConverter.GetBytes(2)),
                           (50, Outputs + 0x10, BitConverter.GetBytes(Children)),
                           (50, Children, BitConverter.GetBytes(Column)),
                           (50, Children + 8, BitConverter.GetBytes(Child)),
                           (50, Range + 0x30, BitConverter.GetBytes(OtherOutputs)),
                           (50, OtherOutputs + 0x08, BitConverter.GetBytes(1)),
                           (50, OtherOutputs + 0x10, BitConverter.GetBytes(OtherColumns)),
                           (50, OtherColumns, BitConverter.GetBytes(Column)),
                           (50, Column + 0x58, [1]),
                           (50, Child + 0x58, [2]),
                           (160, Top + 0x0C, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Top] = "TestPlanObject",
            [Range] = "TestOtherPlanObject",
            [Outputs] = "TestOutputs",
            [OtherOutputs] = "TestOutputs",
            [Column] = "TestColumnReference",
            [Child] = "TestColumnReference"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Top, "TestPlanObject", 50), Construct(Range, "TestOtherPlanObject", 50)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules("List|TestOutputs", "Embed|TestColumnReference"));

        var snapshot = tree.GetSnapshot(At(160));

        var shared = snapshot.Nodes.Single(n => n.Address == Column);

        var sibling = snapshot.Nodes.Single(n => n.Address == Child);

        var other = snapshot.Nodes.Single(n => n.Address == OtherOutputs);

        Assert.Equal((TraceTreeNodeType.LinkedObject, TraceTreeNodeType.LinkedObject, true),
                     (shared.Type, sibling.Type, other.Links.Contains(shared.Key)));
    }

    [Fact]
    public void A_Bound_Value_Whose_Reference_Is_Not_Shown_Hangs_From_What_Points_At_It()
    {
        var store = Build([Block(Iterator, 0x220, 140), Block(Inputs, 0x10, 140), Block(Value, 0x58, 140), Block(Column, 0x70, 1)],
                          [(150, Iterator + 0xD0, BitConverter.GetBytes(Inputs)),
                           (150, Inputs, BitConverter.GetBytes(Value)),
                           (150, Value + 0x40, BitConverter.GetBytes(Column)),
                           (2, Column + 0x08, [1])]);

        Dictionary<ulong, string> classes = new() { [Column] = "TestColumnReference" };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestProbeScan", 140), Construct(Value, "TestValue", 150)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules(RunStageRules));

        var value = GetNode(tree.GetSnapshot(At(160), 1), Value);

        Assert.Equal(((long)Iterator, "Probe Input Values"), (value.Parent, value.Field));
    }

    [Fact]
    public void A_Workfile_Page_Of_A_Hash_Table_Has_The_Address_Of_Its_Page()
    {
        var layout = TestLayout;

        var group = (ulong)layout.GetStructure("CQScanHash").Get("Build Partition Group").Offset;

        var store = Build([Block(Iterator, 0x220, 140), Block(PartitionGroup, 0x100, 140), Block(Partition, 0xD0, 140),
                           Block(WorkfilePage, 0x100, 140)],
                          [(150, Iterator + group, BitConverter.GetBytes(PartitionGroup)),
                           (150,
                            PartitionGroup + (ulong)layout.HashGroup.FirstPartitionField.Offset,
                            BitConverter.GetBytes(Partition + (ulong)layout.HashPartition.PreviousPartitionField.Offset)),
                           (150,
                            Partition + (ulong)layout.HashPartition.NextPartitionField.Offset,
                            BitConverter.GetBytes(PartitionGroup + (ulong)layout.HashGroup.LastPartitionField.Offset)),
                           (150, WorkfilePage + 0x60, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [PartitionGroup] = "CHashWorkfilePartitionGroup",
            [Partition] = TraceHashTableLayout.PartitionClass
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "CQScanHash", 140)]
                                   },
                                   Compile,
                                   [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules("Node|CQScanHash|Iterator|",
                                                     "Field|CQScanHash|Build Partition Group|Own,Right,Collapse,Container",
                                                     "Hash Table|CHashWorkfilePartitionGroup"));

        TraceHashBucket bucket = new(0, 0, [new TraceHashItem(0, [new TraceHashEntry(1, WorkfilePage + 0x60)])]);

        var key = new TraceHashPartitionKey(Partition, 0, 0, 0, 0, 0);

        tree.HashPartitions[key] = new TraceHashPartition(0, Partition, 1, 0, 0, 0, [], [bucket]);

        var page = tree.GetSnapshot(At(160), 1).Nodes.Single(n => n.Field == "Workfile Pages");

        Assert.Equal(WorkfilePage, page.Address);
    }

    [Fact]
    public void A_Bound_Value_Hangs_Under_The_Node_Of_Its_Reference()
    {
        var tree = BuildBoundOutput();

        var snapshot = tree.GetSnapshot(At(160));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((reference.Key, "Columns", "TestOutputs"),
                     (GetNode(snapshot, Value).Parent, reference.Field, snapshot.Nodes.Single(n => n.Key == reference.Parent).Name));
    }

    [Fact]
    public void A_Link_Back_To_The_Node_It_Hangs_From_Is_A_Connection_Not_A_Copy()
    {
        var snapshot = BuildBoundOutput().GetSnapshot(At(160));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((false, true),
                     (snapshot.Nodes.Any(n => n.Parent == reference.Key && n.Field == "Producer"), reference.Links.Contains((long)Top)));
    }

    [Fact]
    public void A_Value_Made_During_Compilation_Is_Not_A_Bound_Value()
    {
        var store = Build([Block(Compiled, 0x40, 1)], [(50, Compiled + 0x08, [1])]);

        var tree = BuildTree(store, [Construct(Compiled, "TestValue", 40)]);

        Assert.Empty(tree.Objects);
    }

    [Fact]
    public void A_Change_Is_Recorded_At_The_First_Write_Of_Its_Call()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(5, Expression + 0x40, [1]), (20, Expression + 0x40, [2])]);

        var tree = BuildTree(store, [Construct(Expression, "TestExpression", 3)]);

        Assert.Equal((At(5), true, false),
                     (tree.Changes[0].Point.Position, tree.GetLatestChange(At(10)) is not null, tree.GetLatestChange(At(4)) is not null));
    }

    [Fact]
    public void A_Position_After_The_Compile_Shows_The_End_Of_It()
        => Assert.Equal(At(100), BuildTree(Build([], []), []).GetSnapshot(At(500)).Position);

    private static TraceTree BuildBoundOutput(Dictionary<ulong, string>? names = null)
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Outputs, 0x50, 1), Block(Children, 0x10, 1), Block(Column, 0x70, 1),
                           Block(Value, 0x58, 140)],
                          [(50, Top + 0x30, BitConverter.GetBytes(Outputs)),
                           (50, Outputs + 0x08, BitConverter.GetBytes(1)),
                           (50, Outputs + 0x10, BitConverter.GetBytes(Children)),
                           (50, Children, BitConverter.GetBytes(Column)),
                           (50, Column + 0x30, BitConverter.GetBytes(Top)),
                           (150, Value + 0x40, BitConverter.GetBytes(Column)),
                           (160, Top + 0x0C, [1])]);

        Dictionary<ulong, string> classes = new() { [Top] = "TestPlanObject", [Outputs] = "TestOutputs", [Column] = "TestColumnReference" };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Top, "TestPlanObject", 50), Construct(Value, "TestValue", 150)],
                                   CallNames = names ?? []
                               },
                               Compile,
                               [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. RunStageRules, "List|TestOutputs", "Hide|Execution Setup|TestOutputs"]));
    }

    private static TraceTree BuildExecution(bool isVariant = false,
                                            bool hasInstructions = true,
                                            byte? fastEvaluation = null,
                                            bool ownsDirectValue = false,
                                            bool loadsOperand = false,
                                            byte? directSelect = null,
                                            List<(ulong Source,
                                                  ulong Target,
                                                  TracePosition Position,
                                                  string? Label)>? fills = null,
                                            string? rowBufferClass = null,
                                            bool isRun = false)
    {
        const ulong Statement = Top;

        const ulong QueryScan = Wrapper;

        const ulong ScanContext = Wrapped;

        List<(ulong Sequence, ulong Address, byte[] Bytes)> writes =
        [
            (50, Instructions + GetOffset("CXCodeInst", "Handler"), BitConverter.GetBytes(LoadHandler)),
            (50, Instructions + InstructionSize + GetOffset("CXCodeInst", "Handler"), BitConverter.GetBytes(StoreHandler)),
            (50, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(1)),
            (50, CompiledOperands, BitConverter.GetBytes(CompiledOperand)),
            (50, CompiledOperand + 0x08, [1]),
            (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
            (130, Executor + GetOffset("CEsExec", "Operand Values"), BitConverter.GetBytes(InputValues)),
            (155, Executor + GetOffset("CEsExec", "Current Instruction"), BitConverter.GetBytes(Instructions + InstructionSize)),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (145, InputValues, BitConverter.GetBytes(RuntimeValue)),
            (150, Iterator + GetOffset("CQScanRowsetNew", "Prefetch Manager.Prefetch Buffer"), BitConverter.GetBytes(RowBuffer)),
            (150, Iterator + GetOffset("CQScanRowsetNew", "Prefetch Manager.Row Bindings"), BitConverter.GetBytes(Bindings)),
            (150, Bindings + GetOffset("AccBindings", "Column Count"), BitConverter.GetBytes((ushort)1)),
            (150, Bindings + GetOffset("AccBindings", "Column Bindings"), BitConverter.GetBytes(Columns)),
            (150, Columns, GetFetchColumn()),
            (155, RowBuffer, GetVariant(0, 42)),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2]),
            (160, CompiledOperand + 0x08, [2])
        ];

        if (hasInstructions)
        {
            writes.Add((50, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)));
        }

        if (fastEvaluation is { } fast)
        {
            writes.AddRange([(50, Compiled + 0x80, [fast]),
                             (50, Compiled + 0x90, BitConverter.GetBytes(1)),
                             (50, Compiled + 0x98, BitConverter.GetBytes(FastFunctions)),
                             (50, FastFunctions, BitConverter.GetBytes(CompareHandler)),
                             (50, FastFunctions + 0x08, BitConverter.GetBytes(4))]);
        }

        if (isVariant || loadsOperand || isRun)
        {
            writes.AddRange([(50, Instructions + GetOffset("CXCodeInst", "Stack Change"), BitConverter.GetBytes(-1)),
                             (50, Instructions + GetOffset("CXCodeInst", "Parameter 1"), BitConverter.GetBytes(0))]);
        }

        if (isVariant)
        {
            writes.AddRange([(130, Executor + GetOffset("CEsExec", "Direct Values"), BitConverter.GetBytes(DirectValues)),
                             (145, DirectValues, BitConverter.GetBytes(RowBuffer))]);
        }
        else
        {
            writes.Add((145, RuntimeValue + 0x08, BitConverter.GetBytes(ownsDirectValue ? Range : RowBuffer)));
        }

        if (ownsDirectValue)
        {
            writes.AddRange([(130, Executor + GetOffset("CEsExec", "Direct Values"), BitConverter.GetBytes(DirectValues)),
                             (145, DirectValues, BitConverter.GetBytes(Range)),
                             (145, Range, GetVariant(0x38, 50))]);
        }

        if (directSelect is { } direct)
        {
            writes.AddRange([(130, Statement + 0xC0, BitConverter.GetBytes(QueryScan)),
                             (130, QueryScan + 0x58, BitConverter.GetBytes(ScanContext)),
                             (130, ScanContext + 0x3A, [direct])]);

            if (isRun)
            {
                writes.Add((150, QueryScan + 0xA0, BitConverter.GetBytes(Iterator)));
            }
        }

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Executor, 0x88, 1),
            Block(Compiled, fastEvaluation is null ? 0x80UL : 0xD0UL, 1),
            Block(Instructions, 0x40, 1),
            Block(CompiledOperands, 0x10, 1),
            Block(CompiledOperand, 0x40, 1),
            Block(InputValues, 0x10, 140),
            Block(DirectValues, 0x10, 140),
            Block(RuntimeValue, 0x10, 140),
            Block(Iterator, 0xE8, 140),
            Block(Bindings, 0x110, 140),
            Block(Columns, 0x50, 140),
            Block(RowBuffer, 0x20, 140),
            Block(FastFunctions, 0x18, 1),
            Block(Range, 0x20, 140),
            Block(QueryScan, isRun ? 0xA8UL : 0x60UL, 1),
            Block(ScanContext, 0x40, 1)
        ];

        var store = isRun
            ? BuildWithReads(blocks,
                             [.. writes],
                             [(170, Executor + GetOffset("CEsExec", "Program"), 8)],
                             Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)))
            : Build(blocks, [.. writes]);

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Executor] = "CEsExec",
            [CompiledOperand] = "TestCompiledOperand",
            [RuntimeValue] = "TestRuntimeValue"
        };

        if (fastEvaluation is not null)
        {
            classes[Compiled] = "TestFastProgram";
        }

        if (rowBufferClass is not null)
        {
            classes[RowBuffer] = rowBufferClass;
        }

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetSymbolText = a => isVariant && a == LoadHandler
                                       ? "GetDataFromXvar"
                                       : a == CompareHandler
                                           ? "CXVariantCompare<56,56>::Compare"
                                           : null,
                                   Constructions = [Construct(Compiled, fastEvaluation is null ? "CEsComp" : "TestFastProgram", 50),
                                                    Construct(Statement, "TestStatement", 110),
                                                    Construct(Iterator, "TestScan", 140)],
                                   Fills = fills ?? []
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. ExecutionRules, .. FastProgramRules]));
    }

    private static TraceTree BuildInRowExecution(byte[]? stackSlot = null,
                                                 bool isRun = false,
                                                 bool hasStore = false,
                                                 bool embedsProgram = false)
    {
        const ulong Statement = Top;

        var stack = GetOffset("CEsExec", "Evaluation Stack");

        var current = GetOffset("CEsExec", "Current Instruction");

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Executor, 0x88, 1),
            Block(Compiled, 0x80, 1),
            Block(Instructions, 3 * InstructionSize, 1),
            Block(CompiledOperands, 0x10, 1),
            Block(CompiledOperand, 0x40, 1),
            Block(InputValues, 0x10, 140),
            Block(RuntimeValue, 0x90, 140),
            Block(Stack, 2 * VariantSize, 1),
            .. hasStore ? [Block(Constant, 0x58, 140)] : Array.Empty<MemoryBlock>()
        ];

        (ulong, ulong, byte[])[] writes =
        [
            (50, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
            (50, GetInstruction(0), GetCode(LoadHandler, -1)),
            (50, GetInstruction(1), hasStore ? GetCode(StoreHandler, 1, 1) : GetCode(ContainsHandler)),
            (50, GetInstruction(2), GetCode(0)),
            (50, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(hasStore ? 2 : 1)),
            (50, CompiledOperands, BitConverter.GetBytes(CompiledOperand)),
            (50, CompiledOperand + 0x08, [1]),
            (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
            (130, Executor + GetOffset("CEsExec", "Operand Values"), BitConverter.GetBytes(InputValues)),
            (130, Executor + stack, new byte[sizeof(ulong)]),
            (130, Executor + current, new byte[sizeof(ulong)]),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (145, InputValues, BitConverter.GetBytes(RuntimeValue)),
            (145, RuntimeValue + 0x08, [1]),
            (152, Executor + stack, BitConverter.GetBytes(Stack)),
            (153, Executor + current, BitConverter.GetBytes(GetInstruction(0))),
            (154, Stack, stackSlot ?? GetVariant(0, (long)RecordAddress, length: 11)),
            (155, Executor + current, BitConverter.GetBytes(GetInstruction(1))),
            (156, Executor + stack, BitConverter.GetBytes(0L)),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2]),
            (160, CompiledOperand + 0x08, [2]),
            .. hasStore
                ? [(145UL, InputValues + sizeof(ulong), BitConverter.GetBytes(Constant)), (145UL, Constant + 0x08, [1])]
                : Array.Empty<(ulong, ulong, byte[])>()
        ];

        var store = isRun
            ? BuildWithReads(blocks,
                             writes,
                             [(170, Executor + GetOffset("CEsExec", "Program"), 8)],
                             Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)))
            : Build(blocks, writes);

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Executor] = "CEsExec",
            [CompiledOperand] = "TestCompiledOperand",
            [RuntimeValue] = "TestInRowValue",
            [Constant] = "TestRuntimeValue"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetSymbolText = a => a == StoreHandler ? "ManipData" : null,
                                   GetRecordText = (a, p) => a == RecordAddress && p == At(155) ? "(1:100:3)" : null,
                                   Constructions = [Construct(Compiled, "CEsComp", 50),
                                                    Construct(Statement, "TestStatement", 110),
                                                    .. hasStore
                                                        ? [Construct(Constant, "TestRuntimeValue", 140)]
                                                        : Array.Empty<(ulong, string, uint, TracePosition)>()],
                                   CallNames = new Dictionary<ulong, string> { [Reference] = "TextField" },
                                   BoundValues = new Dictionary<ulong, (ulong Value, TracePosition Position)>
                                   {
                                       [Reference] = (RuntimeValue, At(145))
                                   }
                               },
                               Compile,
                               isRun ? GetRunStages(150) : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. ExecutionRules,
                                                  .. embedsProgram ? ["Field|CEsExec|Program|Embed"] : Array.Empty<string>(),
                                                  "Reference Value|TestInRowValue",
                                                  "Read|TestInRowValue|Record"]));
    }

    private static TraceTree BuildRowValueExecution(int index, bool isRowObject = false, bool isValueEmbedded = false)
    {
        const ulong Statement = Top;

        const ulong Rows = Children;

        const ulong Row = Range;

        const ulong RowsOffset = 0x78;

        const ulong Table = 0x1F4_0009_0000;

        const ulong TableOffset = 0xE0;

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Executor, 0x88, 1),
            Block(Compiled, 0x80, 1),
            Block(Instructions, 2 * InstructionSize, 1),
            Block(CompiledOperands, 0x10, 1),
            Block(CompiledOperand, 0x40, 1),
            Block(InputValues, 0x10, 140),
            Block(RuntimeValue, 0x30, 140),
            Block(Rows, 2 * sizeof(ulong), 140),
            Block(Row, 2 * VariableSize, 140),
            Block(Table, 3 * sizeof(ulong), 140)
        ];

        (ulong, ulong, byte[])[] writes =
        [
            (50, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
            (50, GetInstruction(0), GetCode(LoadHandler, -1)),
            (50, GetInstruction(1), GetCode(0)),
            (50, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(1)),
            (50, CompiledOperands, BitConverter.GetBytes(CompiledOperand)),
            (50, CompiledOperand + 0x08, [1]),
            (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
            (130, Executor + GetOffset("CEsExec", "Operand Values"), BitConverter.GetBytes(InputValues)),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (145, InputValues, BitConverter.GetBytes(RuntimeValue)),
            (145, RuntimeValue + 0x08, BitConverter.GetBytes(1)),
            (145, RuntimeValue + 0x0C, BitConverter.GetBytes(index)),
            (145, Row, GetVariant(0x38, 7)),
            (145, Row + VariableSize, GetVariant(0x38, 42)),
            (145, Table, BitConverter.GetBytes(0L)),
            (145, Table + sizeof(ulong), BitConverter.GetBytes(Row)),
            (145, Table + 2 * sizeof(ulong), BitConverter.GetBytes(isRowObject ? 0 : Row + VariableSize)),
            (145, Statement + TableOffset, BitConverter.GetBytes(Table)),
            (150, Rows, BitConverter.GetBytes(0L)),
            (150, Rows + sizeof(ulong), BitConverter.GetBytes(Row)),
            (155, Statement + RowsOffset, BitConverter.GetBytes(Rows)),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2]),
            (160, CompiledOperand + 0x08, [2])
        ];

        var store = MemoryHistoryStoreHelper.BuildWithReads(blocks,
                                                            writes,
                                                            [(170, Executor + GetOffset("CEsExec", "Program"), 8)],
                                                            Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)))
                                            .WithTestLayout("Base|TestSlotValue|CVal",
                                                            "TestSlotValue|Slot|0x08|4|Number||",
                                                            "TestSlotValue|Index|0x0C|4|Number||",
                                                            $"TestStatement|Test Rows|0x{RowsOffset:X}|8|Pointer||",
                                                            $"TestStatement|Test Variable Table|0x{TableOffset:X}|8|"
                                                            + (isRowObject ? "**TestTableRow[]||" : "**TestVariable[]||"),
                                                            $"TestTableRow|Variable|0x00|0x{VariableSize:X}|TestVariable|[]|",
                                                            $"Size|TestVariable|0x{VariableSize:X}",
                                                            "TestVariable|Variant|0x00|1|Number||");

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Executor] = "CEsExec",
            [CompiledOperand] = "TestCompiledOperand",
            [RuntimeValue] = "TestSlotValue",
            [Row] = "TestVariable",
            [Row + VariableSize] = "TestVariable"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)]
                               },
                               Compile,
                               GetRunStages(150),
                               definition: Rules([.. ExecutionRules,
                                                  "Field|TestStatement|Test Variable Table|On,Origin",
                                                  "Field|TestTableRow|Variable|On,Embed",
                                                  "Row Value|TestSlotValue|Slot|Index|Test Rows|TestVariable|Variable",
                                                  "Cached Value|TestVariable|Variant||",
                                                  .. isValueEmbedded
                                                      ? ["Node|TestSlotValue|Bound Value|", "Embed|TestSlotValue"]
                                                      : Array.Empty<string>()]));
    }

    private static TraceTree BuildRowContextExecution()
    {
        const ulong Statement = Top;

        const ulong Rows = Children;

        const ulong Row = Range;

        const ulong RowsOffset = 0x78;

        const ulong Table = 0x1F4_0009_0000;

        const ulong TableOffset = 0xE0;

        var calls = new CallTree();

        var query = calls.AddCall(calls.Root, Function("TestQuery", "Execute", 0x10), 1);

        var fetch = calls.AddCall(query, Function("TestRowset", "FetchNextRow", 0x20), 1);

        var group = calls.AddCall(query, Function("TestAggregate", "GetRowHelper", 0x30), 1);

        var sort = calls.AddCall(query, Function("TestSort", "GetNextRows", 0x40), 1);

        var spans = new ReplaySpans();

        spans.Add([new CallSpan(1, 0, 300, 0, 1, 300, 0, Thread, 0, 1),
                   new CallSpan(150, 0, 150, 5, 150, 151, 1, Thread, 0, 1),
                   new CallSpan(151, 0, 151, 5, 151, 152, 2, Thread, 0, 1),
                   new CallSpan(180, 0, 180, 5, 180, 181, 3, Thread, 0, 1)]);

        var timeline = spans.Build([new CallNode(-1, 0x10, 0, 1),
                                    new CallNode(0, 0x20, 0, 1),
                                    new CallNode(0, 0x30, 0, 1),
                                    new CallNode(0, 0x40, 0, 1)],
                                   [query, fetch, group, sort]);

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Rows, 3 * sizeof(ulong), 140),
            Block(Row, 2 * VariableSize, 140),
            Block(Table, 2 * sizeof(ulong), 140)
        ];

        (ulong, ulong, byte[])[] writes =
        [
            (145, Row, GetVariant(0x38, 7)),
            (145, Row + VariableSize, GetVariant(0x38, 42)),
            (145, Table, BitConverter.GetBytes(0L)),
            (145, Table + sizeof(ulong), BitConverter.GetBytes(Row)),
            (145, Statement + TableOffset, BitConverter.GetBytes(Table)),
            (145, Rows + sizeof(ulong), BitConverter.GetBytes(0L)),
            (150, Rows, BitConverter.GetBytes(Row)),
            (151, Rows + 2 * sizeof(ulong), BitConverter.GetBytes(Row)),
            (155, Statement + RowsOffset, BitConverter.GetBytes(Rows)),
            (180, Rows, BitConverter.GetBytes(Row + VariableSize))
        ];

        var store = MemoryHistoryStoreHelper.BuildWithReads(blocks, writes, [], timeline)
                                            .WithTestLayout($"TestStatement|Test Rows|0x{RowsOffset:X}|8|*TestRows||",
                                                            "TestRows|Slot|0x00|8|Pointer|[]|",
                                                            $"TestStatement|Test Variable Table|0x{TableOffset:X}|8|**TestTableRow[]||",
                                                            $"TestTableRow|Variable|0x00|0x{VariableSize:X}|TestVariable|[]|",
                                                            $"Size|TestVariable|0x{VariableSize:X}",
                                                            "TestVariable|Variant|0x00|1|Number||");

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Row] = "TestVariable",
            [Row + VariableSize] = "TestVariable"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Statement, "TestStatement", 110)]
                               },
                               Compile,
                               GetRunStages(150),
                               definition: Rules([.. ExecutionRules,
                                                  "Field|TestStatement|Test Rows|On,Own,Origin",
                                                  "Field|TestRows|Slot|Link",
                                                  "Writer Role|TestRows|Slot|TestRowset::FetchNextRow|Fetched Row",
                                                  "Writer Role|TestRows|Slot|TestAggregate::GetRow*|Group Row",
                                                  "Writer Role|TestRows|Slot|TestSort::GetNextRows|Sort Output",
                                                  "Field|TestStatement|Test Variable Table|On,Origin,Element:Test Table Row",
                                                  "Field|TestTableRow|Variable|On,Embed",
                                                  "Class Text|TestTableRow|{Field?Name}|",
                                                  "Cached Value|TestVariable|Variant||"]));
    }

    private static TraceTreeFields ShowTestRanges { get; } =
        new(new Dictionary<string, IReadOnlySet<string>>
            {
                ["TestRangeScan"] = new HashSet<string> { "Range Enumerator" },
                ["TestRangeList"] = new HashSet<string> { "Ranges" }
            },
            new Dictionary<string, IReadOnlySet<string>>());

    private static TraceTreeSnapshot BuildMultiRange(int currentRange = -1, int[]? rangeIndexes = null, bool isRun = false)
    {
        int[] starts = rangeIndexes ?? [0, 1, 2];

        const ulong First = Rowset;

        const ulong Second = Executor;

        const ulong Third = Value;

        var store = Build([Block(Iterator, 0x220, 140), Block(Wrapper, 0x20, 140), Block(Inputs, 0x30, 140),
                           Block(First, 0x20, 140), Block(Second, 0x20, 140), Block(Third, 0x20, 140)],
                          [(150, Iterator + 0x1D0, BitConverter.GetBytes(Wrapper)),
                           (150, Wrapper + 0x08, BitConverter.GetBytes(-2)),
                           (150, Wrapper + 0x10, BitConverter.GetBytes(Inputs)),
                           (150, Wrapper + 0x18, BitConverter.GetBytes(3)),
                           (150, Inputs, BitConverter.GetBytes(First)),
                           (150, Inputs + 0x10, BitConverter.GetBytes(Second)),
                           (150, Inputs + 0x20, BitConverter.GetBytes(Third)),
                           (155, Inputs + 0x08, BitConverter.GetBytes(starts[0])),
                           (155, Inputs + 0x18, BitConverter.GetBytes(starts[1])),
                           (155, Inputs + 0x28, BitConverter.GetBytes(starts[2])),
                           (158, Iterator + 0x200, BitConverter.GetBytes(currentRange)),
                           (150, First, BitConverter.GetBytes(PrimaryVtable)),
                           (150, Second, BitConverter.GetBytes(PrimaryVtable)),
                           (150, Third, BitConverter.GetBytes(PrimaryVtable))]);

        Dictionary<ulong, string> classes = new()
        {
            [Wrapper] = "TestRangeList",
            [First] = "TestRangeSingle",
            [Second] = "TestRangeSingle",
            [Third] = "TestRangeSingle"
        };

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Iterator, "TestRangeScan", 140)]
                                   },
                                   Compile,
                                   isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                   definition: Rules([.. isRun ? RunStageRules : Array.Empty<string>(),
                                                     "Field|TestRangeScan|Range Enumerator|On",
                                                     "Field|TestRangeScan|Current Range"
                                                     + "|Value,Current:Range Enumerator.Ranges:Range Index",
                                                     "Field|TestRangeList|Ranges|Own,Container,Table",
                                                     "Field|TestRangeList::Element|Range|Own,Container",
                                                     "Field|TestRangeList::Element|Range Index|Value",
                                                     "Embed|TestRangeList::Element",
                                                     "List|TestRangeList",
                                                     "Class Text|TestRangeList::Element|Range|{Value}"]));

        return isRun ? tree.GetSnapshot(At(160), 2, ShowTestRanges) : tree.GetSnapshot(At(160), 1);
    }

    private static TraceTree BuildJump(bool isRun = false)
    {
        const ulong Statement = Top;

        var calls = new CallTree();

        var evaluate = calls.AddCall(calls.Root, Function("CEsExec", "GeneralEval4", 0x10), 1);

        var jump = calls.AddCall(evaluate, Function(null, "ESJump", 0x20), 1);

        var spans = new ReplaySpans();

        spans.Add([new CallSpan(1, 0, 200, 0, 1, 200, 0, Thread, 0, 1), new CallSpan(153, 0, 154, 5, 153, 154, 1, Thread, 1, 1)]);

        var timeline = spans.Build([new CallNode(-1, 0x10, 0, 1), new CallNode(0, 0x20, 0, 1)], [evaluate, jump]);

        var current = GetOffset("CEsExec", "Current Instruction");

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Executor, 0x88, 1),
            Block(Compiled, 0x80, 1),
            Block(Instructions, 3 * InstructionSize, 1)
        ];

        (ulong, ulong, byte[])[] writes =
        [
            (50, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
            (50, GetInstruction(0), GetCode(JumpHandler, target: 2)),
            (50, GetInstruction(1), GetCode(LoadHandler, -1)),
            (50, GetInstruction(2), GetCode(0)),
            (130, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
            (130, Executor + GetOffset("CEsExec", "Evaluation Stack"), new byte[sizeof(ulong)]),
            (130, Executor + current, new byte[sizeof(ulong)]),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (152, Executor + current, BitConverter.GetBytes(GetInstruction(0))),
            (154, Executor + current, BitConverter.GetBytes(GetInstruction(1))),
            (155, Executor + current, BitConverter.GetBytes(GetInstruction(2))),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2])
        ];

        var store = isRun
            ? BuildWithReads(blocks, writes, [(170, Executor + GetOffset("CEsExec", "Program"), 8)], timeline)
            : Build(blocks, writes, timeline);

        Dictionary<ulong, string> classes = new() { [Statement] = "TestStatement", [Executor] = "CEsExec" };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetSymbolText = a => a == JumpHandler ? "ESJump" : a == LoadHandler ? "GetData" : null,
                                   Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Statement, "TestStatement", 110)]
                               },
                               Compile,
                               isRun ? GetRunStages(150) : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. ExecutionRules, .. JumpRules]));
    }

    private static CallTreeFrame Function(string? className, string methodName, uint rva) => new()
    {
        Module = new("sqlTsEs"),
        Address = rva,
        Rva = rva,
        Function = new FrameFunction { ClassName = className, MethodName = methodName }
    };

    private static MemoryHistoryStore BuildTwoChildren()
        => Build([Block(Expression, 0xB0, 2), Block(Child, 0xB0, 2), Block(OtherChild, 0xB0, 2), Block(Children, 0x10, 2)],
                 [(4, Expression + 0x18, BitConverter.GetBytes(2)),
                  (4, Expression + 0x20, BitConverter.GetBytes(Children)),
                  (4, Children, BitConverter.GetBytes(Child)),
                  (4, Children + 8, BitConverter.GetBytes(OtherChild)),
                  (4, Child + 0x40, [1]),
                  (4, OtherChild + 0x40, [1]),
                  (20, Expression + 0x40, [1]),
                  (20, Child + 0x40, [2]),
                  (20, OtherChild + 0x40, [2])]);

    private static TraceTreeSnapshotNode GetNode(TraceTreeSnapshot snapshot, ulong address)
        => snapshot.Nodes.Single(n => n.Key == (long)address);

    private static bool Contains(TraceTreeSnapshot snapshot, ulong address) => snapshot.Nodes.Any(n => n.Key == (long)address);

    private static TraceTree BuildPageBuffer(ulong? setAt)
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong Buffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0x308, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(Buffer, 0xC0, 140)],
                          [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(Buffer)),
                           (150, Buffer + 0xA8, BitConverter.GetBytes(0x10UL)),
                           (150, Buffer + 0x70, new byte[6]),
                           .. setAt is { } position
                               ? [(position, Buffer + 0x70, new byte[] { 0x24, 0x4A, 0, 0, 1, 0 })]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [HeapRow] = "TestHeapRow",
            [Handle] = "TestPageHandle",
            [Buffer] = "TestBuffer"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               GetRunStages(),
                               definition: Rules([.. RunStageRules, .. FetchRules, .. HeapRules]));

    }

    private static string GetShape(TraceTreeSnapshot snapshot)
        => string.Join(Environment.NewLine,
                       snapshot.Nodes.Select(n => $"{n.Key} {n.Parent} {n.Field} {n.Index}"
                                                  + $" [{string.Join(",", n.Properties.Select(p => p.Name))}]"
                                                  + $" [{string.Join(",", n.Cells.Select(c => c.Name))}]"
                                                  + $" [{string.Join(",", n.EmptyFields)}]"
                                                  + $" [{string.Join(",", n.Links)}]"));

    private static string? GetProperty(TraceTreeSnapshot snapshot, ulong address, string name)
        => GetNode(snapshot, address).Properties.SingleOrDefault(p => p.Name == name)?.Value;

    private static (ulong, string, uint, TracePosition) Construct(ulong address, string className, ulong position)
        => (address, className, Thread, At(position));

    private static List<TraceTreeSnapshotNode> GetManagerSnapshot(ulong managerSetAt,
                                                                  TraceTimeline calls,
                                                                  ulong sessionSetAt = 150,
                                                                  bool isSessionShown = false)
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        const ulong Session = Child;

        const ulong Manager = Value;

        var store = BuildWithReads([Block(Statement, 0x100, 1),
                                    Block(Scan, 0x200, 140),
                                    Block(Iterator, 0x308, 140),
                                    Block(Rowset, 0x200, 140),
                                    Block(Session, 0x400, 140),
                                    Block(Manager, 0x80, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (150, Scan + 0xA0, BitConverter.GetBytes(Iterator)),
                                    (150, Iterator + 0x300, BitConverter.GetBytes(Rowset)),
                                    (150, Rowset + 0xC8, BitConverter.GetBytes(RowsetHoBtId)),
                                    (sessionSetAt, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                                    (140, Session + 0x328, new byte[sizeof(ulong)]),
                                    (managerSetAt, Session + 0x328, BitConverter.GetBytes(Manager)),
                                    (managerSetAt, Iterator + 0x2F8, BitConverter.GetBytes(1)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   calls);

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "TestStatement",
            [Scan] = "TestQueryScan",
            [Iterator] = "TestFetchScan",
            [Rowset] = "TestRowset",
            [Session] = "TestIndexSession",
            [Manager] = "TestBTreeManager"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       GetClass = (a, _) => classes.GetValueOrDefault(a),
                                       Constructions = [Construct(Statement, "TestStatement", 110),
                                                        Construct(Scan, "TestQueryScan", 140),
                                                        Construct(Iterator, "TestFetchScan", 140),
                                                        Construct(Rowset, "TestRowset", 140),
                                                        Construct(Session, "TestIndexSession", 140)]
                                   },
                                   Compile,
                                   stages,
                                   definition: Rules([.. ExecutionRules, .. FetchRules, .. IndexRules]));

        var shown = new Dictionary<string, IReadOnlySet<string>>
        {
            ["TestIndexSession"] = new HashSet<string> { "User Information" }
        };

        if (isSessionShown)
        {
            shown["TestRowset"] = new HashSet<string> { "Data Set Session" };
        }

        var fields = new TraceTreeFields(shown, new Dictionary<string, IReadOnlySet<string>>());

        return tree.GetSnapshot(At(165), 2, fields).Nodes;
    }

    private static TraceTree BuildTree(MemoryHistoryStore store,
                                       List<(ulong, string, uint, TracePosition)> constructions,
                                       TraceStage[]? stages = null,
                                       TraceTreeDefinition? definition = null)
    {
        stages ??= [Compile];

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => Classes.GetValueOrDefault(a),
                                   Constructions = constructions
                               },
                               stages[0],
                               stages,
                               definition: definition ?? Rules());
    }

    private static TraceTree BuildPageHandleList(bool isHeldBySession,
                                                 string displayType = "Embed",
                                                 string managerRules = "Own,Right,Container",
                                                 params string[] rules)
    {
        const ulong Parameters = 0x1F4_0004_1000;
        const ulong PageManager = PageHandleListManager;
        const ulong First = PageHandleListFirst;
        const ulong Second = PageHandleListSecond;
        const ulong SecondBuffer = 0x1F4_0004_5000;
        const ulong Head = PageManager + 0x20;

        byte[] empty = [.. BitConverter.GetBytes(Head), .. BitConverter.GetBytes(Head)];

        byte[] firstOnly = [.. BitConverter.GetBytes(First), .. BitConverter.GetBytes(First)];

        byte[] firstPage = [.. BitConverter.GetBytes(400), .. BitConverter.GetBytes((ushort)1)];

        byte[] secondPage = [.. BitConverter.GetBytes(401), .. BitConverter.GetBytes((ushort)1)];

        var store = MemoryHistoryStoreHelper.Build([Block(Iterator, 0x308, 140),
                                                  Block(Rowset, 0x110, 140),
                                                  Block(DataSetSession, 0x4C8, 140),
                                                  Block(RowScanner, 0xD78, 140),
                                                  Block(Parameters, 0x28, 140),
                                                  Block(PageManager, 0xC0, 140),
                                                  Block(First, 0xC0, 140),
                                                  Block(Second, 0xC0, 140),
                                                  Block(PageBuffer, 0x80, 140),
                                                  Block(SecondBuffer, 0x80, 140)],
                                                 [(150, Iterator + 0x300, BitConverter.GetBytes(Rowset + 0x70)),
                                                  (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                                                  (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                                                  (150, RowScanner + 0x20, BitConverter.GetBytes(Parameters)),
                                                  (150, Parameters + 0x10, BitConverter.GetBytes(PageManager)),
                                                  (150, PageManager + 0x20, empty),
                                                  (162, First, empty),
                                                  (162, PageManager + 0x20, firstOnly),
                                                  (162, First + 0x18, BitConverter.GetBytes(PageBuffer)),
                                                  (162, PageBuffer + 0x70, firstPage),
                                                  (170, Second, [.. BitConverter.GetBytes(Head), .. BitConverter.GetBytes(First)]),
                                                  (170, Second + 0x18, BitConverter.GetBytes(SecondBuffer)),
                                                  (170, SecondBuffer + 0x70, secondPage),
                                                  (171, First, BitConverter.GetBytes(Second)),
                                                  (171, PageManager + 0x28, BitConverter.GetBytes(Second)),
                                                  (175, PageManager + 0x20, BitConverter.GetBytes(Second)),
                                                  (175, Second + 0x08, BitConverter.GetBytes(Head)),
                                                  (176, First, new byte[16]),
                                                  (182, PageManager + 0x20, empty),
                                                  .. isHeldBySession
                                                      ? [(163UL, DataSetSession + 0x400, BitConverter.GetBytes(First)),
                                                         (174UL, DataSetSession + 0x400, new byte[8])]
                                                      : Array.Empty<(ulong, ulong, byte[])>()])
                                          .WithTestLayout("TestIndexRowScanner|B-Tree Parameters|0x20|8|*TestBTreeParams||",
                                                          "Size|TestBTreeParams|0x28",
                                                          "TestBTreeParams|Page Manager|0x10|8|*TestIndexPageManager||",
                                                          "Size|TestIndexPageManager|0xC0",
                                                          "TestIndexPageManager|Page Handles|0x20|8|*TestPageHandle(Next Page Handle)||",
                                                          "TestPageHandle|Next Page Handle|0x00|8|Pointer||",
                                                          "TestPageHandle|Previous Page Handle|0x08|8|Pointer||",
                                                          "TestIndexSession|Held Handle|0x400|8|*TestPageHandle||");

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "TestRowset",
            [DataSetSession] = "TestIndexSession",
            [RowScanner] = "TestIndexRowScanner",
            [Parameters] = "TestBTreeParams",
            [PageManager] = "TestIndexPageManager",
            [First] = "TestPageHandle",
            [Second] = "TestPageHandle",
            [PageBuffer] = "TestBuffer",
            [SecondBuffer] = "TestBuffer"
        };

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   Constructions = [Construct(Iterator, "TestFetchScan", 140)]
                               },
                               Compile,
                               GetRunStages(),
                               definition: Rules([.. RunStageRules,
                                                    .. FetchRules,
                                                    .. IndexRules,
                                                    "Field|TestIndexRowScanner|B-Tree Parameters|Embed,Container",
                                                    $"Field|TestBTreeParams|Page Manager|{managerRules}",
                                                    $"Field|TestIndexPageManager|Page Handles|Own,Right,Container,Origin{
                                                        (displayType.Length > 0 ? $",{displayType}" : string.Empty)}",
                                                    "Field|TestIndexSession|Held Handle|Own,Right,Container",
                                                    .. rules]));
    }

    private static MemoryHistoryStore Build(MemoryBlock[] blocks,
                                            (ulong Sequence, ulong Address, byte[] Bytes)[] writes,
                                            TraceTimeline? timeline = null,
                                            bool isArray = false,
                                            ulong[]? owners = null,
                                            StackSnapshotResult? stack = null)
        => MemoryHistoryStoreHelper.Build(blocks, writes, timeline, isArray, owners, stack).WithTestLayout();

    private static MemoryHistoryStore BuildWithReads(MemoryBlock[] blocks,
                                                     (ulong Sequence, ulong Address, byte[] Bytes)[] writes,
                                                     (ulong Sequence, ulong Address, uint Size)[] reads,
                                                     TraceTimeline timeline)
        => MemoryHistoryStoreHelper.BuildWithReads(blocks, writes, reads, timeline).WithTestLayout();

    private static TraceTree BuildSentRow(List<(ulong Writer, ulong Target, TracePosition Position)>? writers = null,
                                          string? valueClass = null,
                                          bool isOperand = false,
                                          List<(ulong Source,
                                                ulong Target,
                                                TracePosition Position,
                                                string? Label)>? fills = null,
                                          bool hasProgram = false,
                                          bool isRun = false,
                                          bool isFilled = true)
    {
        var store = Build([Block(Top, 0x100, 1),
                           Block(Range, 0x910, 1),
                           Block(Inputs, 0x20, 1),
                           Block(Column, 0x20, 1),
                           Block(Children, 0x40, 1),
                           Block(Name, 0x10, 1),
                           Block(Value, 0x20, 1),
                           Block(Executor, 0x88, 1),
                           Block(Compiled, 0x80, 1),
                           Block(Outputs, 0x08, 1),
                           Block(Instructions, 0x60, 1),
                           Block(CompiledOperands, 0x10, 1)],
                          [.. hasProgram ? OutputProgramWrites : [],
                           (135, Top + 0x20, BitConverter.GetBytes(Range)),
                           (135, Top + 0xD0, BitConverter.GetBytes(Executor)),
                           (135, Executor + GetOffset("CEsExec", "Program"), BitConverter.GetBytes(Compiled)),
                           (135, Executor + GetOffset("CEsExec", "Operand Values"), BitConverter.GetBytes(isOperand ? Outputs : 0)),
                           (135, Outputs, BitConverter.GetBytes(Value)),
                           (50, Compiled + 0x20, [1]),
                           (50, Range + 0x900, BitConverter.GetBytes(Inputs)),
                           (50, Inputs, BitConverter.GetBytes(Column)),
                           (50, Column + 0x08, BitConverter.GetBytes(Children)),
                           (50, Children, BitConverter.GetBytes(0x0000003800000138UL)),
                           (50, Children + 0x28, BitConverter.GetBytes(Name)),
                           (50, Name, "Id\0"u8.ToArray().SelectMany(b => new[] { b, (byte)0 }).ToArray()),
                           (165, Value, GetVariant(0, 20)),
                           (190, Top + 0x0C, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Top] = "TestStatement",
            [Range] = "TestSelect",
            [Inputs] = "TestFormat",
            [Column] = "TestColumnMetadata",
            [Executor] = "CEsExec"
        };

        if (valueClass is not null)
        {
            classes[Value] = valueClass;
        }

        return TraceTree.Build(new FakeTraceRepository(store)
                               {
                                   GetClass = (a, _) => classes.GetValueOrDefault(a),
                                   GetSymbolText = a => a == LoadHandler ? "GetData" : a == StoreHandler ? "SetMultData" : null,
                                   GetStaticClass = a => a == StaticValue ? "TestNull" : null,
                                   Constructions = [Construct(Compiled, "CEsComp", 50), Construct(Top, "TestStatement", 130)],
                                   Fills = isFilled ? [(Value, Column, At(170), null), .. fills ?? []] : fills ?? [],
                                   Writers = writers ?? [(Executor, Column, At(170))]
                               },
                               Compile,
                               isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                               definition: Rules([.. ExecutionRules, .. ClientRowRules, .. SentRowRules]));
    }

    private static (ulong, ulong, byte[])[] OutputProgramWrites
        => [(50, Compiled + GetOffset("CEsComp", "Instructions"), BitConverter.GetBytes(Instructions)),
            (50, Compiled + GetOffset("Expression", "Operands"), BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + GetOffset("Expression", "Operand Count"), BitConverter.GetBytes(2)),
            (50, CompiledOperands, BitConverter.GetBytes(Value)),
            (50, CompiledOperands + 8, BitConverter.GetBytes(StaticValue)),
            (50, GetInstruction(0), GetCode(LoadHandler, -1, 1)),
            (50, GetInstruction(1), GetCode(StoreHandler, 1))];

    private static List<TraceTree> BuildRunTrees(TraceStage[] compilations)
    {
        var store = Build([Block(Top, 0x100, 1)], [(160, Top + 0x0C, [1])], Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        TraceStage[] stages =
        [
            .. compilations,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        return [.. compilations.Select(c => TraceTree.Build(new FakeTraceRepository(store)
                                                            {
                                                                GetClass = (a, _) => a == Top ? "TestStatement" : null,
                                                                Constructions = [Construct(Top, "TestStatement", 110)]
                                                            },
                                                            c,
                                                            stages,
                                                            definition: Rules(ExecutionRules)))];
    }

    private static int GetRunTreeIndex(List<TraceTree> trees, ulong position)
        => TraceTree.GetRunTree(trees, At(position)) is { } tree ? trees.IndexOf(tree) : -1;

    private static TraceStage[] GetRunStages(ulong from = 160)
        => [Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", from, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)];

    private static TraceStage Stage(string name, ulong from, ulong to, TraceStageRole role = TraceStageRole.None, int depth = 0)
        => new(name,
               new CallTreeNode(),
               Thread,
               new TraceSpan(new TracePoint(At(from), 0), new TracePoint(At(to), 0), 0, 0, default),
               depth)
           {
               Role = role
           };
}
