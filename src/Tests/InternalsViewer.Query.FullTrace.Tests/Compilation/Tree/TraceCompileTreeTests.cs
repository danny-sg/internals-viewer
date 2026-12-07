using System.Data;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Tests.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree;

[Trait("Category", "Unit")]
[Collection(UserTreeFileTests.CollectionName)]
public class TraceCompileTreeTests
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

    private const ulong CompareHandler = 0x7FF8_0000_5000;

    private const ulong PrimaryVtable = 0x7FF8_0000_3000;

    private const ulong InterfaceVtable = 0x7FF8_0000_3100;

    private const ulong LoadHandler = 0x7FF8_0000_1000;

    private const ulong StoreHandler = 0x7FF8_0000_2000;

    private const ulong ContainsHandler = 0x7FF8_0000_4000;

    private const ulong JumpHandler = 0x7FF8_0000_6000;

    private static readonly Dictionary<ulong, string> Classes = new()
    {
        [Operator] = "CRelOp_Project",
        [OtherOperator] = "CLogOp_Project"
    };

    private static readonly TraceStage Compile = Stage("Compilation", 0, 100, TraceStageRole.Compilation);

    [Fact]
    public void An_Expression_Is_Named_By_Its_Operator()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x40, 1)],
                          [(2, Operator, [1]), (5, Expression + 0x10, BitConverter.GetBytes(Operator)), (20, Expression + 0x40, [1])]);

        var node = GetNode(BuildTree(store, [Construct(Expression, "COptExpr", 3)]).GetSnapshot(At(10)), Expression);

        Assert.Equal(("CRelOp_Project", 0L), (node.Name, node.Parent));
    }

    [Fact]
    public void An_Expression_Holds_Its_Children_In_Order()
    {
        var tree = BuildTree(BuildTwoChildren(),
                             [Construct(Expression, "COptExpr", 3), Construct(Child, "COptExpr", 3), Construct(OtherChild, "COptExpr", 3)]);

        Assert.Equal([((long)Child, 0), ((long)OtherChild, 1)],
                     tree.GetSnapshot(At(10)).Nodes.Where(n => n.Parent == (long)Expression).Select(n => (n.Key, n.Index)));
    }

    [Fact]
    public void A_Child_Without_A_Constructor_Is_Still_Part_Of_The_Tree()
    {
        var tree = BuildTree(BuildTwoChildren(), [Construct(Expression, "COptExpr", 3), Construct(Child, "COptExpr", 3)]);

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

        var tree = BuildTree(store, [Construct(Expression, "COptExpr", 3)]);

        Assert.Equal(("CRelOp_Project", "CLogOp_Project"),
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

        var tree = BuildTree(store, [Construct(Expression, "COptExpr", 3), Construct(Expression + 0xB0, "COptExpr", 4)]);

        var snapshot = tree.GetSnapshot(At(10));

        Assert.Equal(("CRelOp_Project", "CLogOp_Project"), (GetNode(snapshot, Expression).Name, GetNode(snapshot, Expression + 0xB0).Name));
    }

    [Fact]
    public void An_Object_Leaves_After_Its_Last_Use()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(5, Expression + 0x40, [1])]);

        var tree = BuildTree(store, [Construct(Expression, "COptExpr", 3)]);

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

        var tree = BuildTree(store, [Construct(Expression, "COptExpr", 3)], stages);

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

        var snapshot = BuildTree(store, [Construct(Expression, "COptExpr", 3)], stages).GetSnapshot(At(40), 2);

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

        var tree = BuildTree(store, [Construct(Expression, "COptExpr", 3)], stages);

        var snapshot = tree.GetSnapshot(At(48));

        Assert.Equal((2L, 1L), (GetNode(snapshot, Expression).Parent, snapshot.Nodes.Single(n => n.Key == 2).Parent));
    }

    [Fact]
    public void Group_Expressions_Hang_Off_Their_Group_In_The_Memo()
    {
        var store = Build([Block(Memo, 0x100, 1),
                           Block(Group, 0x100, 1),
                           Block(GroupExpression, 0xC0, 1),
                           Block(ChildGroups, 0x10, 1),
                           Block(OtherOperator, 0x40, 1)],
                          [(2, Memo, [1]),
                           (2, OtherOperator, [1]),
                           (3, Group + 0x18, BitConverter.GetBytes(1)),
                           (4, GroupExpression, BitConverter.GetBytes(1)),
                           (4, GroupExpression + 0x04, BitConverter.GetBytes(2)),
                           (4, GroupExpression + 0x08, BitConverter.GetBytes(OtherOperator)),
                           (4, GroupExpression + 0x28, BitConverter.GetBytes(ChildGroups)),
                           (4, ChildGroups, [0, 0, 0, 0, 2, 0, 0, 0]),
                           (20, Memo, [2]),
                           (20, Group, [2]),
                           (20, GroupExpression + 0x40, [2])]);

        var tree = BuildTree(store,
                             [Construct(Memo, "CMemo", 2), Construct(Group, "CGroup", 3), Construct(GroupExpression, "CGroupExpr", 4)]);

        var snapshot = tree.GetSnapshot(At(10));

        var group = GetNode(snapshot, Group);

        var expression = GetNode(snapshot, GroupExpression);

        Assert.Equal(((long)Memo, 1, (long)Group, "CLogOp_Project", "0 2"),
                     (group.Parent, group.GroupId, expression.Parent, expression.Name, string.Join(' ', expression.ChildGroups)));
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

        var node = GetNode(BuildTree(store, [Construct(Top, "CXteTop", 2), Construct(Range, "CXteRange", 2)]).GetSnapshot(At(10)), Range);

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

        var tree = BuildTree(store, [Construct(Top, "CXteTop", 2), Construct(Compiled, "CEsComp", 2)]);

        var node = GetNode(tree.GetSnapshot(At(10)), Compiled);

        Assert.Equal(((long)Top, "Top Count Expression"), (node.Parent, node.Field));
    }

    [Fact]
    public void A_Node_Knows_Its_Field_Offsets_Its_Size_And_The_Address_Of_The_Field_That_Points_At_It()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Compiled, 0x80, 1)],
                          [(2, Top + 0x88, BitConverter.GetBytes(Compiled)),
                           (2, Compiled + 0x08, [1]),
                           (20, Top, [1]),
                           (20, Compiled, [1])]);

        var snapshot = BuildTree(store, [Construct(Top, "CXteTop", 2), Construct(Compiled, "CEsComp", 2)]).GetSnapshot(At(10));

        var (top, compiled) = (GetNode(snapshot, Top), GetNode(snapshot, Compiled));

        Assert.Equal((0x88, true, Top + 0x88, 0UL),
                     (top.FieldOffsets["Top Count Expression"], top.ObjectSize >= 0x90, compiled.FieldAddress, top.FieldAddress));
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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => a == Constant ? "CScaOp_Const" : null);

        var node = GetNode(tree.GetSnapshot(At(10)), Expression);

        Assert.Equal(("2", "int NOT NULL"), (node.Value, node.ValueType));
    }

    [Fact]
    public void An_Identifier_Bound_By_The_Algebrizer_Shows_Its_Column_Name()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Identifier, 0x60, 1), Block(Column, 0x40, 1), Block(Name, 0x20, 1)],
                          [(2, Identifier + 0x18, BitConverter.GetBytes(0x3A7UL)),
                           (2, Identifier + 0x28, BitConverter.GetBytes(0x3400D008_00000064UL)),
                           (2, Identifier + 0x48, BitConverter.GetBytes(Column)),
                           (2, Column + 0x28, BitConverter.GetBytes(Name)),
                           (2, Name, [.. System.Text.Encoding.Unicode.GetBytes("TextField"), 0, 0]),
                           (5, Expression + 0x10, BitConverter.GetBytes(Identifier)),
                           (20, Expression + 0x40, [1])]);

        Dictionary<ulong, string> classes = new() { [Identifier] = "CScaOp_Identifier", [Column] = "CValRefAlgTable" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var node = GetNode(tree.GetSnapshot(At(10)), Expression);

        Assert.Equal(("TextField", "varchar(100) NOT NULL"), (node.Value, node.ValueType));
    }

    [Fact]
    public void An_Identifier_Bound_By_The_Optimizer_Shows_Its_Column_Name()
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
            [Identifier] = "CScaOp_Identifier",
            [Column] = "CValRefOptCalculatedTransient",
            [QualifiedName] = "CQNameImp"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        Assert.Equal("Expr1002", GetNode(tree.GetSnapshot(At(10)), Expression).Value);
    }

    [Fact]
    public void An_Algebrizer_Reference_Links_To_The_Table_That_Provides_It()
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
            [Identifier] = "CScaOp_Identifier",
            [Column] = "CValRefAlgTable",
            [Table] = "CAlgTableMetadata",
            [ObjectName] = "CObjName"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        var table = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal((reference.Key, "Table", "ClusteredTable", false),
                     (table.Parent, table.Field, table.Value, snapshot.Nodes.Any(n => n.Address == ObjectName)));
    }

    [Fact]
    public void An_Optimizer_Reference_Links_To_Its_Name()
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
            [Identifier] = "CScaOp_Identifier",
            [Column] = "CValRefOptCalculatedTransient",
            [QualifiedName] = "CQNameImp"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(((long)Expression, "Column", TraceCompileNodeType.EmbeddedObject, "Expr1002", false),
                     (reference.Parent,
                      reference.Field,
                      reference.Type,
                      reference.Value,
                      snapshot.Nodes.Any(n => n.Address == QualifiedName)));
    }

    [Fact]
    public void A_Get_Links_Down_To_The_Name_Of_Its_Table()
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
            [Operator] = "CRelOp_Get",
            [Table] = "CAlgTableMetadata",
            [ObjectName] = "CObjName"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var table = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal(((long)Expression, "Table", "dbo.ClusteredTable", false),
                     (table.Parent, table.Field, table.Value, snapshot.Nodes.Any(n => n.Address == ObjectName)));
    }

    [Fact]
    public void A_Table_Is_Named_As_Written_Until_It_Is_Bound()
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
            [Operator] = "CRelOp_Get",
            [Table] = "CAlgTableMetadata",
            [ObjectName] = "CObjName"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        Assert.Equal("HeapTable", tree.GetSnapshot(At(10)).Nodes.Single(n => n.Address == Table).Value);
    }

    [Fact]
    public void A_Reference_Linked_From_Two_Identifiers_Is_One_Box_Linked_From_Both()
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

        Dictionary<ulong, string> classes = new() { [Identifier] = "CScaOp_Identifier", [Column] = "CValRefAlgTable" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        var other = GetNode(snapshot, reference.Parent == (long)Child ? OtherChild : Child);

        Assert.Equal((TraceCompileNodeType.LinkedObject, "TextField", true),
                     (reference.Type, reference.Value, other.Links.Contains(reference.Key)));
    }

    [Fact]
    public void A_Value_Bound_In_Execution_Hangs_Under_The_Reference_That_Made_It()
    {
        var store = Build([Block(Compiled, 0x40, 1), Block(Column, 0x50, 1)], [(150, Compiled + 0x08, [1]), (160, Compiled + 0x10, [2])]);

        TraceStage[] stages = [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)];

        Dictionary<ulong, string> classes = new() { [Column] = "CValRefRow" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CValRow", 150)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          new Dictionary<ulong, ulong> { [Compiled] = Column });

        var snapshot = tree.GetSnapshot(At(155));

        var value = GetNode(snapshot, Compiled);

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((reference.Key, "Bound Value", 1L, "CValRefRow", At(200)),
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

        Dictionary<ulong, string> classes = new() { [Column] = "CValRefRow", [RuntimeValue] = "CValHashSwitch", [Name] = "CValRefRow" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CValRow", 150)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          new Dictionary<ulong, ulong> { [Compiled] = Column },
                                          boundValues: new Dictionary<ulong, (ulong, TracePosition)>
                                          {
                                              [Column] = (RuntimeValue, At(170)),
                                              [Name] = (Compiled, At(150))
                                          });

        var snapshot = tree.GetSnapshot(At(155));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        var value = GetNode(snapshot, RuntimeValue);

        Assert.Equal((reference.Key, "Bound Value", "Input"),
                     (value.Parent, value.Field, value.LinkFields.GetValueOrDefault((long)Compiled)));
    }

    [Fact]
    public void A_Hash_Value_Finds_Its_Reference_Through_Its_Back_Pointer()
    {
        var store = Build([Block(Compiled, 0x58, 1), Block(Column, 0x50, 1)],
                          [(150, Compiled + 0x40, BitConverter.GetBytes(Column)), (160, Compiled + 0x10, [2])]);

        TraceStage[] stages = [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)];

        Dictionary<ulong, string> classes = new() { [Column] = "CValRefWork" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CValHash", 150)],
                                          (a, _) => classes.GetValueOrDefault(a));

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
            [Identifier] = "CScaOp_Identifier",
            [Column] = "CValRefCalculated",
            [Top] = "CXteTop",
            [Range] = "CXteRange"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal([Range], snapshot.Nodes.Where(n => n.Parent == reference.Key && n.Field == "Producer").Select(n => n.Address));
    }

    [Fact]
    public void A_Property_Object_Is_Embedded_With_Its_Value_And_Folds_The_Name_It_Takes_It_From()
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
            [Identifier] = "CScaOp_Identifier",
            [Column] = "CValRefOptTable",
            [Table] = "CTableMetadata",
            [ObjectName] = "CObjName",
            [Range] = "CIndex"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var table = snapshot.Nodes.Single(n => n.Address == Table);

        var index = snapshot.Nodes.Single(n => n.Address == Range);

        Assert.Equal((TraceCompileNodeType.EmbeddedObject, "ClusteredTable", table.Key, "pk_ClusteredTable", false),
                     (table.Type, table.Detail, index.Parent, index.Detail, snapshot.Nodes.Any(n => n.Address == ObjectName)));
    }

    [Fact]
    public void A_Group_By_Shows_Its_Output_And_Group_By_Columns_As_Lists()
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
            [Operator] = "CLogOp_GbAgg",
            [Child] = "DRgCId",
            [OtherChild] = "DRgCId",
            [Column] = "CValRefOptCalculated",
            [Table] = "CValRefOptCalculated",
            [QualifiedName] = "CQNameImp",
            [ObjectName] = "CQNameImp"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var rows = snapshot.Nodes.Where(n => n.Parent == (long)Expression).Select(n => $"{n.Title} | {n.Detail}");

        Assert.Equal(("Output | Expr1002, Expr1003; Group By | Expr1002", false),
                     (string.Join("; ", rows), snapshot.Nodes.Any(n => n.Address == Column)));
    }

    [Fact]
    public void An_Algebrizer_Calculation_Shows_Its_Optimizer_Reference_Under_It()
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
            [Operator] = "CAncOp_PrjEl",
            [Column] = "CValRefAlgCalc",
            [Table] = "CValRefOptCalculated",
            [QualifiedName] = "CQNameImp"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var calculation = snapshot.Nodes.Single(n => n.Address == Column);

        var optimizer = snapshot.Nodes.Single(n => n.Address == Table);

        Assert.Equal(("Column", calculation.Key, "Expr1002"), (calculation.Detail, optimizer.Parent, optimizer.Detail));
    }

    [Fact]
    public void An_Operand_Interface_Leads_To_The_Reference_It_Belongs_To()
    {
        const ulong Interface = Column + 0x28;

        var store = Build([Block(Compiled, 0x80, 1), Block(Inputs, 0x10, 1), Block(Column, 0x70, 1), Block(QualifiedName, 0x20, 1),
                           Block(Name, 0x20, 1)],
                          [(5, Compiled + 0x28, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + 0x30, BitConverter.GetBytes(1)),
                           (5, Inputs, BitConverter.GetBytes(Interface)),
                           (5, Column + 0x10, BitConverter.GetBytes(QualifiedName)),
                           (5, QualifiedName + 0x08, BitConverter.GetBytes(Name)),
                           (5, Name, [.. System.Text.Encoding.Unicode.GetBytes("Id"), 0, 0]),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Interface] = "CValComp", [Column] = "CValRefPrefetch", [QualifiedName] = "CQNameImp" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(10));

        var operand = snapshot.Nodes.Single(n => n.Address == Interface);

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(((long)Compiled, "Operand 0", operand.Key, "Owner", "Id"),
                     (operand.Parent, operand.Detail, reference.Parent, reference.Field, reference.Value));
    }

    [Fact]
    public void A_Constant_Operand_Shows_Its_Name_And_Value_On_The_Instruction_That_Loads_It()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x40, 1), Block(Inputs, 0x10, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + 0x28, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + 0x30, BitConverter.GetBytes(1)),
                           (5, Inputs, BitConverter.GetBytes(Constant)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x0C, BitConverter.GetBytes(0)),
                           (5, Constant + 0x10, [0, 0x38, 0, 0, 0, 0, 0, 0]),
                           (5, Constant + 0x18, BitConverter.GetBytes(2L)),
                           (5, Constant + 0x20, BitConverter.GetBytes(0L)),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (5, Constant + 0x40, BitConverter.GetBytes(0xA0004UL)),
                           (40, Compiled + 0x20, [1])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (a, _) => a == Constant ? "CValEsConstXVar" : null,
                                          getSymbol: a => a == LoadHandler ? "CValEsConstXVar::EsGetData8" : null);

        var snapshot = tree.GetSnapshot(At(10));

        var instruction = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("2", "CValEsConstXVar", false),
                     (instruction.Detail, instruction.ValueName, snapshot.Nodes.Any(n => n.Address == Constant)));
    }

    [Fact]
    public void An_Operand_With_A_Box_Of_Its_Own_Shows_Its_Name_And_Value_On_The_Instruction_That_Loads_It()
    {
        var snapshot = BuildExecution(loadsOperand: true, isRun: true).GetSnapshot(At(160), 2);

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("CValConstXVar", "42", true),
                     (load.ValueName, load.Detail, snapshot.Nodes.Any(n => n.Name == "CValConstXVar")));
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

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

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
                                                                   .Nodes.Single(n => n.Address == Instructions + 0x20)
                                                                   .IsCurrent);

    [Theory]
    [InlineData(null, true)]
    [InlineData((byte)0, false)]
    public void A_Labelled_Fill_Leads_Its_Value_Unless_The_Row_Takes_Another_Path(byte? directSelect, bool expected)
    {
        var snapshot = BuildExecution(directSelect: directSelect, fills: [(RowBuffer, RuntimeValue, At(155), "Direct Select")], isRun: true)
            .GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Top, "CXteTop", 50),
                                           Construct(Compiled, "CEsComp", 50),
                                           Construct(Iterator, "CQScanTopNew", 140)],
                                          (a, _) => a == Top ? "CXteTop" : null);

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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Top, "CXteTop", 50),
                                           Construct(Compiled, "CEsComp", 50),
                                           Construct(Expression, "CEsComp", 50)],
                                          (a, _) => a == Top ? "CXteTop" : null);

        var snapshot = tree.GetSnapshot(At(160), 1);

        Assert.Equal((true, false), (Contains(snapshot, Compiled), Contains(snapshot, Expression)));
    }

    [Fact]
    public void A_Reference_Named_By_A_Call_Shows_That_Name()
    {
        var snapshot = BuildBoundOutput(new Dictionary<ulong, string> { [Column] = "TextField" }).GetSnapshot(At(160));

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(("CValRefWork", "TextField"), (column.Title, column.Detail));
    }

    [Fact]
    public void An_Expression_Run_By_The_Statement_Stays_When_The_Stage_Does_Not_Read_It()
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1]),
                                    (160, Compiled + 0x20, [2])],
                                   [(250, Compiled + 0x18, 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a));

        Assert.True(Contains(tree.GetSnapshot(At(160), 1), Compiled));
    }

    [Fact]
    public void Execution_Setup_Shows_The_Output_Expression_Under_The_Statement_That_Runs_It()
    {
        const ulong Statement = Top;

        const ulong Executor = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                                   [(50, Compiled + 0x20, [1]),
                                    (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1]),
                                    (160, Compiled + 0x20, [2])],
                                   [(140, Compiled + 0x18, 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var statement = snapshot.Nodes.Single(n => n.Address == Statement);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor);

        var program = snapshot.Nodes.Single(n => n.Address == Compiled);

        Assert.Equal((TraceCompileNodeType.Statement, statement.Key, "Output Executor", executor.Key, "Program"),
                     (statement.Type, executor.Parent, executor.Field, program.Parent, program.Field));
    }

    [Fact]
    public void Tokenization_Is_Listed_Before_Parse_Without_Taking_Its_Nodes()
    {
        var parse = Stage("Parse", 0, 40, TraceStageRole.Parse);

        var compile = Stage("Compilation", 50, 100, TraceStageRole.Compilation);

        var tree = TraceCompileTree.Build(Build([], []), compile, [parse, compile], [], (_, _) => null);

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

        Dictionary<ulong, string> classes = new() { [Operator] = "CRelOp_QuerySpec", [OtherOperator] = "CScaOp_Const" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3), Construct(Child, "COptExpr", 3)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var top = tree.GetSnapshot(At(10)).Nodes.Single(n => n.Address == Child);

        Assert.Equal(("CScaOp_Const", true), (top.Title, top.Detail.StartsWith("Top", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_Comparison_Shows_Its_Comparison_Type()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1)],
                          [(2, Operator + 0x40, BitConverter.GetBytes(2)),
                           (5, Expression + 0x10, BitConverter.GetBytes(Operator)),
                           (20, Expression + 0x40, [1])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Expression, "COptExpr", 3)],
                                          (a, _) => a == Operator ? "CScaOp_Comp" : null);

        var node = GetNode(tree.GetSnapshot(At(10)), Expression);

        Assert.Equal(("CScaOp_Comp", "Equal"), (node.Title, node.Detail));
    }

    [Fact]
    public void An_Iterator_Hangs_Under_Its_Plan_Object()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Iterator, 0xE8, 140)],
                          [(50, Top + 0x0C, [1]), (150, Iterator + 0x10, BitConverter.GetBytes(Top)), (160, Top + 0x0C, [2])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Top, "CXteTop", 50), Construct(Iterator, "CQScanTopNew", 140)],
                                          (a, _) => a == Top ? "CXteTop" : null);

        var iterator = GetNode(tree.GetSnapshot(At(160)), Iterator);

        Assert.Equal((TraceCompileNodeType.Iterator, (long)Top, "Iterator"), (iterator.Type, iterator.Parent, iterator.Field));
    }

    [Fact]
    public void A_Call_That_Hands_An_Object_Memory_To_Fill_Links_Them_Once_It_Has_Run()
    {
        var store = Build([Block(Wrapper, 0xE8, 140), Block(Wrapped, 0x10, 140), Block(Iterator, 0xE8, 140)],
                          [(150, Wrapper + 0x08, BitConverter.GetBytes(Wrapped)),
                           (150, Wrapped, BitConverter.GetBytes(Iterator)),
                           (150, Iterator + 0x20, [1])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Wrapper, "CQScanProfileNew", 140), Construct(Iterator, "CQScanTopNew", 140)],
                                          (_, _) => null,
                                          fills: [(Iterator + 0x10, Wrapper, At(170), null)]);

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

        string? GetValue(ulong position) => tree.GetSnapshot(At(position), 2).Nodes.Single(n => n.Name == "COneColMD").Detail;

        Assert.Equal(("Id", "20"), (GetValue(160), GetValue(180)));
    }

    [Fact]
    public void An_Output_Row_Takes_Each_Column_From_The_Value_Its_Output_Program_Sends()
    {
        var column = BuildSentRow(valueClass: "CValOdsRow", hasProgram: true, isRun: true)
            .GetSnapshot(At(180), 2)
            .Nodes
            .Single(n => n.Name == "COneColMD");

        Assert.Equal("NULL", column.Detail);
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
    public void A_Client_Row_Hangs_The_Row_It_Writes_With_No_Box_For_Where_It_Sends()
    {
        var snapshot = BuildSentRow(valueClass: "CValOdsRow", isOperand: true, isRun: true).GetSnapshot(At(180), 2);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((snapshot.Nodes.Single(n => n.Address == Value).Key, false),
                     (column.Parent, snapshot.Nodes.Any(n => n.IsOutside)));
    }

    [Fact]
    public void A_Client_Row_An_Output_Program_Writes_Through_Hangs_Below_The_Box_That_Leads_To_It()
    {
        var snapshot = BuildSentRow(valueClass: "CValOdsRow", isOperand: true).GetSnapshot(At(180), 1);

        Assert.True(snapshot.Nodes.Single(n => n.Address == Value).IsOwned);
    }

    [Fact]
    public void A_Fill_Into_A_Sent_Row_Draws_No_Line_When_The_Same_Object_Fills_Its_Sender()
    {
        var snapshot = BuildSentRow(valueClass: "CValOdsRow",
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
        var snapshot = BuildSentRow(valueClass: "CValOdsRow", isOperand: true, isRun: true).GetSnapshot(At(180), 2);

        var sender = snapshot.Nodes.Single(n => n.Address == Value);

        var column = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal(("Query Output", "Query Output", true), (sender.Panel, column.Panel, column.IsOwned));
    }

    [Fact]
    public void A_Statement_Row_No_Executor_Writes_Into_Is_Left_Out()
    {
        var snapshot = BuildSentRow([(Top, Column, At(170))]).GetSnapshot(At(180));

        Assert.DoesNotContain(snapshot.Nodes, n => n.Address == Column || n.Name == "COneColMD");
    }

    [Fact]
    public void A_Statement_Row_A_Client_Row_Writes_Into_Is_Shown()
    {
        var snapshot = BuildSentRow([(Value, Column, At(170))], "CValOdsRow", isRun: true).GetSnapshot(At(180), 2);

        Assert.Contains(snapshot.Nodes, n => n.Address == Column);
    }

    [Fact]
    public void A_Client_Row_That_Writes_Into_No_Box_Draws_No_Box_For_Where_It_Sends()
    {
        var store = Build([Block(Iterator, 0x220, 140), Block(Value, 0x10, 140)],
                          [(150, Iterator + 0x168, BitConverter.GetBytes(Value)), (150, Value + 0x08, [1])]);

        Dictionary<ulong, string> classes = new() { [Value] = "CValOdsRow" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 1);

        Assert.Equal((true, false), (snapshot.Nodes.Any(n => n.Address == Value), snapshot.Nodes.Any(n => n.IsOutside)));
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
                                    (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1])],
                                   readAt is { } at ? [(at, Executor + 0x10, 8)] : [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 2);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor);

        Assert.Equal((true, isCollapsed, (long?)executor.Key),
                     (Contains(snapshot, Statement), executor.IsContainerCollapsed, executor.PanelRoot));
    }

    [Fact]
    public void A_Run_Starts_At_Its_Statement_Rather_Than_A_Stage_Box()
    {
        const ulong Statement = Top;

        var store = BuildWithReads([Block(Statement, 0x100, 1)],
                                   [(160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a));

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
            [Statement] = "CXStmtSelect",
            [Prepared] = "CXStmtPrepQuery",
            [Scan] = "CQueryScan"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CEsComp", 50),
                                           Construct(Prepared, "CXStmtPrepQuery", 100),
                                           Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a));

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

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Scan] = "CQueryScan" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110), Construct(Scan, "CQueryScan", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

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

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Scan] = "CQueryScan" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        var scan = nodes.Single(n => n.Field == "Query Scan");

        Assert.Equal((nodes.Single(n => n.Address == Statement).Key, 0UL, "CQueryScan"), (scan.Parent, scan.Address, scan.LayoutClass));
    }

    [Fact]
    public void A_Run_Draws_No_Line_To_An_Object_Two_Fields_That_Are_Off_Hold()
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        const ulong Session = Child;

        const ulong Row = Value;

        var layout = EngineLayout.Latest;

        ulong GetOffset(string className, string field) => (ulong)layout.GetStructure(className).Get(field).Offset;

        var store = BuildWithReads([Block(Statement, 0x100, 1),
                                    Block(Scan, 0x200, 140),
                                    Block(Iterator, 0x240, 140),
                                    Block(Rowset, 0x200, 140),
                                    Block(Session, 0x4C8, 140),
                                    Block(RowScanner, 0xD78, 140),
                                    Block(Row, 0x200, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (150, Scan + GetOffset("CQueryScan", "Root Iterator"), BitConverter.GetBytes(Iterator)),
                                    (150, Iterator + GetOffset("CQScanRowsetNew", "Rowset"), BitConverter.GetBytes(Rowset)),
                                    (150, Rowset + GetOffset("RowsetNewSS", "Data Set Session"), BitConverter.GetBytes(Session)),
                                    (150, Rowset + GetOffset("RowsetNewSS", "Row"), BitConverter.GetBytes(Row)),
                                    (150, Session + GetOffset("IndexDataSetSession", "Range Start Key"), BitConverter.GetBytes(Row)),
                                    (150, Session + GetOffset("IndexDataSetSession", "Range End Key"), BitConverter.GetBytes(Row)),
                                    (150, Session + GetOffset("IndexDataSetSession", "Row Scanner"), BitConverter.GetBytes(RowScanner)),
                                    (150, RowScanner + GetOffset("IndexRowScanner", "Root Page"), [0x90, 0x01, 0, 0, 1, 0]),
                                    (150, Row + GetOffset("BTreeRow", "Record"), BitConverter.GetBytes(RecordAddress)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "CXStmtSelect",
            [Scan] = "CQueryScan",
            [Iterator] = "CQScanRangeNew",
            [Rowset] = "RowsetNewSS",
            [Session] = "IndexDataSetSession",
            [RowScanner] = "IndexRowScanner",
            [Row] = "BTreeRow"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110),
                                           Construct(Scan, "CQueryScan", 140),
                                           Construct(Iterator, "CQScanRangeNew", 140),
                                           Construct(Rowset, "RowsetNewSS", 140),
                                           Construct(Session, "IndexDataSetSession", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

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

        Assert.Equal((session.Key, "User Information", "BTreeMgr", false),
                     (manager.Parent, manager.Field, manager.LayoutClass, session.Properties.Exists(p => p.Name == "User Information")));
    }

    [Fact]
    public void A_Run_Shows_An_Untyped_Pointer_That_Holds_Nothing_As_The_Class_It_Holds_Later()
    {
        var nodes = GetManagerSnapshot(170, Memory.History.MemoryHistoryStoreHelper.Calls((1, 165), (166, 300)));

        var session = nodes.Single(n => n.Address == Child);

        var manager = nodes.Single(n => n.Field == "User Information");

        Assert.Equal((session.Key, 0UL, "BTreeMgr", false),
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

        Assert.Equal((rowset.Key, 0UL, "IndexDataSetSession", true, false),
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

        Assert.Equal((session.Key, 0UL, "BTreeMgr", true), (manager?.Parent, manager?.Address, manager?.LayoutClass, manager?.IsEmpty));
    }

    [Fact]
    public void A_Run_Gives_A_Value_The_Length_Of_The_Longest_Value_It_Takes_During_The_Run()
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        var layout = EngineLayout.Latest;

        var root = (ulong)layout.GetStructure("CQueryScan").Get("Root Iterator").Offset;

        var remaining = (ulong)layout.GetStructure("CQScanTopNew").Get("Rows Remaining").Offset;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Scan, 0x200, 140), Block(Iterator, 0xE8, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (150, Scan + root, BitConverter.GetBytes(Iterator)),
                                    (150, Iterator + remaining, BitConverter.GetBytes(9L)),
                                    (160, Statement + 0x0C, [1]),
                                    (170, Iterator + remaining, BitConverter.GetBytes(10L))],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 165), (166, 300)));

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "CXStmtSelect",
            [Scan] = "CQueryScan",
            [Iterator] = "CQScanTopNew"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110),
                                           Construct(Scan, "CQueryScan", 140),
                                           Construct(Iterator, "CQScanTopNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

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
                                    (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1])],
                                   [(170, Executor + 0x10, 8)],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          writers: isLatest
                                                       ? [(Executor, Column, At(160)), (ClientRow, Column, At(175))]
                                                       : [(ClientRow, Column, At(160)), (Executor, Column, At(175))]);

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
                                    (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                                    (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          writers: [(ClientRow, Column, At(160))]);

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CXStmtSelect"] = new HashSet<string> { "Output Executor" }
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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Wrapper, "CQScanProfileNew", 140), Construct(Iterator, "CQScanTopNew", 140)],
                                          (_, _) => null);

        var snapshot = tree.GetSnapshot(At(160), 1);

        var iterator = GetNode(snapshot, Iterator);

        Assert.Equal((TraceCompileNodeType.Iterator, (long)Wrapper, "Inputs"), (iterator.Type, iterator.Parent, iterator.Field));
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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Wrapper, "CQScanProfileNew", 140),
                                           Construct(Iterator, "CQScanTopNew", 140),
                                           Construct(Child, "CQScanTopNew", 140)],
                                          (_, _) => null);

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

        Dictionary<ulong, string> classes = new() { [Top] = "CXteTop", [Range] = "CXteRange" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Wrapper, "CQScanProfileNew", 140),
                                           Construct(Iterator, "CQScanTopNew", 140),
                                           Construct(Child, "CQScanProfileNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanProfileNew"] = new HashSet<string> { "Plan Object" },
                                                ["CXteTop"] = new HashSet<string> { "Inputs" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = tree.GetSnapshot(At(160), 1, fields).Nodes;

        var (parentPlan, plan) = (nodes.Single(n => n.Address == Top), nodes.Single(n => n.Address == Range));

        Assert.Equal(((long?)Wrapper, (long?)Child, (long)Child, "Plan Object", true),
                     (parentPlan.Container, plan.Container, plan.Parent, plan.Field, parentPlan.Links.Contains(plan.Key)));
    }

    [Fact]
    public void A_Count_Replaces_Its_Expression_Once_It_Is_Worked_Out()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Executor, 0x58, 140), Block(Compiled, 0x80, 50)],
                          [(50, Compiled + 0x20, [1]),
                           (145, Iterator + 0x78, BitConverter.GetBytes(0L)),
                           (150, Iterator + 0x90, BitConverter.GetBytes(Executor)),
                           (150, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                           (155, Iterator + 0x78, BitConverter.GetBytes(100L)),
                           (160, Compiled + 0x20, [2])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTopNew", 140), Construct(Compiled, "CEsComp", 50)],
                                          (a, _) => a == Executor ? "CEsExec" : null);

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

        var tree = TraceCompileTree.Build(Build([], []),
                                          Compile,
                                          stages,
                                          [],
                                          (_, _) => null,
                                          getRows: (_, from, to) =>
                                          {
                                              asked = (from, to);

                                              return [new TracePoint(At(175), 0), new TracePoint(At(185), 0)];
                                          });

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
    public void A_Run_Shows_What_Shutdown_Writes()
    {
        const ulong Statement = Top;

        const ulong Scan = Iterator;

        var store = BuildWithReads([Block(Statement, 0x100, 1), Block(Scan, 0x200, 140)],
                                   [(160, Statement + 0x0C, [1]), (260, Statement + 0xC0, BitConverter.GetBytes(Scan))],
                                   [],
                                   Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)));

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Scan] = "CQueryScan" };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110), Construct(Scan, "CQueryScan", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var scan = tree.GetSnapshot(At(280), 2).Nodes.Single(n => n.Field == "Query Scan");

        Assert.Equal(Scan, scan.Address);
    }

    [Fact]
    public void A_Program_Run_By_An_Executor_Takes_Its_Input_Values_As_Operands()
    {
        var snapshot = BuildExecution().GetSnapshot(At(160));

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

        Assert.Equal(((long)Compiled, "Operands", false),
                     (value.Parent, value.Field, snapshot.Nodes.Any(n => n.Name == "CValComp")));
    }

    [Fact]
    public void A_Variant_Load_Leads_To_The_Slot_Its_Executor_Points_At_In_Place_Of_The_Stub_Input_Value()
    {
        var snapshot = BuildExecution(isVariant: true, isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal((false, true, "42"),
                     (snapshot.Nodes.Any(n => n.Name is "CValConstXVar" or "CValComp"), load.Links.Contains(buffer.Key), load.Detail));
    }

    [Fact]
    public void A_Pointer_Array_Field_Lists_Each_Element_With_Its_Index_And_Address()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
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

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

        Assert.Equal((executor.Key, "Operand Values", false),
                     (value.Parent, value.Field, snapshot.Nodes.Any(n => n.Name == "CValComp")));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_Value_An_Executor_Compares_Itself_Starts_Folded_Into_Its_Row(bool hasInstructions, bool expected)
        => Assert.Equal(expected,
                        BuildExecution(hasInstructions: hasInstructions).GetSnapshot(At(160))
                                                                        .Nodes.Single(n => n.Name == "CValConstXVar")
                                                                        .IsCollapsed);

    [Fact]
    public void A_Value_That_Holds_Its_Direct_Value_Itself_Stays_And_Shows_It()
    {
        var snapshot = BuildExecution(hasInstructions: false, ownsDirectValue: true).GetSnapshot(At(160));

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

        Assert.Equal((executor.Key, "Operand Values", "50"), (value.Parent, value.Field, value.Value));
    }

    [Fact]
    public void A_Fast_Program_Lists_The_Compare_Function_And_The_Outcome_It_Matches()
    {
        var snapshot = BuildExecution(hasInstructions: false, fastEvaluation: 1).GetSnapshot(At(160));

        var function = snapshot.Nodes.Single(n => n.Name == "FastFunction");

        Assert.Equal(((long)Compiled, "CXVariantCompare<56,56>::Compare", "Greater Than"),
                     (function.Parent, function.Title, function.Detail));
    }

    [Fact]
    public void A_Program_That_Is_Not_Fast_Does_Not_Read_Its_Fast_Functions()
    {
        var snapshot = BuildExecution(hasInstructions: false, fastEvaluation: 0).GetSnapshot(At(160));

        Assert.DoesNotContain(snapshot.Nodes, n => n.Name == "FastFunction");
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
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0xA0, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x20, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x28, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x40, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x48, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x60, BitConverter.GetBytes(ContainsHandler)),
                           (5, Instructions + 0x68, BitConverter.GetBytes(2)),
                           (5, Instructions + 0x80, new byte[0x20]),
                           (40, Compiled + 0x20, [1])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (_, _) => null,
                                          getSymbol: a => a == LoadHandler ? "GetData" : a == ContainsHandler ? "BlContainsStrStr" : null);

        var snapshot = tree.GetSnapshot(At(10));

        var roles = Enumerable.Range(0, 3)
                              .Select(i => snapshot.Nodes.Single(n => n.Address == Instructions + (ulong)(i * 0x20)))
                              .Select(n => n.Detail.Split(" \u00B7 ")[0]);

        Assert.Equal("String,Pattern,Escape", string.Join(",", roles));
    }

    [Fact]
    public void An_Instruction_Lists_The_Values_It_Takes_And_The_Value_It_Leaves()
    {
        var snapshot = BuildInstructions().GetSnapshot(At(10));

        var stacks = Enumerable.Range(0, 5)
                               .Select(i => snapshot.Nodes.Single(n => n.Address == Instructions + (ulong)(i * 0x20)).Stack);

        Assert.Equal("Push 1|Push 1|Pop 2, Push 1|Pop 1|", string.Join("|", stacks));
    }

    [Fact]
    public void A_Table_Column_Turned_Off_Leaves_Its_Heading_And_Cells_Out()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>(),
                                            new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CXCodeInst"] = new HashSet<string> { "Operand", "Stack" }
                                            });

        var load = BuildInstructions().GetSnapshot(At(10), fields: fields).Nodes.Single(n => n.Address == Instructions);

        Assert.Equal(("Handler,", 0, string.Empty), (string.Join(",", load.Headings), load.Cells.Count, load.Detail));
    }

    private static TraceCompileTree BuildInstructions()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0xA0, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x20, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x28, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x40, BitConverter.GetBytes(CompareHandler)),
                           (5, Instructions + 0x48, BitConverter.GetBytes(1)),
                           (5, Instructions + 0x60, BitConverter.GetBytes(ContainsHandler)),
                           (5, Instructions + 0x68, BitConverter.GetBytes(1)),
                           (5, Instructions + 0x80, new byte[0x20]),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> symbols = new()
        {
            [LoadHandler] = "GetData",
            [CompareHandler] = "CTEsCompare<Int,Int>::BlCompareXcArgArg",
            [ContainsHandler] = "BranchPopXcXcBl"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      [Compile],
                                      [Construct(Compiled, "CEsComp", 3)],
                                      (_, _) => null,
                                      getSymbol: symbols.GetValueOrDefault);
    }

    [Fact]
    public void An_In_Row_Value_Is_Named_By_Its_Reference_And_Lists_The_Record_Its_Last_Load_Read()
    {
        var tree = BuildInRowExecution(isRun: true);

        var (before, after) = (tree.GetSnapshot(At(150), 2), tree.GetSnapshot(At(160), 2));

        Assert.Equal(("TextField", "TextField", (string?)null, "(1:100:3)"),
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
        var slot = new byte[0x18];

        slot[0] = status;

        slot[1] = type;

        BitConverter.GetBytes(value).CopyTo(slot, 0x08);

        var found = BuildInRowExecution(slot, isRun: true).GetSnapshot(At(155), 2, fields: ShowEvaluationStack)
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

        var watches = new TraceCompileWatchMap(snapshot.Nodes).GetWatches(executor, "Evaluation Stack", 0);

        Assert.Equal(new[] { (Stack, 0x20) }, watches.Select(w => GetWatchAddress(tree, w)));
    }

    [Fact]
    public void A_Range_Key_Shows_The_Value_It_Points_At_Until_The_Stack_Is_Gone()
    {
        var store = Build([Block(Value, 0x90, 150), Block(Range, 0x28, 150), Block(Stack, 0x20, 160, 170)],
                          [(150, Value + 0x78, BitConverter.GetBytes(Range)),
                           (160, Stack, [0x00, 0x38]),
                           (160, Stack + 0x08, BitConverter.GetBytes(42L)),
                           (161, Range, BitConverter.GetBytes(Stack)),
                           (162, Range + 0x08, BitConverter.GetBytes(Stack))]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Value, "CValFetchByKey", 150)],
                                          (a, _) => a == Range ? "CRangeArgs" : null);

        var (during, after) = (tree.GetSnapshot(At(165)), tree.GetSnapshot(At(180)));

        string? GetKey(TraceCompileSnapshot snapshot, string name)
            => snapshot.Nodes.Single(n => n.Address == Range).Properties.SingleOrDefault(p => p.Name == name)?.Value;

        Assert.Equal(("42", "42", true),
                     (GetKey(during, "Start Key"),
                      GetKey(during, "End Key"),
                      GetKey(after, "Start Key")?.StartsWith($"0x{Stack:X16}", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_Range_Key_That_Points_At_Nothing_Is_Listed_Once()
    {
        var store = Build([Block(Value, 0x90, 150), Block(Range, 0x28, 150)],
                          [(150, Value + 0x78, BitConverter.GetBytes(Range)), (161, Range, new byte[16])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Value, "CValFetchByKey", 150)],
                                          (a, _) => a == Range ? "CRangeArgs" : null);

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
                           Block(Constant, 0x20, 150)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Value)),
                           (150, Value + 0x08, BitConverter.GetBytes(Table)),
                           (150, Table + 0x18, BitConverter.GetBytes(Inputs)),
                           (150, Inputs, BitConverter.GetBytes(Constant)),
                           (155, Constant, [0x00, 0x34]),
                           (155, Constant + 0x08, BitConverter.GetBytes(5000L))])
            .WithLayout(ParameterLayout);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanMergeJoinNew", 140), Construct(Value, "CValParamNth", 150)],
                                          (a, _) => a == Table ? "CExecParamTbl" : a == Constant ? "CXVariant" : null);

        var parameter = tree.GetSnapshot(At(160), 2, ShowTestParameter).Nodes.Single(n => n.Address == Constant);

        Assert.Equal(("Parameters", "5000", true), (parameter.Field, parameter.Value, parameter.IsHeld));
    }

    private static TraceCompileFields ShowTestParameter { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CQScanMergeJoinNew"] = new HashSet<string> { "Test Parameter" } },
            new Dictionary<string, IReadOnlySet<string>>());

    private static EngineLayout ParameterLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nCQScanMergeJoinNew|Test Parameter|0x1E0|8|*CValParamNth||\n"));

    [Fact]
    public void An_Embedded_Variant_Shown_As_A_Property_Shows_Its_Value_In_Its_Own_Type()
    {
        var store = Build([Block(Iterator, 0x200, 140)],
                          [(150, Iterator + 0x1E0, [0x00, 0x68]),
                           (150, Iterator + 0x1E8, BitConverter.GetBytes(1L)),
                           (170, Iterator + 0x1E0, [0x03])])
            .WithLayout(VariantPropertyLayout);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanMergeJoinNew", 140)],
                                          (_, _) => null);

        string? GetResult(ulong position)
            => tree.GetSnapshot(At(position), 2, ShowTestResult)
                   .Nodes.Single(n => n.Address == Iterator)
                   .Properties.SingleOrDefault(p => p.Name == "Test Result")?.Value;

        Assert.Equal(("True", "NULL"), (GetResult(160), GetResult(180)));
    }

    private static TraceCompileFields ShowTestResult { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CQScanMergeJoinNew"] = new HashSet<string> { "Test Result" } },
            new Dictionary<string, IReadOnlySet<string>>());

    private static EngineLayout VariantPropertyLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nCQScanMergeJoinNew|Test Result|0x1E0|0x20|CXVariant||\n"));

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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Value, "CValParamNth", 150)],
                                          (a, _) => a == Table ? "CExecParamTbl" : a == Reference ? "ParamID" : null);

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

        TraceCompileSnapshotNode GetExecutor(ulong position) => tree.GetSnapshot(At(position)).Nodes.Single(n => n.Name == "CEsExec");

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

        TraceCompileSnapshotNode GetExecutor(ulong position) => tree.GetSnapshot(At(position)).Nodes.Single(n => n.Name == "CEsExec");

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

    private static TraceCompileFields ShowEvaluationStack { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CEsExec"] = new HashSet<string> { "Evaluation Stack" } },
            new Dictionary<string, IReadOnlySet<string>>());

    [Fact]
    public void A_Row_Buffer_Lists_Its_Slots_And_A_Value_Reading_It_Links_To_It()
    {
        var snapshot = BuildExecution(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

        Assert.Equal(((long)Iterator, "Column 1", "42", true, true, "42", "42"),
                     (buffer.Parent,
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

        var watches = new TraceCompileWatchMap(snapshot.Nodes).GetWatches(buffer, "Slots", 0);

        Assert.Equal(new[] { (RowBuffer, 0x20), (Iterator + 0x80, 8) }, watches.Take(2).Select(w => GetWatchAddress(tree, w)));
    }

    private static (ulong Address, int Length) GetWatchAddress(TraceCompileTree tree, TraceCompileWatch watch)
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

        Assert.Equal([slot.Key], snapshot.Nodes.Single(n => n.Name == "CValConstXVar").Sources);
    }

    [Fact]
    public void A_Written_Row_Takes_Its_Columns_From_The_Object_That_Wrote_It()
    {
        var snapshot = BuildSentRow(isRun: true).GetSnapshot(At(180), 2);

        var executor = snapshot.Nodes.Single(n => n.Address == Executor).Key;

        var column = snapshot.Nodes.Single(n => n.Name == "COneColMD");

        Assert.Equal(($"{executor}", $"{executor}"), (string.Join(",", column.Sources), string.Join(",", column.Via)));
    }

    [Fact]
    public void A_Row_Buffer_Slot_Holds_Its_Value_And_A_Value_Reading_It_Only_Refers_To_It()
    {
        var snapshot = BuildExecution(isRun: true).GetSnapshot(At(160), 2);

        var buffer = snapshot.Nodes.Single(n => n.Name == "Prefetch Buffer");

        var slot = snapshot.Nodes.Single(n => n.Parent == buffer.Key);

        var value = snapshot.Nodes.Single(n => n.Name == "CValConstXVar");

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
    public void A_Sort_Insert_Feeds_The_Record_Pages_Of_Its_Sort_From_The_Column_The_Store_Writes()
    {
        var snapshot = BuildSortInsert(isRun: true).GetSnapshot(At(160), 2);

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        var store = snapshot.Nodes.Single(n => n.Address == Instructions + 0x20);

        var binding = snapshot.Nodes.Single(n => n.Address == Columns);

        var page = snapshot.Nodes.Single(n => n.Field == "Record Pages");

        Assert.Equal(($"{load.Key}", true, $"{binding.Key}", true),
                     (string.Join(",", binding.Sources), binding.Via.Contains(store.Key), string.Join(",", page.Sources), page.IsFed));
    }

    [Fact]
    public void A_Run_Draws_No_Line_From_A_Box_Without_A_Field_To_Name_It()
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
            => tree.GetSnapshot(At(180), 2, flowsAfter: At(after)).Nodes.Single(n => n.Name == "COneColMD").IsUpdated;

        Assert.Equal((true, false), (IsUpdated(172), IsUpdated(176)));
    }

    [Fact]
    public void An_Instruction_Is_Updated_When_Its_Executor_Moves_On_To_It()
    {
        var tree = BuildInRowExecution(isRun: true);

        (bool Load, bool Contains, bool Value) GetUpdated(ulong after)
        {
            var snapshot = tree.GetSnapshot(At(160), 2, flowsAfter: At(after));

            return (snapshot.Nodes.Single(n => n.Address == Instructions).IsUpdated,
                    snapshot.Nodes.Single(n => n.Address == Instructions + 0x20).IsUpdated,
                    GetNode(snapshot, RuntimeValue).IsUpdated);
        }

        Assert.Equal(((false, true, false), (true, true, false)), (GetUpdated(154), GetUpdated(150)));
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
                     (snapshot.Nodes.Single(n => n.Address == Instructions).IsUpdated,
                      snapshot.Nodes.Single(n => n.Address == Instructions + 0x20).IsUpdated));
    }

    private static TraceCompileTree BuildFetch(bool isRowReleased = false, bool isRun = false)
    {
        const ulong Row = Table;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x100, 140),
                           Block(Row, 0x60, 140),
                           Block(Bindings, 0x110, 140),
                           Block(Columns, 0x50, 140),
                           Block(RowBuffer, 0x40, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset)),
                           (150, Iterator + 0x80, BitConverter.GetBytes(RowBuffer)),
                           (150, Iterator + 0x88, BitConverter.GetBytes(Bindings)),
                           (150, Bindings + 0x60, BitConverter.GetBytes((ushort)1)),
                           (150, Bindings + 0x70, BitConverter.GetBytes(Columns)),
                           (150, Columns, GetFetchColumn()),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           (154, Row + 0x50, BitConverter.GetBytes(RecordAddress)),
                           (155, RowBuffer + 0x08, BitConverter.GetBytes(42L)),
                           (158, Row + 0x50, BitConverter.GetBytes(0UL)),
                           .. isRowReleased ? [(158UL, Rowset + 0xB8, BitConverter.GetBytes(0UL))] : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetNewSS", [Row] = "BTreeRow" };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages(150) : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanRangeNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      fills: [(Rowset + 0xB8, RowBuffer + 0x20, At(155), null)],
                                      getRecord: (a, p) => a == RecordAddress && p == At(155) ? "(1:100:3)" : null);
    }

    private static TraceCompileTree BuildTopNFetch(bool isRun = false)
    {
        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x100, 140),
                           Block(Bindings, 0x110, 140),
                           Block(Columns, 0x50, 140),
                           Block(RowBuffer, 0x40, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset)),
                           (150, Iterator + 0x80, BitConverter.GetBytes(RowBuffer)),
                           (150, Iterator + 0x88, BitConverter.GetBytes(Bindings)),
                           (150, Bindings + 0x60, BitConverter.GetBytes((ushort)1)),
                           (150, Bindings + 0x70, BitConverter.GetBytes(Columns)),
                           (150, Columns, GetFetchColumn()),
                           (154, Rowset + 0x48, BitConverter.GetBytes(RecordAddress)),
                           (155, RowBuffer + 0x08, BitConverter.GetBytes(42L)),
                           (158, Rowset + 0x48, BitConverter.GetBytes(RecordAddress + 0x7E))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetTopN" };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanTopSortNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      fills: [(Rowset, RowBuffer, At(155), null)],
                                      getRecord: (a, p) => a == RecordAddress && p == At(155) ? SortRecord : null);
    }

    private static TraceCompileTree BuildTopNSort(ulong? pagesFreedAt = null, bool isRun = false)
    {
        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x100, 140),
                           Block(TopNDescriptor, 0x50, 140),
                           Block(SortDescriptor, 0x260, 140),
                           Block(SortPage, 0x1000, 140, pagesFreedAt),
                           Block(ComparePage, 0x1000, 140, pagesFreedAt)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset)),
                           (150, Rowset + 0x10, BitConverter.GetBytes(TopNDescriptor)),
                           (150, TopNDescriptor + 0x20, BitConverter.GetBytes(SortDescriptor)),
                           (150, SortDescriptor + 0x58, BitConverter.GetBytes((ushort)0x7E)),
                           (151, RecordAddress, [0x10]),
                           (152, ComparePage + 0x08, BitConverter.GetBytes(RecordAddress)),
                           (154, Rowset + 0x48, BitConverter.GetBytes(RecordAddress))],
                          owners: [0, 0, Iterator, Iterator, Iterator, Iterator]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetTopN",
            [TopNDescriptor] = "TOPNDES",
            [SortDescriptor] = "SORTDES"
        };

        List<(int Block, TraceSortPartType Type)> pages =
        [
            (GetBlock(store, SortPage), TraceSortPartType.RecordPage),
            (GetBlock(store, ComparePage), TraceSortPartType.ComparePage)
        ];

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanTopSortNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getRecord: (a, _) => a == RecordAddress ? SortRecord : null,
                                      getSortPages: i => i == Iterator ? pages : []);
    }

    private static TraceCompileTree BuildSortInsert(bool isRun = false)
    {
        const ulong RowNoHrow = Name;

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
                           Block(Instructions, 0x60, 1),
                           Block(Inputs, 0x10, 1),
                           Block(RowNoHrow, 0x50, 1),
                           Block(Constant, 0x58, 1),
                           Block(Bindings, 0x80, 1),
                           Block(Columns, 0x50, 1),
                           .. statement],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset)),
                           (150, Iterator + 0x1F0, BitConverter.GetBytes(Executor)),
                           (150, Rowset + 0x18, BitConverter.GetBytes(SortDescriptor)),
                           (150, SortDescriptor + 0x58, BitConverter.GetBytes((ushort)0x7E)),
                           (151, RecordAddress, [0x10]),
                           (152, ComparePage + 0x08, BitConverter.GetBytes(RecordAddress)),
                           (154, Rowset + 0x170, BitConverter.GetBytes(RecordAddress)),
                           (150, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                           (5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + 0x28, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + 0x30, BitConverter.GetBytes(2)),
                           (5, Inputs, BitConverter.GetBytes(RowNoHrow)),
                           (5, Inputs + 8, BitConverter.GetBytes(Constant)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x0C, BitConverter.GetBytes(0)),
                           (5, Instructions + 0x20, BitConverter.GetBytes(StoreHandler)),
                           (5, Instructions + 0x28, BitConverter.GetBytes(1)),
                           (5, Instructions + 0x2C, BitConverter.GetBytes(0)),
                           (4, Instructions + 0x40, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x40, new byte[0x10]),
                           (5, RowNoHrow + 0x08, [1]),
                           (5, RowNoHrow + 0x28, BitConverter.GetBytes(Bindings)),
                           (5, Bindings, BitConverter.GetBytes(0x10000UL)),
                           (5, Bindings + 0x60, BitConverter.GetBytes((ushort)1)),
                           (5, Bindings + 0x70, BitConverter.GetBytes(Columns)),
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
            [RowNoHrow] = "CValRowNoHrow",
            [Constant] = "CValEsConstXVar",
            [Bindings] = "AccBindings",
            [Top] = "CXStmtSelect",
            [Range] = "CQueryScan"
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
            ? [Construct(Top, "CXStmtSelect", 110), Construct(Range, "CQueryScan", 140)]
            : [];

        return TraceCompileTree.Build(store,
                                      Compile,
                                      stages,
                                      [Construct(Compiled, "CEsComp", 3), Construct(Iterator, "CQScanSortNew", 140), .. constructions],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getSymbol: a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null,
                                      getRecord: (a, _) => a == RecordAddress ? SortRecord : null,
                                      getSortPages: i => i == Iterator ? pages : []);
    }

    private static (ulong, ulong, byte[])[] GetFetchWrites()
        => [(150, Iterator + 0x80, BitConverter.GetBytes(RowBuffer)),
            (150, Iterator + 0x88, BitConverter.GetBytes(Bindings)),
            (150, Bindings + 0x60, BitConverter.GetBytes((ushort)1)),
            (150, Bindings + 0x70, BitConverter.GetBytes(Columns)),
            (150, Columns, GetFetchColumn()),
            (155, RowBuffer + 0x08, BitConverter.GetBytes(42L))];

    private static byte[] GetFetchColumn()
    {
        var column = new byte[0x50];

        BitConverter.GetBytes(4).CopyTo(column, 0x00);

        BitConverter.GetBytes((ushort)1).CopyTo(column, 0x04);

        BitConverter.GetBytes(8).CopyTo(column, 0x28);

        BitConverter.GetBytes((ushort)4).CopyTo(column, 0x3C);

        column[0x3E] = 0x38;

        BitConverter.GetBytes(1u).CopyTo(column, 0x40);

        return column;
    }

    [Fact]
    public void A_Pointer_To_A_Second_Virtual_Table_Leads_To_The_Object()
    {
        const ulong Statement = Top;

        var store = Build([Block(Statement, 0x100, 1), Block(Executor, 0x88, 1), Block(Compiled, 0x80, 1)],
                          [(50, Compiled, BitConverter.GetBytes(PrimaryVtable)),
                           (50, Compiled + 0x08, BitConverter.GetBytes(InterfaceVtable)),
                           (130, Executor + 0x10, BitConverter.GetBytes(Compiled + 0x08)),
                           (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
                           (160, Statement + 0x0C, [1]),
                           (160, Compiled + 0x20, [2])]);

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          getSymbol: v => v is PrimaryVtable or InterfaceVtable ? "CEsComp::`vftable'" : null);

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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Expression, "COptExpr", 3), Construct(Statement, "CXStmtSelect", 110)],
                                          (a, p) => a == Statement ? "CXStmtSelect" : a == Expression && p >= At(140) ? "CEsExec" : null);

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
                           (150, Rowset + 0x08, [1]),
                           (150, Rowset + 0xC8, BitConverter.GetBytes(RowsetHoBtId))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetNewSS", [Range] = "CXteRange", [ObjectName] = "CTableAlias" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var rowset = tree.GetSnapshot(At(160), 2).Nodes.Single(n => n.Name == "RowsetNewSS");

        Assert.Equal("HeapTable \u00B7 ix_HeapTable_TextField", rowset.Value);
    }

    [Fact]
    public void A_Multi_Range_Enumerator_Lists_Each_Range_It_Holds()
    {
        var snapshot = BuildMultiRange();

        var owner = snapshot.Nodes.Single(n => n.Name == "CRangeEnumeratorMult");

        var elements = snapshot.Nodes.Where(n => n.Parent == owner.Key).OrderBy(n => n.Index).ToList();

        var ranges = elements.Select(e => snapshot.Nodes.Single(n => n.Parent == e.Key).Address);

        Assert.Equal((true, "0,1,2", $"{Rowset},{Executor},{Value}"),
                     (owner.IsList, string.Join(",", elements.Select(e => e.Index)), string.Join(",", ranges)));
    }

    [Fact]
    public void A_Range_Element_Names_The_Range_It_Leads_To_And_Lists_Its_Range_Index()
    {
        var snapshot = BuildMultiRange();

        var owner = snapshot.Nodes.Single(n => n.Name == "CRangeEnumeratorMult");

        var elements = snapshot.Nodes.Where(n => n.Parent == owner.Key).OrderBy(n => n.Index).ToList();

        string GetCells(string name) => string.Join(",", elements.Select(e => e.Cells.Single(c => c.Name == name).Value));


        var isAddress = elements.Any(e => e.Cells.Single(c => c.Name == "Range").Address is not null);

        Assert.Equal(("CRangeEnumeratorSingle,CRangeEnumeratorSingle,CRangeEnumeratorSingle", "0,1,2", false),
                     (GetCells("Range"), GetCells("Range Index"), isAddress));
    }

    [Fact]
    public void A_Switch_Lists_Each_Value_With_A_Static_Value_Among_Them()
    {
        var snapshot = BuildSwitch(0).GetSnapshot(At(160), 1);

        var owner = snapshot.Nodes.Single(n => n.Name == "CValSwitch");

        var values = snapshot.Nodes.Where(n => n.Parent == owner.Key && n.Field == "Values").OrderBy(n => n.Index).ToList();

        Assert.Equal(("0,1,2", "CValConstXVar,CValQPNull,CValConstXVar", "NULL"),
                     (string.Join(",", values.Select(v => v.Index)), string.Join(",", values.Select(v => v.Name)), values[1].Detail));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Switch_Lists_Its_Selector_And_Marks_The_Value_It_Selects(int selected)
    {
        var snapshot = BuildSwitch(selected, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch);

        var owner = snapshot.Nodes.Single(n => n.Name == "CValSwitch");

        Assert.Equal(("Values", selected, $"{selected}"),
                     (owner.CurrentList, owner.CurrentIndex, owner.Properties.Single(p => p.Name == "Selector").Value));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "NULL")]
    public void A_Switch_Takes_The_Value_Of_The_Value_It_Selects(int selected, string? expected)
        => Assert.Equal(expected,
                        BuildSwitch(selected, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch)
                                                          .Nodes
                                                          .Single(n => n.Name == "CValSwitch")
                                                          .Value);

    [Fact]
    public void A_Switch_Links_A_Repeated_Value_At_Its_Index()
    {
        var snapshot = BuildSwitch(2, isNullRepeated: true, isRun: true).GetSnapshot(At(160), 2, ShowTestSwitch);

        var owner = snapshot.Nodes.Single(n => n.Name == "CValSwitch");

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

        var owner = snapshot.Nodes.Single(n => n.Name == "CValSwitch");

        var values = snapshot.Nodes.Where(n => n.Parent == owner.Key && n.Field == "Values").OrderBy(n => n.Index).ToList();

        Assert.Equal([TraceCompileNodeType.EmbeddedObject, TraceCompileNodeType.LinkedObject], values.Select(v => v.Type));
    }

    private const ulong StaticValue = 0x7FF8_0000_7000;

    private static TraceCompileFields ShowTestSwitch { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CQScanMergeJoinNew"] = new HashSet<string> { "Test Switch" } },
            new Dictionary<string, IReadOnlySet<string>>());

    private static EngineLayout SwitchLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nBase|CValSwitch|CValExec"
                                                              + "\nBase|CValQPNull|CVal"
                                                              + "\nCValSwitch|Values|0x08|8|**CVal[]||"
                                                              + "\nCValSwitch|Selector|0x10|8|Pointer||"
                                                              + "\nCQScanMergeJoinNew|Test Switch|0x1E0|8|*CValSwitch||\n"));

    private static TraceCompileTree BuildSwitch(int selected, bool isNullRepeated = false, bool isRun = false)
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
                           (155, Iterator + 0x138, BitConverter.GetBytes(selected))])
            .WithLayout(SwitchLayout);

        Dictionary<ulong, string> classes = new()
        {
            [Switch] = "CValSwitch",
            [First] = "CValConstXVar",
            [Third] = "CValConstXVar"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanMergeJoinNew", 140),
                                       Construct(Switch, "CValSwitch", 142),
                                       Construct(First, "CValConstXVar", 143),
                                       Construct(Third, "CValConstXVar", 144)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getStaticClass: a => a == StaticValue ? "CValQPNull" : null);
    }

    [Fact]
    public void An_Object_A_User_Embed_Line_Leads_To_Shows_Its_Fields_As_Rows_Inside_Its_Owner()
    {
        const ulong Owner = Value;

        const ulong Embedded = Inputs;

        var store = Build([Block(Iterator, 0x200, 140), Block(Owner, 0x20, 140), Block(Embedded, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x08, BitConverter.GetBytes(Embedded)),
                           (150, Embedded + 0x08, BitConverter.GetBytes(7))])
            .WithLayout(EmbedLayout);

        Dictionary<ulong, string> classes = new() { [Owner] = "EmbedTestOwner", [Embedded] = "EmbedTestObject" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanMergeJoinNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["EmbedTestObject"] = new HashSet<string> { "Test Count" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        TraceCompileDefinition.SetUser(TraceCompileDefinition.Read("user.definition.psv",
                                                                   "Version|All\r\nField|EmbedTestOwner|Test Key|Embed\r\n"));

        try
        {
            var snapshot = tree.GetSnapshot(At(160), 1, fields);

            var owner = snapshot.Nodes.Single(n => n.Name == "EmbedTestOwner");

            var embedded = snapshot.Nodes.Single(n => n.Name == "EmbedTestObject");

            Assert.Equal((TraceCompileNodeType.EmbeddedObject, true, owner.Key, "Test Key", "7", 0),
                         (embedded.Type,
                          embedded.IsNested,
                          embedded.Parent,
                          embedded.Field,
                          embedded.Properties.SingleOrDefault(p => p.Name == "Test Count")?.Value,
                          embedded.Cells.Count));
        }
        finally
        {
            TraceCompileDefinition.SetUser(null);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Object_Inside_Its_Owner_Is_A_Member_Row_Until_An_Embed_Line_Draws_It_There(bool isEmbedded)
    {
        const ulong Owner = Value;

        var store = Build([Block(Iterator, 0x200, 140), Block(Owner, 0x20, 140)],
                          [(150, Iterator + 0x1E0, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x10, BitConverter.GetBytes(7))])
            .WithLayout(MemberLayout);

        Dictionary<ulong, string> classes = new() { [Owner] = "MemberTestOwner" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanMergeJoinNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["MemberTestOwner"] = new HashSet<string> { "Test Member" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        TraceCompileDefinition.SetUser(isEmbedded
                                           ? TraceCompileDefinition.Read("user.definition.psv",
                                                                         "Version|All\r\nField|MemberTestOwner|Test Member|Embed\r\n")
                                           : null);

        try
        {
            var nodes = tree.GetSnapshot(At(160), 1, fields).Nodes;

            var owner = nodes.Single(n => n.Name == "MemberTestOwner");

            Assert.Equal((isEmbedded ? null : (bool?)true, isEmbedded),
                         (owner.Properties.SingleOrDefault(p => p.Name == "Test Member")?.IsMember,
                          nodes.Any(n => n.Name == "MemberTestObject" && n.Parent == owner.Key && n.Field == "Test Member")));
        }
        finally
        {
            TraceCompileDefinition.SetUser(null);
        }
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
                           (150, SecondLeaf + 0x08, BitConverter.GetBytes(2))])
            .WithLayout(PathLayout);

        Dictionary<ulong, string> classes = new()
        {
            [Owner] = "PathTestOwner",
            [First] = "PathTestObject",
            [Second] = "PathTestObject",
            [FirstLeaf] = "PathTestLeaf",
            [SecondLeaf] = "PathTestLeaf"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanMergeJoinNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>(),
                                            new Dictionary<string, IReadOnlySet<string>>(),
                                            new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanMergeJoinNew > Test Owner > First"] = new HashSet<string> { "Test Count" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanMergeJoinNew > Test Owner > Second"] = new HashSet<string> { "Test Target" }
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

    private static EngineLayout PathLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nPathTestOwner|First|0x08|8|*PathTestObject||"
                                                              + "\nPathTestOwner|Second|0x10|8|*PathTestObject||"
                                                              + "\nPathTestObject|Test Count|0x08|4|Number||"
                                                              + "\nPathTestObject|Test Target|0x10|8|*PathTestLeaf||"
                                                              + "\nPathTestLeaf|Leaf Count|0x08|4|Number||"
                                                              + "\nCQScanMergeJoinNew|Test Owner|0x1E0|8|*PathTestOwner||\n"));

    private static EngineLayout EmbedLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nEmbedTestOwner|Test Key|0x08|8|*EmbedTestObject||"
                                                              + "\nEmbedTestObject|Test Count|0x08|4|Number||"
                                                              + "\nCQScanMergeJoinNew|Test Owner|0x1E0|8|*EmbedTestOwner||\n"));

    private static EngineLayout MemberLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nMemberTestOwner|Test Member|0x08|0x10|MemberTestObject||"
                                                              + "\nMemberTestObject|Test Count|0x08|4|Number||"
                                                              + "\nCQScanMergeJoinNew|Test Owner|0x1E0|8|*MemberTestOwner||\n"));

    [Fact]
    public void A_Pointer_Into_An_Object_Leads_To_The_Object()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(Executor, 0x58, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xE8, BitConverter.GetBytes(Executor)),
                           (150, Executor + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetNewSS", [Executor] = "CEsExec" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var executor = snapshot.Nodes.Single(n => n.Name == "CEsExec");

        Assert.Equal((Rowset, "Rowset", rowset.Key, "Predicate"), (rowset.Address, rowset.Field, executor.Parent, executor.Field));
    }

    [Fact]
    public void A_Lock_Is_Drawn_Inside_Its_Lock_Owner_With_Its_Values()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Owner = 0x1F4_0003_A000;

        const ulong Lock = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Owner, 0x40, 140),
                           Block(Lock, 0x80, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0xA8, BitConverter.GetBytes(Owner)),
                           (150, Owner + 0x18, BitConverter.GetBytes(Lock)),
                           (150, Lock + 0x5A, [5]),
                           (150, Lock + 0x76, [7])]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Owner] = "LockOwner",
            [Lock] = "Lock"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 2);

        var owner = snapshot.Nodes.Single(n => n.Name == "LockOwner");

        var node = snapshot.Nodes.Single(n => n.Name == "Lock");

        Assert.Equal((TraceCompileNodeType.EmbeddedObject, true, owner.Key, "Lock", "X", "Key"),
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

        var fragment = nodes.Single(n => n.Name == "HeapFragment" && n.Field == "Primary");

        Assert.Equal((isOff, !isOff), (fragment.UnusedFields.Contains("Row Lock Owner"), nodes.Exists(n => n.Name == "LockOwner")));
    }

    [Theory]
    [InlineData("", "", false)]
    [InlineData("HeapFragment", "Row Lock Owner", true)]
    [InlineData("LockOwner", "Lock", true)]
    public void A_Field_Turned_On_Keeps_An_Object_That_Holds_No_Value_During_The_Run(string className, string field, bool isVisible)
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>> { [className] = new HashSet<string> { field } },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildLockOwner(isModeSet: false).GetSnapshot(At(160), 2, fields).Nodes;

        Assert.Equal(isVisible, nodes.Exists(n => n.Name == "LockOwner"));
    }

    private static TraceCompileTree BuildLockOwner(bool isModeSet)
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Owner = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(HeapRow, 0x658, 140), Block(Owner, 0x40, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xC8, BitConverter.GetBytes(RowsetHoBtId)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x58, BitConverter.GetBytes(PageBuffer)),
                           (150, HeapRow + 0xA8, BitConverter.GetBytes(Owner)),
                           .. isModeSet ? [(150UL, Owner + 0x36, new byte[] { 0 })] : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Owner] = "LockOwner"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      GetRunStages(),
                                      [Construct(Iterator, "CQScanTableScanNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a));
    }

    [Fact]
    public void A_Page_Handle_Is_Drawn_Inside_Its_Heap_Fragment_With_The_Latch_State_Of_Its_Buffer_On_The_Right()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong Buffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(Buffer, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(Buffer)),
                           (150, Buffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Handle] = "PageHandle",
            [Buffer] = "BUF"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 2);

        var fragment = snapshot.Nodes.Single(n => n.Name == "HeapFragment" && n.Address == HeapRow + 0x30);

        var handle = snapshot.Nodes.Single(n => n.Name == "PageHandle");

        var buffer = snapshot.Nodes.Single(n => n.Name == "BUF");

        Assert.Equal((TraceCompileNodeType.EmbeddedObject, true, fragment.Key, "Page Handle", handle.Key, "Buffer", true, true),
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

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(Buffer, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(Buffer)),
                           (150, Buffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Handle] = "PageHandle",
            [Buffer] = "BUF"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        Assert.Equal((false, true, true),
                     (nodes.Single(n => n.Name == "HeapRowObject").IsDeclaredClass,
                      nodes.Single(n => n.Name == "PageHandle").IsDeclaredClass,
                      nodes.Single(n => n.Name == "BUF").IsDeclaredClass));
    }

    [Fact]
    public void A_Page_Handle_Shows_Its_Pages_With_Their_Page_Addresses()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x88, [0x22, 0x0B, 0, 0, 1, 0]),
                           (150, Handle + 0x90, [0x24, 0x4A, 0, 0, 1, 0])]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Handle] = "PageHandle"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["PageHandle"] = new HashSet<string> { "IAM Page", "Page" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var handle = tree.GetSnapshot(At(160), 1, fields).Nodes.Single(n => n.Name == "PageHandle");

        var pages = handle.Properties.Where(p => p.Name is "Page" or "IAM Page").Select(p => (p.Name, p.Value, p.Page)).ToList();

        Assert.Equal([("IAM Page", "1:2850", new PageAddress(1, 2850)), ("Page", "1:18980", new PageAddress(1, 18980))],
                     pages.OrderBy(p => p.Name).ToList());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(170UL, false)]
    public void A_Page_Starts_Off_When_It_Is_Not_Set_At_Any_Point_Of_The_Run(ulong? setAt, bool isOff)
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong Buffer = 0x1F4_0003_C000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(Buffer, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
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
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Handle] = "PageHandle",
            [Buffer] = "BUF"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var buffer = tree.GetSnapshot(At(160), 2).Nodes.Single(n => n.Name == "BUF");

        Assert.Equal((isOff, !isOff), (buffer.UnusedFields.Contains("Page"), buffer.Properties.Exists(p => p.Name == "Page")));
    }

    [Fact]
    public void A_Ticked_Pointer_That_Is_Empty_Still_Has_Its_Row()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(0UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Handle] = "PageHandle"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var handle = tree.GetSnapshot(At(160), 1).Nodes.Single(n => n.Name == "PageHandle");

        Assert.Equal(("Buffer", false), (string.Join(",", handle.EmptyFields), handle.Properties.Exists(p => p.Name == "Buffer")));
    }

    [Fact]
    public void An_Object_Reached_Through_A_Field_Keeps_Its_Key_When_The_Field_Points_At_Another_Object()
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Handle = 0x1F4_0003_A000;

        const ulong First = 0x1F4_0003_C000;

        const ulong Second = 0x1F4_0003_E000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140),
                           Block(Handle, 0xC0, 140),
                           Block(First, 0xC0, 140),
                           Block(Second, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x40, BitConverter.GetBytes(Handle)),
                           (150, Handle + 0x18, BitConverter.GetBytes(First)),
                           (150, First + 0xA8, BitConverter.GetBytes(0x10UL)),
                           (150, Second + 0xA8, BitConverter.GetBytes(0x10UL)),
                           (170, Handle + 0x18, BitConverter.GetBytes(Second))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject",
            [Handle] = "PageHandle",
            [First] = "BUF",
            [Second] = "BUF"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var before = tree.GetSnapshot(At(160), 1).Nodes.Single(n => n.Name == "BUF");

        var after = tree.GetSnapshot(At(180), 1).Nodes.Single(n => n.Name == "BUF");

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

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Session, 0xB90, 140),
                           Block(Scanner, 0x2A0, 140),
                           Block(IamBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA78, BitConverter.GetBytes(RowScanner)),
                           (150, RowScanner + 0x28, BitConverter.GetBytes(Scanner)),
                           (150, Scanner, BitConverter.GetBytes(0x10UL)),
                           (150, Scanner + 0xE0, BitConverter.GetBytes(IamBuffer)),
                           (150, IamBuffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [Session] = "HeapDataSetSession",
            [RowScanner] = "HeapRowScanner",
            [Scanner] = "AllocationOrderPageScanner",
            [IamBuffer] = "BUF"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), root);

        var session = snapshot.Nodes.Single(n => n.Name == "HeapDataSetSession");

        var rowScanner = snapshot.Nodes.Single(n => n.Name == "HeapRowScanner");

        var scanner = snapshot.Nodes.Single(n => n.Name == "AllocationOrderPageScanner");

        Assert.Equal((TraceCompileNodeType.EmbeddedObject,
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

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Session, 0xB90, 140),
                           Block(Scanner, 0x2A0, 140),
                           Block(IamBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA78, BitConverter.GetBytes(RowScanner)),
                           (150, RowScanner + 0x28, BitConverter.GetBytes(Scanner)),
                           (150, Scanner, BitConverter.GetBytes(0x10UL)),
                           (150, Scanner + 0xE0, BitConverter.GetBytes(IamBuffer)),
                           (150, IamBuffer + 0xA8, BitConverter.GetBytes(0x10UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [Session] = "HeapDataSetSession",
            [RowScanner] = "HeapRowScanner",
            [Scanner] = "AllocationOrderPageScanner",
            [IamBuffer] = "BUF"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), root);

        var rowScanner = snapshot.Nodes.Single(n => n.Name == "HeapRowScanner");

        var scanner = snapshot.Nodes.Single(n => n.Name == "AllocationOrderPageScanner");

        var buffer = snapshot.Nodes.Single(n => n.Address == IamBuffer);

        Assert.Equal((TraceCompileNodeType.EmbeddedObject,
                      true,
                      rowScanner.Key,
                      TraceCompileNodeType.EmbeddedObject,
                      true,
                      scanner.Key,
                      "IAM Page"),
                     (scanner.Type, scanner.IsNested, scanner.Parent, buffer.Type, buffer.IsNested, buffer.Parent, buffer.Field));
    }

    [Fact]
    public void A_Heap_Row_Is_Drawn_Inside_Its_Session_With_The_Current_Row_Turned_On_Linking_To_It_And_The_Rowset_Row_Off()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["HeapDataSetSession"] = new HashSet<string> { "Current Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true).GetSnapshot(At(160), 1, fields);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var session = snapshot.Nodes.Single(n => n.Name == "HeapDataSetSession");

        var row = snapshot.Nodes.Single(n => n.Name == "HeapRowObject");

        Assert.Equal((TraceCompileNodeType.EmbeddedObject, session.Key, "Heap Row", "Current Row", false, true, false),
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
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["RowsetNewSS"] = new HashSet<string> { "Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true).GetSnapshot(At(160), 1, fields);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var session = snapshot.Nodes.Single(n => n.Name == "HeapDataSetSession");

        var row = snapshot.Nodes.Single(n => n.Name == "HeapRowObject");

        Assert.Equal((session.Key, "Heap Row", "Row", false),
                     (row.Parent, row.Field, rowset.LinkFields.GetValueOrDefault(row.Key), rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Rowset_Row_Links_To_The_Heap_Row_Inside_Its_Session_Before_The_Session_Sets_Its_Current_Row()
    {
        var snapshot = BuildHeapRowCopies(isCurrentRowSet: false).GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var session = snapshot.Nodes.Single(n => n.Name == "HeapDataSetSession");

        var row = snapshot.Nodes.Single(n => n.Name == "HeapRowObject");

        Assert.Equal((session.Key, "Heap Row", "Row", false),
                     (row.Parent, row.Field, rowset.LinkFields.GetValueOrDefault(row.Key), rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Heap_Row_Only_The_Rowset_Reaches_Hangs_From_The_Rowset_Row()
    {
        const ulong HeapRow = 0x1F4_0003_A000;

        var snapshot = BuildHeapRowCopies(isCurrentRowSet: false, HeapRow).GetSnapshot(At(160), 1);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var row = snapshot.Nodes.Single(n => n.Name == "HeapRowObject" && n.Address == HeapRow);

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

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var fragment = snapshot.Nodes.Single(n => n.Name == "HeapFragment" && n.Value == "(1:100:3)");

        var row = snapshot.Nodes.Single(n => n.Key == fragment.Parent);

        Assert.Equal(("HeapRowObject", "Primary", true, isInSession, true),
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

        var fragment = snapshot.Nodes.Single(n => n.Name == "HeapFragment" && n.Value == "(1:100:3)");

        Assert.True(fragment.Properties.Single(p => p.Name == "Record").IsId);
    }

    [Fact]
    public void A_Heap_Session_Only_Holds_The_Heap_Row_The_Rowset_Fills_From()
    {
        var snapshot = BuildHeapRowCopies(isCurrentRowSet: true, isRun: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var session = snapshot.Nodes.Single(n => n.Name == "HeapDataSetSession");

        var row = snapshot.Nodes.Single(n => n.Name == "HeapRowObject");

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

        var sessions = new[] { At(160), At(170) }.Select(a => tree.GetSnapshot(a, 2).Nodes.Single(n => n.Name == "HeapDataSetSession"))
                                                 .ToList();

        Assert.All(sessions,
                   s => Assert.Equal((isUnused, !isUnused),
                                     (s.UnusedFields.Contains("Predicate Result"), s.Properties.Any(p => p.Name == "Predicate Result"))));
    }

    private static TraceCompileTree BuildHeapRowCopies(bool isCurrentRowSet,
                                                       ulong? heapRowBlock = null,
                                                       bool isRun = false,
                                                       bool isPredicateEvaluated = false,
                                                       ulong sessionLinkedAt = 150)
    {
        const ulong Session = 0x1F4_0003_8000;

        const ulong PageBuffer = 0x1F4_0003_C000;

        const byte NullStatus = 3;

        const byte BitType = 0x68;

        var predicateResult = Session + (ulong)EngineLayout.Latest.GetStructure("HeapDataSetSession").Get("Predicate Result").Offset;

        var heapRow = heapRowBlock ?? Session + 0x368;

        var blocks = new List<MemoryBlock> { Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(Session, 0xB90, 140) };

        if (heapRowBlock is { } block)
        {
            blocks.Add(Block(block, 0x658, 140));
        }

        if (isRun)
        {
            blocks.AddRange([Block(RowBuffer, 0x40, 140), Block(Bindings, 0x110, 140), Block(Columns, 0x50, 140)]);
        }

        var store = Build([.. blocks],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (sessionLinkedAt, Rowset + 0xB0, BitConverter.GetBytes(Session)),
                           (150, Session + 0xA88, BitConverter.GetBytes(isCurrentRowSet ? heapRow : 0UL)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(heapRow)),
                           (150, heapRow + 0x70, BitConverter.GetBytes(5UL)),
                           .. isRun
                               ? [.. GetFetchWrites(),
                                  (150UL, heapRow + 0x50, BitConverter.GetBytes(3)),
                                  (150UL, heapRow + 0x58, BitConverter.GetBytes(PageBuffer)),
                                  (150UL, predicateResult, [NullStatus])]
                               : Array.Empty<(ulong, ulong, byte[])>(),
                           .. isPredicateEvaluated
                               ? [(165UL, predicateResult, [0, BitType]), (165UL, predicateResult + 8, BitConverter.GetBytes(1UL))]
                               : Array.Empty<(ulong, ulong, byte[])>()]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [Session] = "HeapDataSetSession",
            [heapRow] = "HeapRowObject"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanTableScanNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      fills: isRun ? [(Rowset + 0xB8, RowBuffer + 0x20, At(155), null)] : [],
                                      getBufferRecord: (a, slot, _) => a == PageBuffer && slot == 3 ? "(1:100:3)" : null);
    }

    [Theory]
    [InlineData(1, "Active Row Scanner")]
    [InlineData(2, null)]
    public void An_Index_Row_Scanner_Hangs_From_Its_Session_With_Its_Row_Inside_And_The_Other_Fields_Link_To_Them(int root,
                                                                                                                 string? activeLink)
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["IndexDataSetSession"] = new HashSet<string> { "Current Row" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), root, fields);

        var session = snapshot.Nodes.Single(n => n.Name == "IndexDataSetSession");

        var scanner = snapshot.Nodes.Single(n => n.Name == "IndexRowScanner");

        var row = snapshot.Nodes.Single(n => n.Name == "BTreeRow" && n.Address == RowScanner + 0xB0);

        Assert.Equal((session.Key,
                      "Row Scanner",
                      activeLink,
                      TraceCompileNodeType.EmbeddedObject,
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

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var session = snapshot.Nodes.Single(n => n.Name == "IndexDataSetSession");

        var row = snapshot.Nodes.Single(n => n.Name == "BTreeRow" && n.Address == Table);

        Assert.Equal((session.Key, "Lookup Row", false, true),
                     (row.Parent, row.Field, rowset.LinkFields.ContainsKey(row.Key), rowset.UnusedFields.Contains("Row")));
    }

    [Fact]
    public void A_Rowset_Takes_Its_Values_From_The_Row_Inside_Its_Row_Scanner_With_Its_Row_Field_Off()
    {
        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var row = snapshot.Nodes.Single(n => n.Name == "BTreeRow" && n.Address == RowScanner + 0xB0);

        Assert.Equal(("(1:100:3)", true, true), (row.Value, rowset.UnusedFields.Contains("Row"), rowset.Sources.Contains(row.Key)));
    }

    [Fact]
    public void An_Index_Session_And_Row_Scanner_Only_Hold_The_Row_The_Rowset_Fills_From()
    {
        var snapshot = BuildIndexSession(isScannerRowFetched: true).GetSnapshot(At(160), 2);

        var rowset = snapshot.Nodes.Single(n => n.Name == "RowsetNewSS");

        var session = snapshot.Nodes.Single(n => n.Name == "IndexDataSetSession");

        var scanner = snapshot.Nodes.Single(n => n.Name == "IndexRowScanner");

        Assert.Equal((false, true, true), (rowset.IsHoldingOnly, session.IsHoldingOnly, scanner.IsHoldingOnly));
    }

    [Fact]
    public void A_Row_Scanner_Whose_Row_Holds_No_Record_During_The_Run_Starts_Off()
    {
        var nodes = BuildIndexSession().GetSnapshot(At(160), 2).Nodes;

        var session = nodes.Single(n => n.Name == "IndexDataSetSession");

        Assert.Equal((true, false), (session.UnusedFields.Contains("Row Scanner"), nodes.Exists(n => n.Name == "IndexRowScanner")));
    }

    private static TraceCompileTree BuildIndexSession(bool isScannerRowFetched = false)
    {
        const ulong LookupRow = Table;

        var row = RowScanner + 0xB0;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x4C8, 140),
                           Block(RowScanner, 0xD78, 140),
                           Block(LookupRow, 0xBD0, 140),
                           Block(RowBuffer, 0x40, 140),
                           Block(Bindings, 0x110, 140),
                           Block(Columns, 0x50, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(isScannerRowFetched ? row : LookupRow)),
                           (150, DataSetSession + 0x340, BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + 0x350, BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + 0x360, BitConverter.GetBytes(row)),
                           (150, DataSetSession + 0x3B8, BitConverter.GetBytes(LookupRow)),
                           (150, row + 0x70, BitConverter.GetBytes(5UL)),
                           (150, LookupRow + 0x70, BitConverter.GetBytes(5UL)),
                           .. isScannerRowFetched
                               ? [.. GetFetchWrites(), (150UL, row + 0x50, BitConverter.GetBytes(RecordAddress))]
                               : new[] { (150UL, LookupRow + 0x50, BitConverter.GetBytes(RecordAddress)) }]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [DataSetSession] = "IndexDataSetSession",
            [RowScanner] = "IndexRowScanner",
            [row] = "BTreeRow",
            [LookupRow] = "BTreeRow"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      GetRunStages(),
                                      [Construct(Iterator, "CQScanRangeNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      fills: isScannerRowFetched ? [(Rowset + 0xB8, RowBuffer + 0x20, At(155), null)] : [],
                                      getRecord: (a, _) => a == RecordAddress ? "(1:100:3)" : null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Pointer_To_Memory_The_Tree_Cannot_Read_Is_Listed_As_Its_Address(bool isClassKnown)
    {
        const ulong HeapRow = 0x1F4_0003_8000;

        const ulong Owner = 0x1F4_0003_A000;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(HeapRow, 0x658, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0xD8, BitConverter.GetBytes(Owner))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [HeapRow] = "HeapRowObject"
        };

        if (isClassKnown)
        {
            classes[Owner] = "LockOwner";
        }

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160), 1);

        var fragment = snapshot.Nodes.Single(n => n.Name == "HeapFragment" && n.Address == HeapRow + 0x30);

        Assert.Equal((Owner, false),
                     (fragment.Properties.Single(p => p.Name == "Page Lock Owner").Address,
                      snapshot.Nodes.Any(n => n.Address == Owner)));
    }

    [Fact]
    public void A_Profile_With_No_Recorded_Memory_Still_Leads_To_The_Iterator_It_Profiles_Through_Inputs()
    {
        var store = Build([Block(Operator, 0x180, 140), Block(Wrapped, 0xE8, 140)],
                          [(150, Operator + 0xA0, BitConverter.GetBytes(Wrapper))]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Operator, "CQueryScan", 140), Construct(Wrapped, "CQScanTableScanNew", 140)],
                                          (_, _) => null,
                                          iteratorWrappers: new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>
                                          {
                                              [Wrapper] = (Wrapped, "CQScanProfileNew", At(140))
                                          });

        var snapshot = tree.GetSnapshot(At(160), 1);

        var profile = snapshot.Nodes.Single(n => n.Address == Wrapper);

        var iterator = snapshot.Nodes.Single(n => n.Address == Wrapped);

        Assert.Equal(("CQScanProfileNew", profile.Key, "Inputs"), (profile.Name, iterator.Parent, iterator.Field));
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
    public void Row_Bindings_Are_Left_Out_Until_They_Are_Turned_On()
        => Assert.Equal((false, true),
                        (BuildBindings().GetSnapshot(At(160), 1).Nodes.Any(n => n.Address == Bindings),
                         BuildBindings().GetSnapshot(At(160), 1, ShowRowBindings).Nodes.Any(n => n.Address == Bindings)));

    [Fact]
    public void A_Field_Turned_Off_Is_Left_Out_With_What_It_Leads_To()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanTableScanNew"] = new HashSet<string> { "Row Bindings" }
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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (_, _) => null);

        var iterator = tree.GetSnapshot(At(160), 1, ShowRowBindings).Nodes.Single(n => n.Address == Iterator);

        Assert.Equal((true, false),
                     (iterator.EmptyFields.Contains("Row Bindings"), iterator.Properties.Exists(p => p.Name == "Row Bindings")));
    }

    [Fact]
    public void A_Field_Turned_On_For_A_Table_Is_A_Column_With_A_Cell_In_Each_Row()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanTableScanNew"] = new HashSet<string> { "Row Bindings" },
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
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanTableScanNew"] = new HashSet<string> { "Row Bindings" },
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
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["COneColMD"] = new HashSet<string> { "Type Id" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var column = BuildSentRow(isRun: true).GetSnapshot(At(180), 2, fields: fields).Nodes.Single(n => n.Name == "COneColMD");

        Assert.Equal(("Type Id=56", 0), (string.Join(",", column.Cells.Select(c => $"{c.Name}={c.Value}")), column.Headings.Count));
    }

    [Fact]
    public void A_Field_Ticked_By_Default_For_A_Listed_Object_Is_A_Column_Described_As_In_The_Memory_View_Until_It_Is_Turned_Off()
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

        Dictionary<ulong, string> classes = new() { [Operator] = "CXteRange", [Column] = "CValRefSS" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        Dictionary<string, IReadOnlySet<string>> shown = new()
        {
            ["CQScanTableScanNew"] = new HashSet<string> { "Plan Object" },
            ["CXteRange"] = new HashSet<string> { "Rowset Columns" }
        };

        string GetCells(IReadOnlySet<string> hidden)
            => string.Join(",", tree.GetSnapshot(At(160), 1, new TraceCompileFields(shown, new Dictionary<string, IReadOnlySet<string>>
                                                                                            {
                                                                                                ["CValRefSS"] = hidden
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
        var tree = TraceCompileTree.Build(Build([], []),
                                          Compile,
                                          [Compile,
                                           Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
                                           Stage("Query Run", 160, 190, TraceStageRole.Run, 1)],
                                          [],
                                          (_, _) => null);

        var run = tree.Stages.ToList().FindIndex(s => s.Role == TraceStageRole.Run);

        bool? IsDefault(string className, string field, int root)
            => tree.GetFieldChoices(className, root).SingleOrDefault(c => c.Name == field)?.IsDefault;

        Assert.Equal((true, false, true),
                     (IsDefault("CQECtxt", "Statement", TraceCompileTree.AllStages),
                      IsDefault("CQECtxt", "Statement", run),
                      IsDefault("CQScanNew", "Inputs", run)));
    }

    [Fact]
    public void A_Type_Lists_Its_Fields_With_What_Shows_By_Default()
    {
        var choices = BuildBindings().GetFieldChoices("CQScanTableScanNew", 1).ToDictionary(c => c.Name, c => c.IsDefault);

        Assert.Equal((false, true, true), (choices["Row Bindings"], choices["Rowset"], choices["Prefetch Buffer"]));
    }

    [Fact]
    public void A_Top_Count_Expression_Starts_On_In_Execution_Setup_And_Off_In_The_Run()
    {
        var tree = TraceCompileTree.Build(Build([], []), Compile, GetRunStages(), [], (_, _) => null);

        bool? IsDefault(int root)
            => tree.GetFieldChoices("CQScanTopNew", root).SingleOrDefault(c => c.Name == "Top Count Expression")?.IsDefault;

        Assert.Equal((true, false), (IsDefault(1), IsDefault(2)));
    }

    [Fact]
    public void A_Page_Scanner_Starts_With_Its_IAM_And_PFS_Pages_On_In_The_Run()
    {
        var tree = TraceCompileTree.Build(Build([], []), Compile, GetRunStages(), [], (_, _) => null);

        bool? IsDefault(string field)
            => tree.GetFieldChoices("AllocationOrderPageScanner", 2).SingleOrDefault(c => c.Name == field)?.IsDefault;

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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTopNew", 140), Construct(Child, "CQScanTableScanNew", 140)],
                                          (_, _) => null);

        var snapshot = tree.GetSnapshot(At(170), 2);

        Assert.Equal((false, true),
                     (GetNode(snapshot, Iterator).UnusedFields.Contains("Inputs"),
                      GetNode(snapshot, Child).UnusedFields.Contains("Inputs")));
    }

    private const ulong BindingsHoBtId = 72057594047234048;

    private static TraceCompileFields ShowRowBindings { get; } =
        new(new Dictionary<string, IReadOnlySet<string>> { ["CQScanTableScanNew"] = new HashSet<string> { "Row Bindings" } },
            new Dictionary<string, IReadOnlySet<string>>());

    private static TraceCompileTree BuildBindings()
    {
        const ulong hobtId = BindingsHoBtId;

        var column = new byte[0x50];

        BitConverter.GetBytes(4).CopyTo(column, 0x00);

        BitConverter.GetBytes((ushort)2).CopyTo(column, 0x04);

        BitConverter.GetBytes((ushort)8).CopyTo(column, 0x3C);

        BitConverter.GetBytes(Bindings).CopyTo(column, 0x18);

        var store = Build([Block(Iterator, 0xE8, 140), Block(Bindings, 0x110, 140), Block(Columns, 0x50, 140)],
                          [(150, Iterator + 0x88, BitConverter.GetBytes(Bindings)),
                           (150, Bindings, BitConverter.GetBytes(hobtId)),
                           (150, Bindings + 0x60, BitConverter.GetBytes((ushort)1)),
                           (150, Bindings + 0x70, BitConverter.GetBytes(Columns)),
                           (150, Columns, column)]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => a == Bindings ? "AccBindings" : null,
                                          getHoBtName: h => h == hobtId ? "dbo.HeapTable" : null,
                                          getColumnName: (h, c) => h == hobtId && c == 2 ? "TextField" : null);

        return tree;
    }

    [Fact]
    public void A_Rowset_Shows_Its_HoBt_Id_As_An_Id_Without_The_Name_Of_Its_HoBt()
    {
        var rowset = BuildRowset().GetSnapshot(At(160), 1).Nodes.Single(n => n.Name == "RowsetNewSS");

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
        var choices = BuildRowset().GetFieldChoices("RowsetNewSS", 1).ToList();

        Assert.Equal((true, false), (choices.Single(c => c.Name == "HoBt Id").IsDefault, choices.Exists(c => c.Name == "HoBt Name")));
    }

    [Fact]
    public void A_Heap_Row_Leaves_Its_HoBt_To_Its_Rowset_And_Its_Execution_Context_Off()
    {
        var tree = BuildRowset();

        var nodes = tree.GetSnapshot(At(160), 1).Nodes;

        var rowset = nodes.Single(n => n.Name == "RowsetNewSS");

        var row = nodes.Single(n => n.Name == "HeapRowObject");

        var fragment = nodes.Single(n => n.Name == "HeapFragment" && n.Address == Bindings + 0x30);

        var choices = tree.GetFieldChoices("HeapRowObject", 1).ToDictionary(c => c.Name, c => c.IsDefault);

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

        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(HeapRow, 0x658, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(HeapRow)),
                           (150, HeapRow + 0x70, BitConverter.GetBytes(RowsetHoBtId)),
                           (150, HeapRow + 0x58, BitConverter.GetBytes(PageBuffer)),
                           (150, HeapRow + 0x2E8, BitConverter.GetBytes(PageBuffer))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetNewSS", [HeapRow] = "HeapRowObject" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          GetRunStages(),
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var nodes = tree.GetSnapshot(At(160), 2).Nodes;

        var row = nodes.Single(n => n.Name == "HeapRowObject");

        var fragments = nodes.Where(n => n.Name == "HeapFragment")
                             .Select(n => (n.Type, n.IsNested, n.Parent, n.Field, n.Address))
                             .ToList();

        var choices = tree.GetFieldChoices("HeapRowObject", 2).ToDictionary(c => c.Name, c => c.IsDefault);

        Assert.Equal([(TraceCompileNodeType.EmbeddedObject, true, row.Key, "Primary", HeapRow + 0x30),
                      (TraceCompileNodeType.EmbeddedObject, true, row.Key, "Secondary", HeapRow + 0x2C0)],
                     fragments);

        Assert.Equal((true, true), (choices["Primary"], choices["Secondary"]));
    }

    [Fact]
    public void An_Iterator_Leaves_Its_Plan_Object_Off_And_Draws_It_As_A_Box_Once_Turned_On()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Operator, 0x60, 140)],
                          [(150, Iterator + 0x10, BitConverter.GetBytes(Operator))]);

        Dictionary<ulong, string> classes = new() { [Operator] = "CXteRange" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["CQScanTableScanNew"] = new HashSet<string> { "Plan Object" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = tree.GetSnapshot(At(160), 1, fields).Nodes;

        var (iterator, plan) = (nodes.Single(n => n.Address == Iterator), nodes.Single(n => n.Address == Operator));

        var choice = tree.GetFieldChoices("CQScanTableScanNew", 1).Single(c => c.Name == "Plan Object");

        var isShownByDefault = tree.GetSnapshot(At(160), 1).Nodes.Any(n => n.Address == Operator);

        Assert.Equal((false, iterator.Key, "Plan Object", TraceCompileNodeType.LinkedObject, false),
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

        Dictionary<ulong, string> classes = new() { [Operator] = "CXteRange", [Column] = "CValRefSS", [Value] = "CValRefSS" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var planOnly = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                              {
                                                  ["CQScanTableScanNew"] = new HashSet<string> { "Plan Object" }
                                              },
                                              new Dictionary<string, IReadOnlySet<string>>());

        var withColumns = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                                 {
                                                     ["CQScanTableScanNew"] = new HashSet<string> { "Plan Object" },
                                                     ["CXteRange"] = new HashSet<string> { "Rowset Columns" }
                                                 },
                                                 new Dictionary<string, IReadOnlySet<string>>());

        string GetColumns(TraceCompileFields fields)
            => string.Join(",", tree.GetSnapshot(At(160), 1, fields).Nodes.Where(n => n.Field == "Rowset Columns").Select(n => n.Address));

        bool IsDefault(int root) => tree.GetFieldChoices("CXteRange", root).Single(c => c.Name == "Rowset Columns").IsDefault;

        Assert.Equal((string.Empty, $"{Column},{Value}", false, true),
                     (GetColumns(planOnly), GetColumns(withColumns), IsDefault(1), IsDefault(TraceCompileTree.AllStages)));
    }

    [Fact]
    public void A_Class_Hidden_In_A_Stage_Is_Shown_Through_A_Field_Turned_On_In_Its_Menu()
    {
        const ulong Outputs = Columns;

        var store = Build([Block(Iterator, 0xE8, 140), Block(Operator, 0x1E8, 140), Block(Outputs, 0x50, 140)],
                          [(150, Iterator + 0x10, BitConverter.GetBytes(Operator)),
                           (150, Operator + 0x30, BitConverter.GetBytes(Outputs)),
                           (150, Outputs + 0x0C, [1])]);

        Dictionary<ulong, string> classes = new() { [Operator] = "CXteRange", [Outputs] = "CBndOutputs" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanTableScanNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var planOnly = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                              {
                                                  ["CQScanTableScanNew"] = new HashSet<string> { "Plan Object" }
                                              },
                                              new Dictionary<string, IReadOnlySet<string>>());

        var withOutputs = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                                 {
                                                     ["CQScanTableScanNew"] = new HashSet<string> { "Plan Object" },
                                                     ["CXteRange"] = new HashSet<string> { "Output Columns" }
                                                 },
                                                 new Dictionary<string, IReadOnlySet<string>>());

        bool IsShown(TraceCompileFields fields)
            => tree.GetSnapshot(At(160), 1, fields).Nodes.Any(n => n.Address == Outputs && n.Field == "Output Columns");

        Assert.Equal((false, true), (IsShown(planOnly), IsShown(withOutputs)));
    }

    [Fact]
    public void A_Field_Named_Like_A_Text_Key_Shows_Its_Own_Value()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["HeapFragment"] = new HashSet<string> { "Slot" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildRowset().GetSnapshot(At(160), 1, fields).Nodes;

        var fragment = nodes.Single(n => n.Name == "HeapFragment" && n.Address == Bindings + 0x30);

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

        var row = tree.GetSnapshot(At(160), 1, IndexRowFields, labels).Nodes.Single(n => n.Name == "BTreeRow");

        Assert.Equal($"0x{PageFrame:X16} {labels.GetPointerDescription(PageFrame, At(160))}",
                     row.Properties.Single(p => p.Name == "Page").Value);
    }

    [Fact]
    public void A_Page_Field_Shows_Its_File_And_Page()
    {
        var row = BuildIndexRow().GetSnapshot(At(160), 1, IndexRowFields).Nodes.Single(n => n.Name == "BTreeRow");

        Assert.Equal("1:312", row.Properties.Single(p => p.Name == "Saved Page").Value);
    }

    private const ulong PageFrame = 0x1F5_0000_2000;

    private const short QueryDatabase = 5;

    private static TraceCompileFields IndexRowFields { get; } = new(new Dictionary<string, IReadOnlySet<string>>
                                                                    {
                                                                        ["BTreeRow"] = new HashSet<string> { "Page", "Saved Page" }
                                                                    },
                                                                    new Dictionary<string, IReadOnlySet<string>>());

    private static TraceCompileTree BuildIndexRow()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(Bindings, 0x170, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Bindings)),
                           (150, Bindings + 0x20, BitConverter.GetBytes(PageFrame)),
                           (150, Bindings + 0x100, [.. BitConverter.GetBytes(312), .. BitConverter.GetBytes((ushort)1)])]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetNewSS", [Bindings] = "BTreeRow" };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanTableScanNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a));
    }

    private const ulong RowsetHoBtId = 72057594047234048;

    [Fact]
    public void An_Object_Reached_Through_A_Field_That_Starts_Off_Hangs_From_Where_It_Is_Shown()
    {
        var nodes = BuildInRowAccessor().GetSnapshot(At(160), 1).Nodes;

        Assert.Equal(nodes.Single(n => n.Name == "CValSSInRow").Key, nodes.Single(n => n.Name == "SingleColAccessor").Parent);
    }

    private static TraceCompileTree BuildInRowAccessor()
    {
        const ulong Accessor = Bindings;

        const ulong Filter = RuntimeValue;

        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x160, 140), Block(Accessor, 0x30, 140), Block(Filter, 0x80, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0x140, BitConverter.GetBytes(Accessor)),
                           (150, Rowset + 0x150, BitConverter.GetBytes(Filter)),
                           (150, Filter + 0x70, BitConverter.GetBytes(Accessor)),
                           (150, Accessor + 0x08, [1])])
            .WithLayout(FilterLayout);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [Accessor] = "SingleColAccessor",
            [Filter] = "CValSSInRow"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanTableScanNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a));
    }

    private static EngineLayout FilterLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nRowsetNewSS|Test Filter|0x150|8|*CValSSInRow||\n"));

    private static TraceCompileTree BuildRowset()
    {
        var store = Build([Block(Iterator, 0xE8, 140), Block(Rowset, 0x110, 140), Block(Bindings, 0x80, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xC8, BitConverter.GetBytes(RowsetHoBtId)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Bindings)),
                           (150, Bindings + 0x50, BitConverter.GetBytes(7)),
                           (150, Bindings + 0x70, BitConverter.GetBytes(RowsetHoBtId))]);

        Dictionary<ulong, string> classes = new() { [Rowset] = "RowsetNewSS", [Bindings] = "HeapRowObject" };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanTableScanNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getHoBtName: h => h == RowsetHoBtId ? "dbo.ClusteredTable.pk_ClusteredTable" : null);
    }

    [Fact]
    public void A_Rowset_Starts_A_Pale_Red_Container_Headed_Rowset_When_It_Has_No_Name()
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

        Assert.Equal((TraceCompileNodeType.EmbeddedObject, keyRange.Key, "Start Key", "Key Value", RuntimeValue, false),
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

        var nodes = BuildKeyRange((h, o) => h == BindingsHoBtId && o == 1 ? keyType : null).GetSnapshot(At(160), 1).Nodes;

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

        var nodes = BuildKeyRange((h, o) => h == BindingsHoBtId && o == 1 ? keyType : null,
                                  key: key,
                                  isCompressed: h => h == BindingsHoBtId)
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

        Assert.Equal((TraceCompileNodeType.EmbeddedObject, true, nodes.Single(n => n.Address == Table).Key, "Page Context"),
                     (context.Type, context.IsNested, context.Parent, context.Field));
        Assert.Equal((context.Key, "Buffer", true, true, false),
                     (buffer.Parent,
                      buffer.Field,
                      buffer.IsRight,
                      buffer.Properties.Exists(p => p.Name == "Latch State"),
                      nodes.Any(n => n.Address == PageHandle)));
    }

    [Fact]
    public void A_Page_Context_With_Its_Page_Handle_Turned_On_Hangs_The_Buffer_From_The_Handle_That_Set_It()
    {
        var fields = new TraceCompileFields(new Dictionary<string, IReadOnlySet<string>>
                                            {
                                                ["PageContext"] = new HashSet<string> { "Page Handle" }
                                            },
                                            new Dictionary<string, IReadOnlySet<string>>());

        var nodes = BuildPageContext().GetSnapshot(At(170), 2, fields).Nodes;

        var context = nodes.Single(n => n.Address == PageContext);

        var buffer = nodes.Single(n => n.Address == PageBuffer);

        Assert.Equal((nodes.Single(n => n.Address == PageHandle).Key, "Buffer", true, false),
                     (buffer.Parent, buffer.Field, context.UnusedFields.Contains("Buffer"), context.LinkFields.ContainsKey(buffer.Key)));
    }

    private static TraceCompileTree BuildPageContext()
    {
        const ulong Row = Table;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(Row, 0x170, 140),
                           Block(PageContext, 0xA8, 140),
                           Block(PageHandle, 0xC0, 140),
                           Block(PageBuffer, 0xC0, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB8, BitConverter.GetBytes(Row)),
                           (150, Row + 0x18, BitConverter.GetBytes(PageContext)),
                           (150, PageContext + 0x20, BitConverter.GetBytes(PageHandle)),
                           (150, PageContext + 0x30, BitConverter.GetBytes(PageBuffer)),
                           (150, PageHandle + 0x18, BitConverter.GetBytes(PageBuffer)),
                           (150, PageBuffer + 0xA8, BitConverter.GetBytes(0x1000UL))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [Row] = "BTreeRow",
            [PageContext] = "PageContext",
            [PageHandle] = "PageHandle",
            [PageBuffer] = "BUF"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1)
        ];

        return TraceCompileTree.Build(store,
                                      Compile,
                                      stages,
                                      [Construct(Iterator, "CQScanRangeNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a));
    }

    private static TraceCompileTree BuildRowsetGroup()
    {
        const ulong Row = RowScanner + 0xB0;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x3D0, 140),
                           Block(RowScanner, 0xD58, 140),
                           Block(KeyRange, 0x18, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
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
            [Rowset] = "RowsetNewSS",
            [DataSetSession] = "IndexDataSetSession",
            [RowScanner] = "IndexRowScanner",
            [KeyRange] = "KeyRangeObject",
            [Row] = "BTreeRow"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanRangeNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a));
    }

    [Theory]
    [InlineData(170, "(1:400:111)")]
    [InlineData(180, null)]
    public void A_B_Tree_Manager_Hangs_From_Its_Session_With_The_Entry_Its_Seek_Followed_To_The_Leaf_Until_It_Lets_Go(ulong position,
                                                                                                                     string? record)
    {
        var nodes = BuildBTreeManager().GetSnapshot(At(position), 2).Nodes;


        var session = nodes.Single(n => n.Name == "IndexDataSetSession");

        var manager = nodes.Single(n => n.Name == "BTreeMgr");

        Assert.Equal((session.Key, "B-Tree Manager", record), (manager.Parent, manager.Field, manager.Value));
    }

    private static TraceCompileTree BuildBTreeManager()
    {
        const ulong Manager = 0x1F4_0003_E000;

        const int Slot = 111;

        var layout = EngineLayout.Latest;

        ulong GetOffset(string className, string field) => (ulong)layout.GetStructure(className).Get(field).Offset;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x4C8, 140),
                           Block(Manager, 0x178, 140),
                           Block(PageBuffer, 0x80, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (150, DataSetSession + GetOffset("IndexDataSetSession", "B-Tree Manager"), BitConverter.GetBytes(Manager)),
                           (150, Manager + GetOffset("BTreeMgr", "Slot"), BitConverter.GetBytes(-1)),
                           (150,
                            PageBuffer + GetOffset("BUF", "Page"),
                            [.. BitConverter.GetBytes(400), .. BitConverter.GetBytes((ushort)1)]),
                           (165, Manager + GetOffset("BTreeMgr", "Buffer"), BitConverter.GetBytes(PageBuffer)),
                           (165, Manager + GetOffset("BTreeMgr", "Slot"), BitConverter.GetBytes(Slot)),
                           (175, Manager + GetOffset("BTreeMgr", "Buffer"), BitConverter.GetBytes(0UL)),
                           (175, Manager + GetOffset("BTreeMgr", "Slot"), BitConverter.GetBytes(-1))]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [DataSetSession] = "IndexDataSetSession",
            [Manager] = "BTreeMgr"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      GetRunStages(),
                                      [Construct(Iterator, "CQScanRangeNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getBufferRecord: (a, slot, _) => a == PageBuffer && slot == Slot ? "(1:400:111)" : null);
    }

    private static TraceCompileTree BuildKeyRange(Func<ulong, int, TypeInfo?>? getKeyType = null,
                                                  bool isRun = false,
                                                  byte[]? key = null,
                                                  Func<ulong, bool>? isCompressed = null)
    {
        const ulong EndKey = Bindings + 0x100;

        var value = key ?? BitConverter.GetBytes(1000);

        const ulong Key = RuntimeValue;

        var layout = EngineLayout.Latest;

        ulong GetOffset(string className, string field) => (ulong)layout.GetStructure(className).Get(field).Offset;

        var store = Build([Block(Iterator, 0xE8, 140),
                           Block(Rowset, 0x110, 140),
                           Block(DataSetSession, 0x4C8, 140),
                           Block(RowScanner, 0xD78, 140),
                           Block(KeyRange, 0x20, 140),
                           Block(Bindings, 0x28, 140),
                           Block(EndKey, 0x28, 140),
                           Block(Key, 4, 140)],
                          [(150, Iterator + 0x48, BitConverter.GetBytes(Rowset + 0x70)),
                           (150, Rowset + 0xB0, BitConverter.GetBytes(DataSetSession)),
                           (150, DataSetSession + GetOffset("IndexDataSetSession", "Key Range"), BitConverter.GetBytes(KeyRange)),
                           (150, DataSetSession + GetOffset("IndexDataSetSession", "Row Scanner"), BitConverter.GetBytes(RowScanner)),
                           (150, DataSetSession + GetOffset("DatasetSession", "HoBt Id"), BitConverter.GetBytes(BindingsHoBtId)),
                           (155, RowScanner + GetOffset("IndexRowScanner", "Key Range"), BitConverter.GetBytes(KeyRange)),
                           (150,
                            RowScanner + GetOffset("IndexRowScanner", "Root Page"),
                            [.. BitConverter.GetBytes(312), .. BitConverter.GetBytes((ushort)1)]),
                           (150, KeyRange + GetOffset("KeyRangeObject", "Start Key"), BitConverter.GetBytes(Bindings)),
                           (150, KeyRange + GetOffset("KeyRangeObject", "End Key"), BitConverter.GetBytes(EndKey)),
                           (150, KeyRange + GetOffset("KeyRangeObject", "Is Equality"), [1]),
                           (150,
                            Bindings + GetOffset("SEBindings", "Column Bindings"),
                            BitConverter.GetBytes(Bindings + GetOffset("SEBindings", "Key Value"))),
                           (150, Bindings + GetOffset("SEBindings", "Column Count"), BitConverter.GetBytes(1)),
                           (150, Bindings + GetOffset("SEBindings", "Key Length"), BitConverter.GetBytes(4)),
                           (150, Bindings + GetOffset("SEBindings", "Key Value"), BitConverter.GetBytes(Key)),
                           (150, Bindings + GetOffset("SEBindings", "Key Value Length"), BitConverter.GetBytes((ushort)value.Length)),
                           (150, EndKey + GetOffset("SEBindings", "Column Count"), BitConverter.GetBytes(0)),
                           (150, EndKey + GetOffset("SEBindings", "Key Value"), BitConverter.GetBytes(Key)),
                           (150, EndKey + GetOffset("SEBindings", "Key Value Length"), BitConverter.GetBytes((ushort)4)),
                           (150, Key, value)]);

        Dictionary<ulong, string> classes = new()
        {
            [Rowset] = "RowsetNewSS",
            [DataSetSession] = "IndexDataSetSession",
            [RowScanner] = "IndexRowScanner",
            [KeyRange] = "KeyRangeObject",
            [Bindings] = "SEBindings",
            [EndKey] = "SEBindings"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Iterator, "CQScanRangeNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getKeyType: getKeyType,
                                      isCompressed: isCompressed);
    }

    [Fact]
    public void A_Variant_Load_Leads_To_The_Operand_After_Those_The_Stores_Write()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x60, 1), Block(Inputs, 0x10, 1),
                           Block(Name, 0x20, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + 0x28, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + 0x30, BitConverter.GetBytes(2)),
                           (5, Inputs, BitConverter.GetBytes(Name)),
                           (5, Inputs + 8, BitConverter.GetBytes(Constant)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x0C, BitConverter.GetBytes(0)),
                           (4, Instructions + 0x20, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x20, new byte[0x10]),
                           (5, Instructions + 0x40, BitConverter.GetBytes(StoreHandler)),
                           (5, Instructions + 0x48, BitConverter.GetBytes(1)),
                           (5, Instructions + 0x4C, BitConverter.GetBytes(0)),
                           (5, Name + 0x08, [1]),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Name] = "CValOdsRowRef", [Constant] = "CValEsConstXVar" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          getSymbol: a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null);

        var snapshot = tree.GetSnapshot(At(10));

        TraceCompileSnapshotNode GetAt(ulong address) => snapshot.Nodes.Single(n => n.Address == address);

        ulong[] addresses = [Instructions, Instructions + 0x20, Instructions + 0x40];

        var rows = string.Join("; ", addresses.Select(a => $"{GetAt(a).Title} | {GetAt(a).Detail}"));

        Assert.Equal(("GetDataFromXvar | Operand 1; End | ; SetMultData | CValOdsRowRef",
                      GetAt(Instructions).Key,
                      GetAt(Instructions + 0x40).Key,
                      "Push 1,,Pop 1"),
                     (rows,
                      GetAt(Constant).Parent,
                      GetAt(Name).Parent,
                      string.Join(",", addresses.Select(a => GetAt(a).Stack))));
    }

    [Fact]
    public void A_Variant_Load_Leads_To_The_Operand_Its_Program_Marks_As_Direct()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x60, 1), Block(Inputs, 0x18, 1),
                           Block(Name, 0x20, 1), Block(Value, 0x58, 1), Block(Constant, 0x58, 1), Block(DirectOperands, 0x08, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + 0x28, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + 0x30, BitConverter.GetBytes(3)),
                           (5, Compiled + 0x34, BitConverter.GetBytes(1)),
                           (5, Compiled + 0x38, BitConverter.GetBytes(DirectOperands)),
                           (5, DirectOperands, [0b100]),
                           (5, Inputs, BitConverter.GetBytes(Name)),
                           (5, Inputs + 8, BitConverter.GetBytes(Value)),
                           (5, Inputs + 0x10, BitConverter.GetBytes(Constant)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x0C, BitConverter.GetBytes(0)),
                           (5, Instructions + 0x20, BitConverter.GetBytes(StoreHandler)),
                           (5, Instructions + 0x28, BitConverter.GetBytes(1)),
                           (5, Instructions + 0x2C, BitConverter.GetBytes(0)),
                           (5, Name + 0x08, [1]),
                           (5, Value + 0x30, BitConverter.GetBytes(0x138UL)),
                           (5, Constant + 0x30, BitConverter.GetBytes(0x138UL)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Name] = "CValOdsRowRef",
            [Value] = "CValEsConstXVar",
            [Constant] = "CValEsConstXVar"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          getSymbol: a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null);

        var snapshot = tree.GetSnapshot(At(10));

        var load = snapshot.Nodes.Single(n => n.Address == Instructions);

        Assert.Equal((load.Key, false),
                     (snapshot.Nodes.Single(n => n.Address == Constant).Parent,
                      snapshot.Nodes.Any(n => n.Address == Value && n.Parent == load.Key)));
    }

    [Fact]
    public void A_Branch_And_A_Jump_Show_The_Instruction_They_Go_To()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x80, 1), Block(Inputs, 0x10, 1),
                           Block(Name, 0x20, 1), Block(Constant, 0x58, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (5, Compiled + 0x28, BitConverter.GetBytes(Inputs)),
                           (5, Compiled + 0x30, BitConverter.GetBytes(2)),
                           (5, Inputs, BitConverter.GetBytes(Name)),
                           (5, Inputs + 8, BitConverter.GetBytes(Constant)),
                           (5, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (5, Instructions + 0x08, BitConverter.GetBytes(-1)),
                           (5, Instructions + 0x10, BitConverter.GetBytes(0UL)),
                           (5, Instructions + 0x20, BitConverter.GetBytes(ContainsHandler)),
                           (5, Instructions + 0x28, BitConverter.GetBytes(1)),
                           (5, Instructions + 0x30, BitConverter.GetBytes(3UL)),
                           (5, Instructions + 0x40, BitConverter.GetBytes(StoreHandler)),
                           (5, Instructions + 0x48, BitConverter.GetBytes(0)),
                           (5, Instructions + 0x50, BitConverter.GetBytes(3UL)),
                           (40, Compiled + 0x20, [1])]);

        Dictionary<ulong, string> classes = new() { [Name] = "CValOdsRowRef", [Constant] = "CValEsConstXVar" };

        Dictionary<ulong, string> symbols = new()
        {
            [LoadHandler] = "GetDataFromXvar",
            [ContainsHandler] = "BranchPopXcXcBl",
            [StoreHandler] = "ESJump"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (a, _) => classes.GetValueOrDefault(a),
                                          getSymbol: symbols.GetValueOrDefault);

        var snapshot = tree.GetSnapshot(At(10));

        string GetDetail(ulong address) => snapshot.Nodes.Single(n => n.Address == address).Detail;

        Assert.Equal((false, "true \u2192 3", "\u2192 3"),
                     (GetDetail(Instructions).Contains('\u2192'), GetDetail(Instructions + 0x20), GetDetail(Instructions + 0x40)));
    }

    [Fact]
    public void Instructions_Appear_Under_Their_Compiled_Expression_As_They_Are_Written()
    {
        var store = Build([Block(Compiled, 0x80, 1), Block(Instructions, 0x60, 1)],
                          [(5, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
                           (10, Instructions, BitConverter.GetBytes(LoadHandler)),
                           (10, Instructions + 0x0C, BitConverter.GetBytes(3)),
                           (30, Instructions + 0x20, BitConverter.GetBytes(StoreHandler)),
                           (40, Compiled + 0x20, [1])]);

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile],
                                          [Construct(Compiled, "CEsComp", 3)],
                                          (_, _) => null,
                                          getSymbol: a => a == LoadHandler ? "GetDataFromXvar" : a == StoreHandler ? "SetMultData" : null);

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
    public void A_Shared_Column_Makes_Every_Column_Of_Its_List_A_Box()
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
            [Top] = "CXteTop",
            [Range] = "CXteRange",
            [Outputs] = "CBndOutputs",
            [OtherOutputs] = "CBndOutputs",
            [Column] = "CValRefWork",
            [Child] = "CValRefWork"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Top, "CXteTop", 50), Construct(Range, "CXteRange", 50)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var snapshot = tree.GetSnapshot(At(160));

        var shared = snapshot.Nodes.Single(n => n.Address == Column);

        var sibling = snapshot.Nodes.Single(n => n.Address == Child);

        var other = snapshot.Nodes.Single(n => n.Address == OtherOutputs);

        Assert.Equal((TraceCompileNodeType.LinkedObject, TraceCompileNodeType.LinkedObject, true),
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

        Dictionary<ulong, string> classes = new() { [Column] = "CValRefWork" };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanHash", 140), Construct(Value, "CValHash", 150)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var value = GetNode(tree.GetSnapshot(At(160), 1), Value);

        Assert.Equal(((long)Iterator, "Probe Input Values"), (value.Parent, value.Field));
    }

    [Fact]
    public void A_Workfile_Page_Of_A_Hash_Table_Has_The_Address_Of_Its_Page()
    {
        var layout = EngineLayout.Latest;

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

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanHash", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        TraceHashBucket bucket = new(0, 0, [new TraceHashItem(0, [new TraceHashEntry(1, WorkfilePage + 0x60)])]);

        var key = new TraceHashPartitionKey(Partition, 0, 0, 0, 0, 0);

        tree.HashPartitions[key] = new TraceHashPartition(0, Partition, 1, 0, 0, 0, [], [bucket]);

        var page = tree.GetSnapshot(At(160), 1).Nodes.Single(n => n.Field == "Workfile Pages");

        Assert.Equal(WorkfilePage, page.Address);
    }

    [Fact]
    public void A_Bound_Value_Hangs_Under_The_Box_Of_Its_Reference()
    {
        var tree = BuildBoundOutput();

        var snapshot = tree.GetSnapshot(At(160));

        var reference = snapshot.Nodes.Single(n => n.Address == Column);

        Assert.Equal((reference.Key, "Columns", "CBndOutputs"),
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

        var tree = BuildTree(store, [Construct(Compiled, "CValOdsRowRef", 40)]);

        Assert.Empty(tree.Objects);
    }

    [Fact]
    public void A_Change_Is_Recorded_At_The_First_Write_Of_Its_Call()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(5, Expression + 0x40, [1]), (20, Expression + 0x40, [2])]);

        var tree = BuildTree(store, [Construct(Expression, "COptExpr", 3)]);

        Assert.Equal((At(5), true, false),
                     (tree.Changes[0].Point.Position, tree.GetLatestChange(At(10)) is not null, tree.GetLatestChange(At(4)) is not null));
    }

    [Fact]
    public void A_Position_After_The_Compile_Shows_The_End_Of_It()
        => Assert.Equal(At(100), BuildTree(Build([], []), []).GetSnapshot(At(500)).Position);

    private static TraceCompileTree BuildBoundOutput(IReadOnlyDictionary<ulong, string>? names = null)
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

        Dictionary<ulong, string> classes = new() { [Top] = "CXteTop", [Outputs] = "CBndOutputs", [Column] = "CValRefWork" };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Top, "CXteTop", 50), Construct(Value, "CValHash", 150)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      names: names);
    }

    private static TraceCompileTree BuildExecution(bool isVariant = false,
                                                   bool hasInstructions = true,
                                                   byte? fastEvaluation = null,
                                                   bool ownsDirectValue = false,
                                                   bool loadsOperand = false,
                                                   byte? directSelect = null,
                                                   IReadOnlyList<(ulong Source,
                                                                  ulong Target,
                                                                  TracePosition Position,
                                                                  string? Label)>? fills = null,
                                                   string? rowBufferClass = null,
                                                   bool isRun = false)
    {
        const ulong Statement = Top;

        const ulong QueryScan = Wrapper;

        const ulong ScanContext = Wrapped;

        var column = new byte[0x50];

        BitConverter.GetBytes(4).CopyTo(column, 0x00);

        BitConverter.GetBytes((ushort)1).CopyTo(column, 0x04);

        BitConverter.GetBytes(8).CopyTo(column, 0x28);

        BitConverter.GetBytes(0).CopyTo(column, 0x30);

        BitConverter.GetBytes((ushort)4).CopyTo(column, 0x3C);

        column[0x3E] = 0x38;

        BitConverter.GetBytes(1u).CopyTo(column, 0x40);

        var slot = new byte[0x18];

        BitConverter.GetBytes(42L).CopyTo(slot, 0x08);

        List<(ulong Sequence, ulong Address, byte[] Bytes)> writes =
        [
            (50, Instructions, BitConverter.GetBytes(LoadHandler)),
            (50, Instructions + 0x20, BitConverter.GetBytes(StoreHandler)),
            (50, Compiled + 0x28, BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + 0x30, BitConverter.GetBytes(1)),
            (50, CompiledOperands, BitConverter.GetBytes(CompiledOperand)),
            (50, CompiledOperand + 0x08, [1]),
            (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
            (130, Executor + 0x28, BitConverter.GetBytes(InputValues)),
            (155, Executor + 0x20, BitConverter.GetBytes(Instructions + 0x20)),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (145, InputValues, BitConverter.GetBytes(RuntimeValue)),
            (150, Iterator + 0x80, BitConverter.GetBytes(RowBuffer)),
            (150, Iterator + 0x88, BitConverter.GetBytes(Bindings)),
            (150, Bindings + 0x60, BitConverter.GetBytes((ushort)1)),
            (150, Bindings + 0x70, BitConverter.GetBytes(Columns)),
            (150, Columns, column),
            (155, RowBuffer, slot),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2]),
            (160, CompiledOperand + 0x08, [2])
        ];

        if (hasInstructions)
        {
            writes.Add((50, Compiled + 0x18, BitConverter.GetBytes(Instructions)));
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
            writes.AddRange([(50, Instructions + 0x08, BitConverter.GetBytes(-1)),
                             (50, Instructions + 0x0C, BitConverter.GetBytes(0))]);
        }

        if (isVariant)
        {
            writes.AddRange([(130, Executor + 0x30, BitConverter.GetBytes(DirectValues)),
                             (145, DirectValues, BitConverter.GetBytes(RowBuffer))]);
        }
        else
        {
            writes.Add((145, RuntimeValue + 0x08, BitConverter.GetBytes(ownsDirectValue ? Range : RowBuffer)));
        }

        if (ownsDirectValue)
        {
            writes.AddRange([(130, Executor + 0x30, BitConverter.GetBytes(DirectValues)),
                             (145, DirectValues, BitConverter.GetBytes(Range)),
                             (145, Range, [0x00, 0x38]),
                             (145, Range + 0x08, BitConverter.GetBytes(50L))]);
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
            ? BuildWithReads(blocks, [.. writes], [(170, Executor + 0x10, 8)], Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)))
            : Build(blocks, [.. writes]);

        if (fastEvaluation is not null)
        {
            store = store.WithLayout(FastLayout);
        }

        if (directSelect is not null)
        {
            store = store.WithLayout(DirectSelectLayout);
        }

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "CXStmtSelect",
            [Executor] = "CEsExec",
            [CompiledOperand] = "CValComp",
            [RuntimeValue] = "CValConstXVar"
        };

        if (fastEvaluation is not null)
        {
            classes[Compiled] = "CEsCompFull";
        }

        if (rowBufferClass is not null)
        {
            classes[RowBuffer] = rowBufferClass;
        }

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Compiled, fastEvaluation is null ? "CEsComp" : "CEsCompFull", 50),
                                       Construct(Statement, "CXStmtSelect", 110),
                                       Construct(Iterator, "CQScanTableScanNew", 140)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getSymbol: a => isVariant && a == LoadHandler
                                          ? "GetDataFromXvar"
                                          : a == CompareHandler
                                              ? "CXVariantCompare<56,56>::Compare"
                                              : null,
                                      fills: fills);
    }

    private static EngineLayout DirectSelectLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nCQECtxt|Direct Select|0x3A|1|{0:byte:names[0=No;1=Yes]}||\n"));

    private static EngineLayout FastLayout
        => field ??= EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nCEsCompFull|Fast Evaluation|0x80|1|Number||"
                                                              + "\nCEsCompFull|Fast Column Count|0x90|4|Number||"
                                                              + "\nCEsCompFull|Fast Functions|0x98|8|*FastFunction[Fast Column Count]||"
                                                              + "\nWhen|CEsCompFull|Fast Functions|Fast Evaluation"
                                                              + "\nSize|FastFunction|0x18"
                                                              + "\nFastFunction|Function|0x00|8|Function||"
                                                              + "\nFastFunction|Match|0x08|4|{0:uint:names[4=Greater Than]}||\n"));

    private static TraceCompileTree BuildInRowExecution(byte[]? stackSlot = null, bool isRun = false)
    {
        const ulong Statement = Top;

        var slot = stackSlot ?? new byte[0x18];

        if (stackSlot is null)
        {
            BitConverter.GetBytes(RecordAddress).CopyTo(slot, 0x08);

            BitConverter.GetBytes(11).CopyTo(slot, 0x10);
        }

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Executor, 0x88, 1),
            Block(Compiled, 0x80, 1),
            Block(Instructions, 0x60, 1),
            Block(CompiledOperands, 0x10, 1),
            Block(CompiledOperand, 0x40, 1),
            Block(InputValues, 0x10, 140),
            Block(RuntimeValue, 0x90, 140),
            Block(Stack, 0x40, 1)
        ];

        (ulong, ulong, byte[])[] writes =
        [
            (50, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
            (50, Instructions, BitConverter.GetBytes(LoadHandler)),
            (50, Instructions + 0x08, BitConverter.GetBytes(-1)),
            (50, Instructions + 0x0C, BitConverter.GetBytes(0)),
            (50, Instructions + 0x20, BitConverter.GetBytes(ContainsHandler)),
            (50, Instructions + 0x28, BitConverter.GetBytes(0)),
            (50, Instructions + 0x40, new byte[0x20]),
            (50, Compiled + 0x28, BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + 0x30, BitConverter.GetBytes(1)),
            (50, CompiledOperands, BitConverter.GetBytes(CompiledOperand)),
            (50, CompiledOperand + 0x08, [1]),
            (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
            (130, Executor + 0x28, BitConverter.GetBytes(InputValues)),
            (130, Executor + 0x18, new byte[0x10]),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (145, InputValues, BitConverter.GetBytes(RuntimeValue)),
            (145, RuntimeValue + 0x08, [1]),
            (152, Executor + 0x18, BitConverter.GetBytes(Stack)),
            (153, Executor + 0x20, BitConverter.GetBytes(Instructions)),
            (154, Stack, slot),
            (155, Executor + 0x20, BitConverter.GetBytes(Instructions + 0x20)),
            (156, Executor + 0x18, BitConverter.GetBytes(0L)),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2]),
            (160, CompiledOperand + 0x08, [2])
        ];

        var store = isRun
            ? BuildWithReads(blocks, writes, [(170, Executor + 0x10, 8)], Memory.History.MemoryHistoryStoreHelper.Calls((1, 300)))
            : Build(blocks, writes);

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "CXStmtSelect",
            [Executor] = "CEsExec",
            [CompiledOperand] = "CValComp",
            [RuntimeValue] = "CValSSInRow"
        };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages(150) : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      names: new Dictionary<ulong, string> { [Reference] = "TextField" },
                                      boundValues: new Dictionary<ulong, (ulong Value, TracePosition Position)>
                                      {
                                          [Reference] = (RuntimeValue, At(145))
                                      },
                                      getRecord: (a, p) => a == RecordAddress && p == At(155) ? "(1:100:3)" : null);
    }

    private static TraceCompileSnapshot BuildMultiRange()
    {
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
                           (155, Inputs + 0x08, BitConverter.GetBytes(0)),
                           (155, Inputs + 0x18, BitConverter.GetBytes(1)),
                           (155, Inputs + 0x28, BitConverter.GetBytes(2)),
                           (150, First, BitConverter.GetBytes(PrimaryVtable)),
                           (150, Second, BitConverter.GetBytes(PrimaryVtable)),
                           (150, Third, BitConverter.GetBytes(PrimaryVtable))]);

        Dictionary<ulong, string> classes = new()
        {
            [Wrapper] = "CRangeEnumeratorMult",
            [First] = "CRangeEnumeratorSingle",
            [Second] = "CRangeEnumeratorSingle",
            [Third] = "CRangeEnumeratorSingle"
        };

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                          [Construct(Iterator, "CQScanRangeNew", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        return tree.GetSnapshot(At(160), 1);
    }

    private static TraceCompileTree BuildJump(bool isRun = false)
    {
        const ulong Statement = Top;

        var calls = new CallTree();

        var evaluate = calls.AddCall(calls.Root, Function("CEsExec", "GeneralEval4", 0x10), 1);

        var jump = calls.AddCall(evaluate, Function(null, "ESJump", 0x20), 1);

        var spans = new ReplaySpans();

        spans.Add([new CallSpan(1, 0, 200, 0, 1, 200, 0, Thread, 0, 1), new CallSpan(153, 0, 154, 5, 153, 154, 1, Thread, 1, 1)]);

        var timeline = spans.Build([new CallNode(-1, 0x10, 0, 1), new CallNode(0, 0x20, 0, 1)], [evaluate, jump]);

        MemoryBlock[] blocks =
        [
            Block(Statement, 0x100, 1),
            Block(Executor, 0x88, 1),
            Block(Compiled, 0x80, 1),
            Block(Instructions, 0x60, 1)
        ];

        (ulong, ulong, byte[])[] writes =
        [
            (50, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
            (50, Instructions, BitConverter.GetBytes(JumpHandler)),
            (50, Instructions + 0x08, BitConverter.GetBytes(0)),
            (50, Instructions + 0x10, BitConverter.GetBytes(2L)),
            (50, Instructions + 0x20, BitConverter.GetBytes(LoadHandler)),
            (50, Instructions + 0x28, BitConverter.GetBytes(-1)),
            (50, Instructions + 0x40, new byte[0x20]),
            (130, Executor + 0x10, BitConverter.GetBytes(Compiled)),
            (130, Executor + 0x18, new byte[0x10]),
            (130, Statement + 0xD0, BitConverter.GetBytes(Executor)),
            (152, Executor + 0x20, BitConverter.GetBytes(Instructions)),
            (154, Executor + 0x20, BitConverter.GetBytes(Instructions + 0x20)),
            (155, Executor + 0x20, BitConverter.GetBytes(Instructions + 0x40)),
            (160, Statement + 0x0C, [1]),
            (160, Compiled + 0x20, [2])
        ];

        var store = isRun ? BuildWithReads(blocks, writes, [(170, Executor + 0x10, 8)], timeline) : Build(blocks, writes, timeline);

        Dictionary<ulong, string> classes = new() { [Statement] = "CXStmtSelect", [Executor] = "CEsExec" };

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages(150) : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Compiled, "CEsComp", 50), Construct(Statement, "CXStmtSelect", 110)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      getSymbol: a => a == JumpHandler ? "ESJump" : a == LoadHandler ? "GetData" : null);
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

    private static TraceCompileSnapshotNode GetNode(TraceCompileSnapshot snapshot, ulong address)
        => snapshot.Nodes.Single(n => n.Key == (long)address);

    private static bool Contains(TraceCompileSnapshot snapshot, ulong address) => snapshot.Nodes.Any(n => n.Key == (long)address);

    private static string? GetProperty(TraceCompileSnapshot snapshot, ulong address, string name)
        => GetNode(snapshot, address).Properties.SingleOrDefault(p => p.Name == name)?.Value;

    private static (ulong, string, uint, TracePosition) Construct(ulong address, string className, ulong position)
        => (address, className, Thread, At(position));

    private static List<TraceCompileSnapshotNode> GetManagerSnapshot(ulong managerSetAt,
                                                                     TraceTimeline calls,
                                                                     ulong sessionSetAt = 150,
                                                                     bool isSessionShown = false)
    {
        const ulong Statement = Top;

        const ulong Scan = Range;

        const ulong Session = Child;

        const ulong Manager = Value;

        var layout = EngineLayout.Latest;

        ulong GetOffset(string className, string field) => (ulong)layout.GetStructure(className).Get(field).Offset;

        var store = BuildWithReads([Block(Statement, 0x100, 1),
                                    Block(Scan, 0x200, 140),
                                    Block(Iterator, 0x240, 140),
                                    Block(Rowset, 0x200, 140),
                                    Block(Session, 0x400, 140),
                                    Block(Manager, 0x80, 140)],
                                   [(150, Statement + 0xC0, BitConverter.GetBytes(Scan)),
                                    (150, Scan + GetOffset("CQueryScan", "Root Iterator"), BitConverter.GetBytes(Iterator)),
                                    (150, Iterator + GetOffset("CQScanRowsetNew", "Rowset"), BitConverter.GetBytes(Rowset)),
                                    (150, Rowset + GetOffset("RowsetNewSS", "HoBt Id"), BitConverter.GetBytes(RowsetHoBtId)),
                                    (sessionSetAt, Rowset + GetOffset("RowsetNewSS", "Data Set Session"), BitConverter.GetBytes(Session)),
                                    (140, Session + GetOffset("IndexDataSetSession", "User Information"), new byte[sizeof(ulong)]),
                                    (managerSetAt,
                                     Session + GetOffset("IndexDataSetSession", "User Information"),
                                     BitConverter.GetBytes(Manager)),
                                    (managerSetAt, Iterator + GetOffset("CQScanRangeNew", "Current Range"), BitConverter.GetBytes(1)),
                                    (160, Statement + 0x0C, [1])],
                                   [],
                                   calls);

        Dictionary<ulong, string> classes = new()
        {
            [Statement] = "CXStmtSelect",
            [Scan] = "CQueryScan",
            [Iterator] = "CQScanRangeNew",
            [Rowset] = "RowsetNewSS",
            [Session] = "IndexDataSetSession",
            [Manager] = "BTreeMgr"
        };

        TraceStage[] stages =
        [
            Compile,
            Stage("Execution Setup", 120, 200, TraceStageRole.Execution),
            Stage("Query Run", 160, 190, TraceStageRole.Run, 1),
            Stage("Shutdown", 250, 300, TraceStageRole.Shutdown)
        ];

        var tree = TraceCompileTree.Build(store,
                                          Compile,
                                          stages,
                                          [Construct(Statement, "CXStmtSelect", 110),
                                           Construct(Scan, "CQueryScan", 140),
                                           Construct(Iterator, "CQScanRangeNew", 140),
                                           Construct(Rowset, "RowsetNewSS", 140),
                                           Construct(Session, "IndexDataSetSession", 140)],
                                          (a, _) => classes.GetValueOrDefault(a));

        var shown = new Dictionary<string, IReadOnlySet<string>>
        {
            ["IndexDataSetSession"] = new HashSet<string> { "User Information" }
        };

        if (isSessionShown)
        {
            shown["RowsetNewSS"] = new HashSet<string> { "Data Set Session" };
        }

        var fields = new TraceCompileFields(shown, new Dictionary<string, IReadOnlySet<string>>());

        return tree.GetSnapshot(At(165), 2, fields).Nodes;
    }

    private static TraceCompileTree BuildTree(MemoryHistoryStore store,
                                              (ulong, string, uint, TracePosition)[] constructions,
                                              TraceStage[]? stages = null)
    {
        stages ??= [Compile];

        return TraceCompileTree.Build(store, stages[0], stages, constructions, (a, _) => Classes.GetValueOrDefault(a));
    }

    private static TraceCompileTree BuildSentRow(IReadOnlyList<(ulong Writer, ulong Target, TracePosition Position)>? writers = null,
                                                 string? valueClass = null,
                                                 bool isOperand = false,
                                                 IReadOnlyList<(ulong Source,
                                                                ulong Target,
                                                                TracePosition Position,
                                                                string? Label)>? fills = null,
                                                 bool hasProgram = false,
                                                 bool isRun = false)
    {
        var variant = new byte[0x20];

        BitConverter.GetBytes(0x100000UL).CopyTo(variant, 0x00);

        BitConverter.GetBytes(20L).CopyTo(variant, 0x08);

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
                           (135, Executor + 0x10, BitConverter.GetBytes(Compiled)),
                           (135, Executor + 0x28, BitConverter.GetBytes(isOperand ? Outputs : 0)),
                           (135, Outputs, BitConverter.GetBytes(Value)),
                           (50, Compiled + 0x20, [1]),
                           (50, Range + 0x900, BitConverter.GetBytes(Inputs)),
                           (50, Inputs, BitConverter.GetBytes(Column)),
                           (50, Column + 0x08, BitConverter.GetBytes(Children)),
                           (50, Children, BitConverter.GetBytes(0x0000003800000138UL)),
                           (50, Children + 0x28, BitConverter.GetBytes(Name)),
                           (50, Name, "Id\0"u8.ToArray().SelectMany(b => new[] { b, (byte)0 }).ToArray()),
                           (165, Value, variant),
                           (190, Top + 0x0C, [1])]);

        Dictionary<ulong, string> classes = new()
        {
            [Top] = "CXStmtSelect",
            [Range] = "CStmtSelect",
            [Inputs] = "CFmtTds",
            [Column] = "CColMetaDataCached",
            [Executor] = "CEsExec"
        };

        if (valueClass is not null)
        {
            classes[Value] = valueClass;
        }

        return TraceCompileTree.Build(store,
                                      Compile,
                                      isRun ? GetRunStages() : [Compile, Stage("Execution Setup", 120, 200, TraceStageRole.Execution)],
                                      [Construct(Compiled, "CEsComp", 50), Construct(Top, "CXStmtSelect", 130)],
                                      (a, _) => classes.GetValueOrDefault(a),
                                      fills: [(Value, Column, At(170), null), .. fills ?? []],
                                      writers: writers ?? [(Executor, Column, At(170))],
                                      getSymbol: a => a == LoadHandler ? "GetData" : a == StoreHandler ? "SetMultData" : null,
                                      getStaticClass: a => a == StaticValue ? "CValQPNull" : null);
    }

    private static (ulong, ulong, byte[])[] OutputProgramWrites
        => [(50, Compiled + 0x18, BitConverter.GetBytes(Instructions)),
            (50, Compiled + 0x28, BitConverter.GetBytes(CompiledOperands)),
            (50, Compiled + 0x30, BitConverter.GetBytes(2)),
            (50, CompiledOperands, BitConverter.GetBytes(Value)),
            (50, CompiledOperands + 8, BitConverter.GetBytes(StaticValue)),
            (50, Instructions, BitConverter.GetBytes(LoadHandler)),
            (50, Instructions + 0x08, BitConverter.GetBytes(-1)),
            (50, Instructions + 0x0C, BitConverter.GetBytes(1)),
            (50, Instructions + 0x20, BitConverter.GetBytes(StoreHandler)),
            (50, Instructions + 0x28, BitConverter.GetBytes(1)),
            (50, Instructions + 0x2C, BitConverter.GetBytes(0))];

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
