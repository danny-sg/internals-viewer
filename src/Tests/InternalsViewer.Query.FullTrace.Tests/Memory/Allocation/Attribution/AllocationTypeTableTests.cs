using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Allocation.Attribution;

[Trait("Category", "Unit")]
public sealed class AllocationTypeTableTests : IDisposable
{
    private const string Function = "CLexer::LGetAlphaToken";

    private string Folder { get; } = Path.Combine(Path.GetTempPath(), $"AllocationTypeTableTests-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(Folder, AllocationTypeTable.FileName);

    public void Dispose()
    {
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, true);
        }
    }

    [Fact]
    public void A_File_Maps_Each_Function_To_The_Type_It_Creates()
    {
        var table = AllocationTypeTable.Read(new StringReader($"Function|Type\n{Function}|AlphaToken\n"));

        Assert.Equal(("AlphaToken", (string?)null), (table.Get(Function), table.Get("CLexer::LGetToken")));
    }

    [Fact]
    public void A_Saved_Type_Is_Written_In_The_Same_Format()
    {
        Empty().Save(FilePath, Function, "AlphaToken");

        Assert.Equal(["Version|All", "Function|Type", $"{Function}|AlphaToken"], File.ReadAllLines(FilePath));
    }

    [Fact]
    public void A_Saved_Type_Takes_Precedence_Over_The_Built_In_One()
    {
        var table = AllocationTypeTable.Create(new Dictionary<string, string> { [Function] = "Token" });

        table.Save(FilePath, Function, "AlphaToken");

        Assert.Equal("AlphaToken", table.Get(Function));
    }

    [Fact]
    public void Saving_The_Same_Function_Again_Replaces_Its_Line()
    {
        var table = Empty();

        table.Save(FilePath, Function, "AlphaToken");

        table.Save(FilePath, Function, "WordToken");

        Assert.Equal(["Version|All", "Function|Type", $"{Function}|WordToken"], File.ReadAllLines(FilePath));
    }

    [Fact]
    public void Saving_An_Empty_Type_Removes_The_Mapping()
    {
        var table = AllocationTypeTable.Create(new Dictionary<string, string> { [Function] = "Token" });

        table.Save(FilePath, Function, "AlphaToken");

        table.Save(FilePath, Function, string.Empty);

        Assert.Equal(("Token", 2), (table.Get(Function), File.ReadAllLines(FilePath).Length));
    }

    [Fact]
    public void Loading_Reads_The_Saved_Types_Back()
    {
        Empty().Save(FilePath, Function, "AlphaToken");

        var table = Empty();

        var errors = table.Load(FilePath);

        Assert.Equal((0, "AlphaToken"), (errors.Count, table.Get(Function)));
    }

    [Fact]
    public void A_Broken_Line_Is_Reported_And_The_Rest_Still_Load()
    {
        Directory.CreateDirectory(Folder);

        File.WriteAllLines(FilePath, ["Function|Type", "CLexer::Broken", $"{Function}|AlphaToken"]);

        var table = Empty();

        var errors = table.Load(FilePath);

        Assert.Equal((1, "AlphaToken"), (errors.Count, table.Get(Function)));
    }

    [Fact]
    public void A_Function_Type_Takes_Precedence_Over_The_Derived_Name()
    {
        var table = AllocationTypeTable.Create(new Dictionary<string, string> { [Function] = "AlphaToken" });

        var names = new AllocationNameMap(_ => FrameFunction.Parse("sqllang", Function), new() { [Function] = "Token" }, table);

        Assert.Equal("AlphaToken", names.GetName(0));
    }

    [Fact]
    public void Without_A_Function_Type_The_Derived_Name_Is_Used()
    {
        var names = new AllocationNameMap(_ => FrameFunction.Parse("sqllang", Function), new() { [Function] = "Token" }, Empty());

        Assert.Equal("Token", names.GetName(0));
    }

    private static AllocationTypeTable Empty() => AllocationTypeTable.Create([]);
}
