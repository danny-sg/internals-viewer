using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Timeline.Enums;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree;

[Trait("Category", "Unit")]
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
    public void A_Tree_Hangs_Off_The_Current_Stage()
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

        var parents = (GetNode(tree.GetSnapshot(At(15)), Expression).Parent, GetNode(tree.GetSnapshot(At(40)), Expression).Parent);

        Assert.Equal((1L, 2L), parents);
    }

    [Fact]
    public void Only_The_Current_Stage_Is_Shown()
    {
        var store = Build([Block(Expression, 0xB0, 2)], [(5, Expression + 0x40, [1]), (60, Expression + 0x48, [3])]);

        TraceStage[] stages =
        [
            Compile,
            Stage("Algebrization", 10, 20, TraceStageRole.Unit, 1),
            Stage("Plan Build", 30, 90, TraceStageRole.Unit, 1)
        ];

        var snapshot = BuildTree(store, [Construct(Expression, "COptExpr", 3)], stages).GetSnapshot(At(40));

        Assert.Equal((2, "Plan Build"), (snapshot.Unit, string.Join(", ", snapshot.Nodes.Where(n => n.IsStage).Select(n => n.Name))));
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
                           (2, Table + 0xE0, BitConverter.GetBytes(ObjectName)),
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

        var name = snapshot.Nodes.Single(n => n.Address == ObjectName);

        Assert.Equal((reference.Key, "Table", table.Key, "ClusteredTable"), (table.Parent, table.Field, name.Parent, name.Value));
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

        var name = snapshot.Nodes.Single(n => n.Address == QualifiedName);

        Assert.Equal(((long)Expression, "Column", reference.Key, "Expr1002"), (reference.Parent, reference.Field, name.Parent, name.Value));
    }

    [Fact]
    public void A_Get_Links_Down_To_The_Name_Of_Its_Table()
    {
        var store = Build([Block(Expression, 0xB0, 2), Block(Operator, 0x60, 1), Block(Table, 0x100, 1), Block(ObjectName, 0x40, 1),
                           Block(Name, 0x40, 1)],
                          [(2, Operator + 0x28, BitConverter.GetBytes(Table)),
                           (2, Table + 0xE0, BitConverter.GetBytes(ObjectName)),
                           (2, ObjectName + 0x20, BitConverter.GetBytes(Name)),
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

        var name = snapshot.Nodes.Single(n => n.Address == ObjectName);

        Assert.Equal(((long)Expression, "Table", table.Key, "Name", "ClusteredTable"),
                     (table.Parent, table.Field, name.Parent, name.Field, name.Value));
    }

    [Fact]
    public void A_Reference_Linked_From_Two_Identifiers_Shows_Under_Both()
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

        var references = tree.GetSnapshot(At(10)).Nodes.Where(n => n.Address == Column).ToList();

        Assert.Equal([((long)Child, "TextField"), ((long)OtherChild, "TextField")],
                     references.Select(r => (r.Parent, r.Value)).OrderBy(r => r.Parent));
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

    private static (ulong, string, uint, TracePosition) Construct(ulong address, string className, ulong position)
        => (address, className, Thread, At(position));

    private static TraceCompileTree BuildTree(MemoryHistoryStore store,
                                              (ulong, string, uint, TracePosition)[] constructions,
                                              TraceStage[]? stages = null)
    {
        stages ??= [Compile];

        return TraceCompileTree.Build(store, stages[0], stages, constructions, (a, _) => Classes.GetValueOrDefault(a));
    }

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
