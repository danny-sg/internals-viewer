using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeSessionFieldsTests
{
    private const string Scan = "Scan";

    [Fact]
    public void A_Session_Field_Overrides_The_Saved_Choice_And_Leaves_The_Saved_Setting_Alone()
    {
        var saved = Saved(shown: ["Keys"], hidden: ["Rowset"]);

        var fields = new SnapshotTreeSessionFields();

        fields.SetField(Scan, "Rowset", true);

        fields.SetField(Scan, "Keys", false);

        var merged = fields.GetSetting(saved, Scan)!;

        Assert.Equal(["Rowset"], merged.Shown);
        Assert.Equal(["Keys"], merged.Hidden);
        Assert.Equal(["Keys"], saved[Scan].Shown);
        Assert.Equal(["Rowset"], saved[Scan].Hidden);
    }

    [Fact]
    public void The_Last_Session_Choice_For_A_Field_Wins()
    {
        var fields = new SnapshotTreeSessionFields();

        fields.SetField(Scan, "Keys", true);

        fields.SetField(Scan, "Keys", false);

        var merged = fields.GetSetting([], Scan)!;

        Assert.Empty(merged.Shown);
        Assert.Equal(["Keys"], merged.Hidden);
    }

    [Fact]
    public void Removing_A_Session_Field_Says_Which_Way_It_Was_Set_And_Puts_Back_The_Saved_Choice()
    {
        var saved = Saved(shown: ["Keys"]);

        var fields = new SnapshotTreeSessionFields();

        fields.SetField(Scan, "Keys", false);

        Assert.False(fields.RemoveField(Scan, "Keys"));
        Assert.Null(fields.RemoveField(Scan, "Keys"));
        Assert.Same(saved[Scan], fields.GetSetting(saved, Scan));
    }

    [Fact]
    public void Settings_Merge_Every_Object_The_Session_Changed_Into_A_Copy()
    {
        var saved = Saved(shown: ["Keys"]);

        var fields = new SnapshotTreeSessionFields();

        fields.SetField("Hash", "Build", true);

        var merged = fields.GetSettings(saved);

        Assert.Equal(["Keys"], merged[Scan].Shown);
        Assert.Equal(["Build"], merged["Hash"].Shown);
        Assert.False(saved.ContainsKey("Hash"));
    }

    [Fact]
    public void A_Session_Current_Call_Overrides_The_Saved_One_Until_It_Is_Removed()
    {
        Dictionary<string, bool> saved = new() { [Scan] = true };

        var fields = new SnapshotTreeSessionFields();

        fields.SetCurrentCall(Scan, false);

        Assert.False(fields.GetCurrentCalls(saved)[Scan]);
        Assert.True(saved[Scan]);

        Assert.True(fields.Remove([Scan]));
        Assert.True(fields.GetCurrentCalls(saved)[Scan]);
        Assert.False(fields.Remove([Scan]));
    }

    [Fact]
    public void Clearing_Drops_Every_Session_Change()
    {
        var saved = Saved(shown: ["Keys"]);

        var fields = new SnapshotTreeSessionFields();

        fields.SetField(Scan, "Keys", false);

        fields.SetCurrentCall(Scan, true);

        fields.Clear();

        Assert.Same(saved, fields.GetSettings(saved));
        Assert.Empty(fields.GetCurrentCalls([]));
    }

    private static Dictionary<string, SnapshotTreeFieldSetting> Saved(List<string>? shown = null, List<string>? hidden = null)
        => new() { [Scan] = new SnapshotTreeFieldSetting { Shown = shown ?? [], Hidden = hidden ?? [] } };
}
