using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Tests.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using static InternalsViewer.Query.FullTrace.Tests.Tree.TreeScenarioHelper;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Tree;

[Trait("Category", "Unit")]
[Collection(UserTreeFileTests.CollectionName)]
public class TraceTreeWatchTests
{
    private const uint Thread = 9;

    private const ulong First = 0x1F4_0000_1000;

    private const ulong Second = 0x1F4_0000_2000;

    private const ulong Scanner = 0x1F4_0000_3000;

    private const ulong Top = 0x1F4_0000_B000;

    private const ulong Compiled = 0x1F4_0000_E000;

    private static readonly TraceStage Compile
        = new("Compilation",
              new CallTreeNode(),
              Thread,
              new TraceSpan(new TracePoint(At(0), 0), new TracePoint(At(100), 0), 0, 0, default),
              0)
        {
            Role = TraceStageRole.Compilation
        };

    [Fact]
    public void Every_Change_After_The_Start_Of_The_Range_Is_A_Hit()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1]), (20, First, [2]), (40, First, [3])]));

        Assert.Equal([At(20), At(40)], GetHits(tree, [CreatePath(0, 0, 1)], At(0), At(100)));
    }

    [Fact]
    public void A_Hit_Names_The_Write_That_Made_It()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1]), (20, First, [2]), (40, First, [3])]));

        Assert.Equal([1, 2], tree.GetHits([CreatePath(0, 0, 1)], At(0), At(100)).Select(h => h.Write));
    }

    [Fact]
    public void A_Hit_Is_After_The_Start_And_Up_To_The_End_Of_Its_Range()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1]), (20, First, [2]), (40, First, [3]), (60, First, [4])]));

        Assert.Equal([At(40)], GetHits(tree, [CreatePath(0, 0, 1)], At(20), At(40)));
    }

    [Fact]
    public void A_Write_Outside_The_Watched_Bytes_Is_Not_A_Change()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1, 1]), (20, First + 1, [2])]));

        Assert.Equal((false, true, 0),
                     (tree.IsChanged(new TraceTreeWatch(0, 0, 1), At(5), At(30)),
                      tree.IsChanged(new TraceTreeWatch(0, 1, 1), At(5), At(30)),
                      GetHits(tree, [CreatePath(0, 0, 1)], At(5), At(30)).Count));
    }

    [Fact]
    public void Checking_A_Watch_For_A_Change_Does_Not_Allocate()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1]), (20, First, [2])]));

        var watch = new TraceTreeWatch(0, 0, 1);

        Assert.Equal(0, AllocationHelper.GetAllocatedBytes(() => tree.IsChanged(watch, At(5), At(30))));
    }

    [Fact]
    public void The_First_Write_Of_A_Value_Is_Not_A_Change()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(20, First, [1]), (40, First, [2])]));

        var watch = new TraceTreeWatch(0, 0, 1);

        Assert.Equal((false, true), (tree.IsChanged(watch, At(5), At(30)), tree.IsChanged(watch, At(5), At(40))));
    }

    [Fact]
    public void Writing_The_Same_Value_Again_Is_Not_A_Change()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1]), (20, First, [1])]));

        Assert.False(tree.IsChanged(new TraceTreeWatch(0, 0, 1), At(5), At(30)));
    }

    [Fact]
    public void Next_And_Previous_Change_Are_The_Nearest_Changes_Of_Any_Watch()
    {
        var tree = BuildTree(Build([Block(First, 0x10), Block(Second, 0x10)],
                                   [(2, First, [1]),
                                    (2, Second, [1]),
                                    (20, First, [2]),
                                    (30, Second, [2]),
                                    (35, Second, [2]),
                                    (40, First, [3]),
                                    (50, Second, [3])]));

        List<TraceTreeWatch> watches = [new(0, 0, 1), new(1, 0, 1)];

        Assert.Equal(((TracePosition?)At(30), (TracePosition?)At(40), (TracePosition?)At(30), (TracePosition?)At(20), (TracePosition?)null),
                     (tree.GetNextChange(watches, At(20), At(100))?.Position,
                      tree.GetNextChange(watches, At(30), At(100))?.Position,
                      tree.GetPreviousChange(watches, At(0), At(40))?.Position,
                      tree.GetPreviousChange(watches, At(0), At(30))?.Position,
                      tree.GetNextChange(watches, At(50), At(100))?.Position));
    }

    [Fact]
    public void The_Steps_Are_Every_Change_Of_Any_Watch_In_Order_Once_Each()
    {
        var tree = BuildTree(Build([Block(First, 0x10), Block(Second, 0x10)],
                                   [(2, First, [1]),
                                    (2, Second, [1]),
                                    (20, First, [2]),
                                    (30, Second, [2]),
                                    (35, Second, [2]),
                                    (40, First, [3]),
                                    (40, Second, [3]),
                                    (50, Second, [4])]));

        List<TraceTreeWatch> watches = [new(0, 0, 1), new(1, 0, 1)];

        Assert.Equal([At(20), At(30), At(40), At(50)], tree.GetSteps(watches, At(10), At(100)).Select(s => s.Point.Position));
    }

    [Fact]
    public void A_Change_Is_Only_Seen_Inside_Its_Range()
    {
        var tree = BuildTree(Build([Block(First, 0x10)], [(2, First, [1]), (20, First, [2])]));

        var watch = new TraceTreeWatch(0, 0, 1);

        Assert.Equal((true, true, false, false),
                     (tree.IsChanged(watch, At(10), At(20)),
                      tree.IsChanged(watch, At(19), At(30)),
                      tree.IsChanged(watch, At(20), At(30)),
                      tree.IsChanged(watch, At(5), At(19))));
    }

    [Fact]
    public void The_Hits_Of_Every_Path_Are_Merged_In_Order()
    {
        var store = Build([Block(First, 0x10), Block(Second, 0x10)],
                          [(2, First, [1]), (2, Second, [1]), (30, First, [2]), (25, Second, [2]), (50, Second, [3])]);

        var tree = BuildTree(store);

        Assert.Equal([At(25), At(30), At(50)],
                     GetHits(tree, [CreatePath(GetBlock(store, First), 0, 1), CreatePath(GetBlock(store, Second), 0, 1)], At(0), At(100)));
    }

    [Fact]
    public void A_Node_Watches_Its_Object_And_Each_Of_Its_Fields()
    {
        var store = Build([Block(Top, 0xB0, 1), Block(Compiled, 0x80, 1)],
                          [(2, Top + 0x88, BitConverter.GetBytes(Compiled)),
                           (2, Compiled + 0x08, [1]),
                           (20, Top, [1]),
                           (20, Compiled, [1])])
                    .WithTestLayout();

        var tree = TraceTree.Build(new FakeTraceRepository(store)
                                   {
                                       Constructions = [(Top, "TestPlanObject", Thread, At(2)), (Compiled, "TestProgram", Thread, At(2))]
                                   },
                                   Compile,
                                   [Compile],
                                   definition: Rules());

        var top = tree.GetSnapshot(At(10)).Nodes.Single(n => n.Key == (long)Top);

        var block = GetBlock(store, Top);

        Assert.Equal((block, 0, new TraceTreeWatch(block, 0x88, 8), null),
                     (top.Watch?.Block, top.Watch?.Offset, top.GetFieldWatch("Expression"), top.GetFieldWatch("Missing")));
    }

    [Fact]
    public void Moving_A_Pointer_To_Another_Object_Changes_The_Value_Behind_It()
    {
        var store = Build([Block(Scanner, 0x20), Block(First, 0x40), Block(Second, 0x40)],
                          [(2, Scanner + 0x10, BitConverter.GetBytes(First)),
                           (2, First + 0x20, [1]),
                           (2, Second + 0x20, [1]),
                           (30, Scanner + 0x10, BitConverter.GetBytes(Second))]);

        var tree = BuildTree(store);

        Assert.Equal([At(30)], GetHits(tree, GetBufferPaths(store, tree, At(10)), At(10), At(40)));
    }

    [Fact]
    public void A_Hit_Follows_The_Pointer_To_The_Object_It_Moves_To()
    {
        var store = Build([Block(Scanner, 0x20), Block(First, 0x40), Block(Second, 0x40)],
                          [(2, Scanner + 0x10, BitConverter.GetBytes(First)),
                           (2, First + 0x20, [1]),
                           (2, Second + 0x20, [1]),
                           (20, First + 0x20, [2]),
                           (30, Scanner + 0x10, BitConverter.GetBytes(Second)),
                           (50, Second + 0x20, [3]),
                           (60, First + 0x20, [4])]);

        var tree = BuildTree(store);

        Assert.Equal([At(20), At(30), At(50)], GetHits(tree, GetBufferPaths(store, tree, At(10)), At(0), At(100)));
    }

    [Fact]
    public void A_Pointer_Set_During_The_Range_Is_Followed_Without_Being_A_Hit()
    {
        var store = Build([Block(Scanner, 0x20), Block(First, 0x40)],
                          [(2, First + 0x20, [1]),
                           (30, Scanner + 0x10, BitConverter.GetBytes(First)),
                           (40, First + 0x20, [2])]);

        var tree = BuildTree(store);

        Assert.Equal([At(40)], GetHits(tree, GetBufferPaths(store, tree, At(35)), At(0), At(100)));
    }

    [Fact]
    public void A_Breakpoint_On_A_Field_Of_An_Empty_Object_Hits_When_Its_Pointer_Is_Set_And_When_The_Field_Changes()
    {
        var store = Build([Block(Scanner, 0x20), Block(First, 0x40)],
                          [(2, Scanner + 0x10, BitConverter.GetBytes(0UL)),
                           (2, First + 0x20, [1]),
                           (30, Scanner + 0x10, BitConverter.GetBytes(First)),
                           (40, First + 0x20, [2])]);

        var tree = BuildTree(store);

        var scanner = Node(1, Scanner, GetBlock(store, Scanner), "Scanner", ("Buffer", 0x10, 8));

        var buffer = Node(2, 0, 0, "Scanner > Buffer", ("Page", 0x20, 1)) with { Parent = 1, Field = "Buffer", Watch = null };

        var chains = new TraceTreeWatchMap([scanner, buffer]).GetWatchChains(TraceTreeBreakpoint.Create(buffer, "Page", -1));

        List<TraceTreeWatchPath> paths = [.. chains.Select(c => tree.GetWatchPath(c, At(10))).OfType<TraceTreeWatchPath>()];

        Assert.Equal([At(30), At(40)], GetHits(tree, paths, At(10), At(100)));
    }

    [Fact]
    public void A_Breakpoint_On_A_Field_Of_A_Released_Object_Follows_The_Pointer_That_Held_It()
    {
        var store = Build([Block(Scanner, 0x20), Block(First, 0x40)],
                          [(2, Scanner + 0x10, BitConverter.GetBytes(0UL)),
                           (2, First + 0x20, [1]),
                           (30, Scanner + 0x10, BitConverter.GetBytes(First)),
                           (40, First + 0x20, [2]),
                           (50, Scanner + 0x10, BitConverter.GetBytes(0UL))]);

        var tree = BuildTree(store);

        Assert.Equal([At(30), At(40), At(50)], GetHits(tree, GetBufferPaths(store, tree, At(60)), At(0), At(100)));
    }

    [Fact]
    public void A_Path_Starts_Below_A_Pointer_That_Does_Not_Lead_To_The_Next_Watch()
    {
        var store = Build([Block(Scanner, 0x20), Block(First, 0x40), Block(Second, 0x40)],
                          [(2, Scanner + 0x10, BitConverter.GetBytes(First)), (2, Second + 0x20, [1])]);

        var value = new TraceTreeWatch(GetBlock(store, Second), 0x20, 1);

        var path = BuildTree(store).GetWatchPath([value, new TraceTreeWatch(GetBlock(store, Scanner), 0x10, 8)], At(10));

        Assert.Equal((value, 0), (path?.Root, path?.Offsets.Length));
    }

    private static List<TraceTreeWatchPath> GetBufferPaths(MemoryHistoryStore store, TraceTree tree, TracePosition at)
    {
        var scanner = Node(1, Scanner, GetBlock(store, Scanner), "Scanner", ("Buffer", 0x10, 8));

        var buffer = Node(2, First, GetBlock(store, First), "Scanner > Buffer", ("Page", 0x20, 1)) with { Parent = 1, Field = "Buffer" };

        var chains = new TraceTreeWatchMap([scanner, buffer]).GetWatchChains(TraceTreeBreakpoint.Create(buffer, "Page", -1));

        return [.. chains.Select(c => tree.GetWatchPath(c, at)).OfType<TraceTreeWatchPath>()];
    }

    private static List<TracePosition> GetHits(TraceTree tree,
                                               List<TraceTreeWatchPath> paths,
                                               TracePosition after,
                                               TracePosition to)
        => [.. tree.GetHits(paths, after, to).Select(h => h.Point.Position)];

    private static TraceTreeWatchPath CreatePath(int block, int offset, int length)
        => new(new TraceTreeWatch(block, offset, length), [], length);

    private static TraceTreeSnapshotNode Node(long key,
                                              ulong address,
                                              int block,
                                              string objectPath,
                                              params (string Field, int Offset, int Length)[] fields)
        => new(key, TraceTreeSnapshotNode.NoParent, TraceTreeNodeType.LinkedObject, objectPath, address, At(1))
        {
            ObjectPath = objectPath,
            Watch = new TraceTreeWatch(block, 0, 0x40),
            FieldOffsets = fields.ToDictionary(f => f.Field, f => f.Offset),
            FieldLengths = fields.ToDictionary(f => f.Field, f => f.Length)
        };

    private static TraceTree BuildTree(MemoryHistoryStore store)
        => TraceTree.Build(new FakeTraceRepository(store) { Constructions = [] },
                           Compile,
                           [Compile],
                           definition: Rules());
}
