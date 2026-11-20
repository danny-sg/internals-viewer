using InternalsViewer.Query.FullTrace.Compilation;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation;

[Trait("Category", "Unit")]
public class TraceCompilationDefinitionTests
{
    [Fact]
    public void A_Tree_Point_Is_Read_At_The_Call_Or_At_Its_Return()
    {
        var text = "Version|All\n# Trees\nTree|A|C::F|1|Call\nTree|B|C::F|2|Return\n";

        var definition = TraceCompilationDefinition.Read(new StringReader(text));

        Assert.Equal([("A", 1, false), ("B", 2, true)], definition.Trees.Select(t => (t.Name, t.Slot, t.IsReturn)));
    }

    [Theory]
    [InlineData("Tree|A|C::F|1|Later")]
    [InlineData("Token Offset|C::F|one|2")]
    [InlineData("Unknown|C::F")]
    public void A_Line_It_Cannot_Read_Is_Refused(string line)
        => Assert.Throws<InvalidDataException>(() => TraceCompilationDefinition.Read(new StringReader($"Version|All\n{line}\n")));

    [Fact]
    public void The_Built_In_Definition_Reads_Every_Tree_Point()
        => Assert.Equal(["Parse Tree", "Bound Tree", "Optimizer Input", "Optimizer Output"],
                        TraceCompilationDefinition.Default.Trees.Select(t => t.Name));
}
