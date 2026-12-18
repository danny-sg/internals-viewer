using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Snapshots;

[Trait("Category", "Unit")]
public class TraceTreeRunStructureTests
{
    [Fact]
    public void A_Node_Missing_At_A_Position_Is_Kept_Empty_Under_Its_Owner()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1), Child(2, 1, "Buffer") with { Properties = [new TraceTreeProperty("Page", "1:100")] }]);

        var nodes = structure.Apply([Node(1)]);

        var buffer = nodes.Single(n => n.Key == 2);

        Assert.Equal((2, 1L, true, "Page", string.Empty),
                     (nodes.Count, buffer.Parent, buffer.IsEmpty, buffer.Properties.Single().Name, buffer.Properties.Single().Value));
    }

    [Fact]
    public void A_Row_Missing_At_A_Position_Is_Kept_Blank_In_Its_Place_With_The_Longest_Value_Of_The_Run()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Properties = [Property("Page", "1:100"), Property("Latch State", "Shared Count 1")] }]);

        var node = structure.Apply([Node(1) with { Properties = [Property("Latch State", "Free")] }]).Single();

        Assert.Equal(("Page=,Latch State=Free", 14),
                     (string.Join(",", node.Properties.Select(p => $"{p.Name}={p.Value}")), node.Properties[1].MaximumLength));
    }

    [Fact]
    public void A_Row_Missing_At_A_Position_Keeps_Its_Value_Type()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Properties = [Property("Page", "1:100") with { ValueType = TraceTreeValueType.Page }] }]);

        var page = structure.Apply([Node(1)]).Single().Properties.Single();

        Assert.Equal((string.Empty, TraceTreeValueType.Page), (page.Value, page.ValueType));
    }

    [Fact]
    public void A_Length_Measured_After_The_Run_Widens_A_Row_Without_Adding_Rows_Or_Nodes()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Properties = [Property("Page", "1:1")] }]);

        structure.Measure([Node(1) with { Properties = [Property("Page", "1:10048"), Property("Status", "Free")] }, Child(2, 1, "Buffer")]);

        var nodes = structure.Apply([Node(1) with { Properties = [Property("Page", "1:1")] }]);

        Assert.Equal((1, "Page", 7),
                     (nodes.Count, string.Join(",", nodes[0].Properties.Select(p => p.Name)), nodes[0].Properties[0].MaximumLength));
    }

    [Fact]
    public void A_Detail_That_Only_Names_Its_Field_Does_Not_Widen_The_Node()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1), Child(2, 1, "Variable") with { Detail = "80", MaximumDetailLength = 2 }]);

        structure.Measure([Node(1), Child(2, 1, "Variable") with { Detail = "Variable" }]);

        var variant = structure.Apply([Node(1), Child(2, 1, "Variable") with { Detail = "Variable" }]).Single(n => n.Key == 2);

        Assert.Equal(2, variant.MaximumDetailLength);
    }

    [Fact]
    public void A_Node_Or_Row_Never_Seen_While_Mapping_Is_Left_Out()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Properties = [Property("Page", "1:100")] }]);

        var nodes = structure.Apply([Node(1) with { Properties = [Property("Page", "1:100"), Property("Status", "1")] },
                                     Child(5, 1, "Search")]);

        Assert.Equal((1, "Page"), (nodes.Count, string.Join(",", nodes[0].Properties.Select(p => p.Name))));
    }

    [Fact]
    public void A_Field_That_Leads_To_A_Node_Elsewhere_In_The_Run_Is_Not_Also_An_Empty_Row()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { EmptyFields = ["Key Bindings"] }]);

        structure.Add([Node(1), Child(2, 1, "Key Bindings")]);

        var owner = structure.Apply([Node(1) with { EmptyFields = ["Key Bindings"] }]).Single(n => n.Key == 1);

        Assert.Empty(owner.EmptyFields);
    }

    [Fact]
    public void An_Empty_Row_That_Never_Fills_Is_Turned_Off_Unless_It_Was_Turned_On()
    {
        var shown = new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>
                                           {
                                               ["Owner"] = new HashSet<string> { "Lock Owner" }
                                           },
                                           new Dictionary<string, IReadOnlySet<string>>());

        var nodes = new List<TraceTreeSnapshotNode> { Node(1) with { LayoutClass = "Owner", EmptyFields = ["Lock Owner", "Context"] } };

        var structure = new TraceTreeRunStructure(shown);

        structure.Add(nodes);

        var owner = structure.Apply(nodes).Single();

        Assert.Equal(("Lock Owner", "Context"), (string.Join(",", owner.EmptyFields), string.Join(",", owner.UnusedFields)));
    }

    [Fact]
    public void A_Node_In_A_Field_Keeps_One_Key_When_The_Object_It_Shows_Changes()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1), Child(2, 1, "Query Scan") with { IsEmpty = true }]);

        structure.Add([Node(1), Child(9, 1, "Query Scan") with { Address = 0x9000 }]);

        var nodes = structure.Apply([Node(1), Child(12, 1, "Query Scan") with { Address = 0xC000 }]);

        Assert.Equal((2, 2L, 0xC000UL), (nodes.Count, nodes[1].Key, nodes[1].Address));
    }

    [Fact]
    public void Two_Nodes_In_One_Field_At_The_Same_Position_Keep_Their_Own_Keys()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1), Child(2, 1, "Record Pages") with { Index = 0 }]);

        structure.Add([Node(1), Child(3, 1, "Record Pages") with { Index = 0 }, Child(2, 1, "Record Pages") with { Index = 1 }]);

        var nodes = structure.Apply([Node(1),
                                     Child(3, 1, "Record Pages") with { Index = 0 },
                                     Child(2, 1, "Record Pages") with { Index = 1 }]);

        Assert.Equal("1,2,3", string.Join(",", nodes.Select(n => n.Key).Order()));
    }

    [Fact]
    public void An_Empty_Copy_Of_A_Shared_Node_Its_Owner_Links_To_Is_Left_Out()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1), Node(3), Child(2, 1, "Buffer") with { Address = 0x2000 }, Node(4) with { Parent = 3 }]);

        structure.Add([Node(1),
                       Node(3) with { Links = [2], LinkFields = new Dictionary<long, string> { [2] = "Buffer" } },
                       Child(2, 1, "Buffer") with { Address = 0x2000 },
                       Child(7, 3, "Buffer") with { IsEmpty = true }]);

        var nodes = structure.Apply([Node(1), Node(3)]);

        Assert.Equal(("1,2,3,4", true),
                     (string.Join(",", nodes.Select(n => n.Key).Order()), nodes.Single(n => n.Key == 3).Links.Contains(2)));
    }

    [Fact]
    public void Links_Follow_The_Order_Of_The_Nodes_They_Lead_To_Whichever_Position_Saw_Them_First()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Links = [3] }, Node(2), Node(3)]);

        structure.Add([Node(1) with { Links = [2] }, Node(2), Node(3)]);

        Assert.Equal([2L, 3L], structure.Apply([Node(1)]).Single(n => n.Key == 1).Links);
    }

    [Fact]
    public void A_Filled_Node_Has_Lists_Of_Its_Own_So_Changing_Them_Leaves_The_Next_Position_Alone()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Links = [2], Fills = [2], EmptyFields = ["Page"] }, Node(2)]);

        var filled = structure.Apply([Node(1), Node(2)]).Single(n => n.Key == 1);

        var before = GetLists(filled);

        filled.Links.Add(9);

        filled.Fills.Add(9);

        filled.EmptyFields.Add("Status");

        Assert.Equal(before, GetLists(structure.Apply([Node(1), Node(2)]).Single(n => n.Key == 1)));
    }

    [Fact]
    public void A_Row_Already_At_Its_Longest_Is_Used_As_It_Is()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Properties = [Property("Page", "1:100")], Cells = [Property("Type", "int")] }]);

        var (page, type) = (Property("Page", "1:200") with { MaximumLength = 5 }, Property("Type", "bit") with { MaximumLength = 3 });

        var node = structure.Apply([Node(1) with { Properties = [page], Cells = [type] }]).Single();

        Assert.Equal((true, true), (ReferenceEquals(page, node.Properties.Single()), ReferenceEquals(type, node.Cells.Single())));
    }

    [Fact]
    public void A_Fill_The_Run_Makes_Elsewhere_Is_Idle_At_A_Position_Without_It()
    {
        var structure = new TraceTreeRunStructure(TraceTreeFields.Default);

        structure.Add([Node(1) with { Fills = [2, 3, 4] }, Node(2), Node(3), Node(4)]);

        var node = structure.Apply([Node(1) with { Fills = [3], IdleFills = [4] }, Node(2), Node(3), Node(4)]).Single(n => n.Key == 1);

        Assert.Equal([4L, 2L], node.IdleFills);
    }

    [Fact]
    public void Nodes_With_No_Links_Share_Their_Empty_Maps()
    {
        var (first, second) = (Node(1), Node(2));

        Assert.Equal((true, true, true),
                     (ReferenceEquals(first.LinkFields, second.LinkFields),
                      ReferenceEquals(first.FillLabels, second.FillLabels),
                      ReferenceEquals(first.LinkValues, second.LinkValues)));
    }

    private static string GetLists(TraceTreeSnapshotNode node)
        => $"{string.Join(",", node.Links)}|{string.Join(",", node.Fills)}|{string.Join(",", node.EmptyFields)}";

    private static TraceTreeProperty Property(string name, string value) => new(name, value);

    private static TraceTreeSnapshotNode Node(long key)
        => new(key, TraceTreeSnapshotNode.NoParent, TraceTreeNodeType.LinkedObject, $"Node {key}", 0x1000, default);

    private static TraceTreeSnapshotNode Child(long key, long parent, string field)
        => new TraceTreeSnapshotNode(key, parent, TraceTreeNodeType.LinkedObject, $"Node {key}", 0, default) { Field = field };
}
