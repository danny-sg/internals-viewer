using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree.Definitions;

[Trait("Category", "Unit")]
public class TraceCompileFieldsTests
{
    private const string ClassName = "SEBindings";

    private const string StartKey = "KeyRangeObject > Start Key";

    private const string EndKey = "KeyRangeObject > End Key";

    private const string Field = "Column Count";

    [Fact]
    public void A_Field_Turned_On_For_One_Object_Is_Off_For_Other_Objects_Of_Its_Class()
    {
        var fields = new TraceCompileFields(None(), None(), Choose(StartKey, Field), None());

        Assert.Equal((true, false, Field, string.Empty),
                     (fields.IsShown(StartKey, ClassName, Field),
                      fields.IsShown(EndKey, ClassName, Field),
                      string.Join(",", fields.GetShown(StartKey, ClassName)),
                      string.Join(",", fields.GetShown(EndKey, ClassName))));
    }

    [Fact]
    public void A_Field_Turned_Off_For_One_Object_Stays_On_For_The_Rest_Of_Its_Class()
    {
        var fields = new TraceCompileFields(Choose(ClassName, Field), None(), None(), Choose(StartKey, Field));

        Assert.Equal((false, true, true, string.Empty, Field),
                     (fields.IsShown(StartKey, ClassName, Field),
                      fields.IsHidden(StartKey, ClassName, Field),
                      fields.IsShown(EndKey, ClassName, Field),
                      string.Join(",", fields.GetShown(StartKey, ClassName)),
                      string.Join(",", fields.GetShown(EndKey, ClassName))));
    }

    [Fact]
    public void A_Field_Turned_On_For_A_Top_Level_Object_Stays_Off_For_Objects_Of_Its_Class_Inside_Others()
    {
        var fields = new TraceCompileFields(None(), None(), Choose(ClassName, Field), None());

        Assert.Equal((true, false), (fields.IsShown(ClassName, ClassName, Field), fields.IsShown(StartKey, ClassName, Field)));
    }

    private static Dictionary<string, IReadOnlySet<string>> None() => [];

    private static Dictionary<string, IReadOnlySet<string>> Choose(string key, string field)
        => new() { [key] = new HashSet<string> { field } };
}
