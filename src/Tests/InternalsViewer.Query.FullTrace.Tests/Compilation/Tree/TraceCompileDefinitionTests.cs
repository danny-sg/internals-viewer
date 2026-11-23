using InternalsViewer.Query.FullTrace.Compilation.Tree;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree;

[Trait("Category", "Unit")]
public class TraceCompileDefinitionTests
{
    [Theory]
    [InlineData("Execution Setup", true)]
    [InlineData("Plan Objects", false)]
    [InlineData(null, false)]
    public void A_Prefetch_Leaves_Its_Storage_Reference_Out_Only_At_Execution_Setup(string? stage, bool expected)
        => Assert.Equal(expected, TraceCompileDefinition.Default.IsSkipped(stage, ["CValRefPrefetch"], "Storage Reference"));

    [Fact]
    public void A_Prefetch_Takes_Its_Name_From_Its_Storage_Reference()
        => Assert.Equal("Storage Reference", TraceCompileDefinition.Default.GetNameSource(["CValRefPrefetch"]));
}
