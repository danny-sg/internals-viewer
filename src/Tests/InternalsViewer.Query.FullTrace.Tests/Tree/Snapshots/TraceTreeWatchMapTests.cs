using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Snapshots;

[Trait("Category", "Unit")]
public class TraceTreeWatchMapTests
{
    [Fact]
    public void The_Same_Field_Of_Objects_On_The_Same_Path_Is_One_Breakpoint()
    {
        var (first, second) = (Node(1, 0x1000, 0, "Scanner", ("Page", 0x20, 4)), Node(2, 0x2000, 1, "Scanner", ("Page", 0x20, 4)));

        var breakpoint = TraceTreeBreakpoint.Create(first, "Page", -1);

        var chains = new TraceTreeWatchMap([first, second]).GetWatchChains(breakpoint);

        Assert.Equal((breakpoint, true, true),
                     (TraceTreeBreakpoint.Create(second, "Page", -1),
                      chains.Exists(c => c.Watches.Contains(new TraceTreeWatch(0, 0x20, 4))),
                      chains.Exists(c => c.Watches.Contains(new TraceTreeWatch(1, 0x20, 4)))));
    }

    [Fact]
    public void The_Same_Field_On_The_Same_Path_From_Another_Root_Is_Another_Breakpoint()
    {
        var first = Node(1, 0x1000, 0, "Scanner", ("Page", 0x20, 4)) with { PathRoot = 0x1000 };

        var second = Node(2, 0x2000, 1, "Scanner", ("Page", 0x20, 4)) with { PathRoot = 0x2000 };

        var breakpoint = TraceTreeBreakpoint.Create(first, "Page", -1);

        var chains = new TraceTreeWatchMap([first, second]).GetWatchChains(breakpoint);

        Assert.Equal((false, true, false),
                     (breakpoint == TraceTreeBreakpoint.Create(second, "Page", -1),
                      chains.Exists(c => c.Watches.Contains(new TraceTreeWatch(0, 0x20, 4))),
                      chains.Exists(c => c.Watches.Contains(new TraceTreeWatch(1, 0x20, 4)))));
    }

    [Fact]
    public void A_Value_Reached_Through_A_Pointer_Also_Watches_The_Pointer()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Buffer", 0x10, 8));

        var buffer = Node(2, 0x5000, 1, "Scanner > Buffer", ("Page", 0x20, 6)) with { Parent = 1, Field = "Buffer" };

        Assert.Equal([new TraceTreeWatch(1, 0x20, 6), new TraceTreeWatch(0, 0x10, 8)],
                     new TraceTreeWatchMap([scanner, buffer]).GetWatches(buffer, "Page", -1));
    }

    [Fact]
    public void A_Value_In_An_Embedded_Object_Does_Not_Watch_The_Whole_Object()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Row", 0x40, 0x30));

        var row = Node(2, 0x1040, 0, "Scanner > Row", ("Record", 0x08, 8)) with
        {
            Parent = 1,
            Field = "Row",
            Watch = new TraceTreeWatch(0, 0x40, 0x30)
        };

        Assert.Equal([new TraceTreeWatch(0, 0x48, 8)], new TraceTreeWatchMap([scanner, row]).GetWatches(row, "Record", -1));
    }

    [Fact]
    public void A_Linked_Object_Watches_The_Field_That_Links_To_It()
    {
        var session = Node(1, 0x1000, 0, "Session", ("Row Scanner", 0x18, 8)) with
        {
            LinkFields = new Dictionary<long, string> { [2] = "Row Scanner" }
        };

        var scanner = Node(2, 0x3000, 1, "Session > Row Scanner", ("Root Page", 0x30, 6));

        Assert.Equal([new TraceTreeWatch(1, 0x30, 6), new TraceTreeWatch(0, 0x18, 8)],
                     new TraceTreeWatchMap([session, scanner]).GetWatches(scanner, "Root Page", -1));
    }

    [Fact]
    public void An_Owner_With_No_Pointer_To_The_Object_Is_Passed_Over_For_One_That_Has()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Page Context", 0x18, 8));

        var context = Node(2, 0x2000, 1, "Scanner > Page Context", ("Buffer", 0x30, 8)) with
        {
            Parent = 1,
            Field = "Page Context",
            LinkFields = new Dictionary<long, string> { [4] = "Buffer" }
        };

        var handle = Node(3, 0x3000, 2, "Handle") with { Watch = null };

        var buffer = Node(4, 0x5000, 3, "Handle > Buffer", ("Page", 0x70, 6)) with { Parent = 3, Field = "Buffer" };

        Assert.Equal([new TraceTreeWatch(3, 0x70, 6), new TraceTreeWatch(1, 0x30, 8), new TraceTreeWatch(0, 0x18, 8)],
                     new TraceTreeWatchMap([scanner, context, handle, buffer]).GetWatches(buffer, "Page", -1));
    }

    [Fact]
    public void A_Slot_With_No_Address_Watches_Through_The_Buffer_That_Holds_It_Before_A_Pointer_Into_It()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Prefetch Buffer", 0x10, 8));

        var buffer = Node(2, 0x5000, 1, "Scanner > Prefetch Buffer") with { Parent = 1, Field = "Prefetch Buffer" };

        var slot = Node(3, 0, 1, "Prefetch Buffer Slot") with
        {
            Parent = 2,
            Field = "Slots",
            Index = 2,
            Watch = new TraceTreeWatch(1, 0x40, 0x20)
        };

        var program = Node(4, 0x8000, 3, "Program", ("Reference", 0x10, 8));

        var reference = Node(5, 0x7000, 2, "Program > Reference", ("Value", 0x08, 8)) with
        {
            Parent = 4,
            Field = "Reference",
            LinkFields = new Dictionary<long, string> { [3] = "Value" }
        };

        Assert.Equal([new TraceTreeWatch(1, 0x40, 0x20), new TraceTreeWatch(0, 0x10, 8)],
                     new TraceTreeWatchMap([scanner, buffer, slot, program, reference]).GetWatches(buffer, "Slots", 2));
    }

    [Fact]
    public void A_Value_With_No_Bytes_Watches_The_Pointer_To_It()
    {
        var column = Node(1, 0x1000, 0, "Column", ("Data", 0x10, 8)) with
        {
            LinkFields = new Dictionary<long, string> { [2] = "Data" }
        };

        var value = Node(2, 0x5000, 1, "Column > Value") with { Parent = 1, Field = "Value", Watch = new TraceTreeWatch(1, 0, 0) };

        Assert.Equal([new TraceTreeWatch(0, 0x10, 8)], new TraceTreeWatchMap([column, value]).GetWatches(column, "Value", -1));
    }

    [Fact]
    public void A_Field_Of_An_Empty_Object_Is_Watched_Through_The_Pointer_That_Would_Lead_To_It()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Buffer", 0x10, 8));

        var buffer = Node(2, 0, 0, "Scanner > Buffer", ("Page", 0x20, 6)) with { Parent = 1, Field = "Buffer", Watch = null };

        var chain = new TraceTreeWatchMap([scanner, buffer]).GetWatchChains(TraceTreeBreakpoint.Create(buffer, "Page", -1))
                                                              .Single();

        Assert.Equal((new TraceTreeWatch(0, 0x10, 8), 0x20L, 6), (chain.Watches.Single(), chain.Offsets.Single(), chain.Length));
    }

    [Fact]
    public void An_Object_Breakpoint_Watches_Its_Own_Values_And_Its_Embedded_Objects_But_Not_The_Objects_It_Points_To()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Buffer", 0x10, 8), ("Page", 0x20, 4), ("Row", 0x40, 0x30)) with
        {
            Properties = [new TraceTreeProperty("Page", "1:100")]
        };

        var row = Node(2, 0x1040, 0, "Scanner > Row", ("Record", 0x08, 8)) with
        {
            Parent = 1,
            Field = "Row",
            Type = TraceTreeNodeType.EmbeddedObject,
            Watch = new TraceTreeWatch(0, 0x40, 0x30),
            Properties = [new TraceTreeProperty("Record", "0x10")]
        };

        var buffer = Node(3, 0x5000, 1, "Scanner > Buffer", ("Slot", 0x10, 8)) with
        {
            Parent = 1,
            Field = "Buffer",
            Properties = [new TraceTreeProperty("Slot", "0x20")]
        };

        var breakpoint = TraceTreeBreakpoint.Create(scanner, TraceTreeBreakpointType.Object);

        var chains = new TraceTreeWatchMap([scanner, row, buffer]).GetWatchChains(breakpoint);

        Assert.Equal([new TraceTreeWatch(0, 0x20, 4),
                      new TraceTreeWatch(0, 0x40, 0x30),
                      new TraceTreeWatch(0, 0x10, 8),
                      new TraceTreeWatch(0, 0x48, 8)],
                     chains.Select(c => c.Watches[0]));
    }

    [Fact]
    public void A_Container_Breakpoint_Also_Watches_The_Other_Objects_In_The_Container()
    {
        var scan = Node(1, 0x1000, 0, "Scan", ("Buffer", 0x10, 8), ("Page", 0x20, 4)) with
        {
            Properties = [new TraceTreeProperty("Page", "1:100")]
        };

        var buffer = Node(2, 0x5000, 1, "Scan > Buffer", ("Slot", 0x10, 8)) with
        {
            Parent = 1,
            Field = "Buffer",
            Container = 1,
            Properties = [new TraceTreeProperty("Slot", "0x20")]
        };

        var other = Node(3, 0x9000, 2, "Other", ("Value", 0x08, 4)) with { Properties = [new TraceTreeProperty("Value", "1")] };

        var map = new TraceTreeWatchMap([scan, buffer, other]);

        var container = map.GetWatchChains(TraceTreeBreakpoint.Create(scan, TraceTreeBreakpointType.Container));

        var watches = container.Select(c => c.Watches[0]).ToList();

        Assert.Equal((true, true, true, false, false),
                     (watches.Contains(new TraceTreeWatch(0, 0x20, 4)),
                      watches.Contains(new TraceTreeWatch(0, 0x10, 8)),
                      watches.Contains(new TraceTreeWatch(1, 0x10, 8)),
                      watches.Contains(new TraceTreeWatch(2, 0x08, 4)),
                      map.GetWatchChains(TraceTreeBreakpoint.Create(scan, TraceTreeBreakpointType.Object))
                         .Exists(c => c.Watches.Contains(new TraceTreeWatch(1, 0x10, 8)))));
    }

    [Fact]
    public void A_Field_With_No_Memory_Has_No_Watches()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Page", 0x20, 4));

        Assert.Empty(new TraceTreeWatchMap([scanner]).GetWatches(scanner, "Missing", -1));
    }

    [Theory]
    [InlineData("Page", true)]
    [InlineData("Missing", false)]
    public void An_Object_Can_Be_Watched_When_Any_Of_Its_Values_Has_Memory(string property, bool isWatchable)
    {
        var scanner = Node(1, 0x1000, 0, "Scanner", ("Page", 0x20, 4)) with { Properties = [new TraceTreeProperty(property, "1:100")] };

        var map = new TraceTreeWatchMap([scanner]);

        Assert.Equal((isWatchable, isWatchable, isWatchable),
                     (map.IsWatchable(TraceTreeBreakpoint.Create(scanner, TraceTreeBreakpointType.Object)),
                      map.IsWatchable(TraceTreeBreakpoint.Create(scanner, TraceTreeBreakpointType.Container)),
                      map.IsWatchable(TraceTreeBreakpoint.Create(scanner, property, -1))));
    }

    [Fact]
    public void Checking_An_Object_Can_Be_Watched_Costs_The_Same_However_Many_Values_It_Has()
    {
        Assert.Equal(GetAllocatedBytes(2), GetAllocatedBytes(200));

        static long GetAllocatedBytes(int count)
        {
            var fields = Enumerable.Range(0, count).Select(i => (Field: $"Field {i}", Offset: i, Length: 1)).ToArray();

            var scanner = Node(1, 0x1000, 0, "Scanner", fields) with
            {
                Properties = [.. fields.Select(f => new TraceTreeProperty(f.Field, "1"))]
            };

            var map = new TraceTreeWatchMap([scanner]);

            var breakpoint = TraceTreeBreakpoint.Create(scanner, TraceTreeBreakpointType.Object);

            return AllocationHelper.GetAllocatedBytes(() => map.IsWatchable(breakpoint));
        }
    }

    [Fact]
    public void Looking_For_A_Watch_On_A_Row_Does_Not_Allocate()
    {
        var scanner = Node(1, 0x1000, 0, "Scanner") with { Properties = [new TraceTreeProperty("Page", "1:100")] };

        Assert.Equal(0, AllocationHelper.GetAllocatedBytes(() =>
        {
            TraceTreeWatchMap.GetPropertyRecord(scanner, "Page", -1);

            TraceTreeWatchMap.GetPropertyFrame(scanner, "Page", -1);
        }));
    }

    private static TraceTreeSnapshotNode Node(long key,
                                              ulong address,
                                              int block,
                                              string objectPath,
                                              params (string Field, int Offset, int Length)[] fields)
        => new(key, TraceTreeSnapshotNode.NoParent, TraceTreeNodeType.LinkedObject, objectPath, address, At(1))
        {
            ObjectPath = objectPath,
            Watch = new TraceTreeWatch(block, 0, 0x100),
            FieldOffsets = fields.ToDictionary(f => f.Field, f => f.Offset),
            FieldLengths = fields.ToDictionary(f => f.Field, f => f.Length)
        };
}
