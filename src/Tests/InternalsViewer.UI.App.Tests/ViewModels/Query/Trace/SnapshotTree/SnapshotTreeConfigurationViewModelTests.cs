using System.IO;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

[CollectionDefinition(CollectionName, DisableParallelization = true)]
public sealed class SnapshotTreeConfigurationCollection
{
    public const string CollectionName = "Local Tree Definition";
}

[Collection(SnapshotTreeConfigurationCollection.CollectionName)]
public sealed class SnapshotTreeConfigurationViewModelTests : IDisposable
{
    private const string VersionLine = "Version|All";

    private const string Field = "m_child";

    private const string ParentClass = "ConfigurationTestParent";

    private const string BaseClass = "ConfigurationTestBase";

    private const string ChildClass = "ConfigurationTestChild";

    public SnapshotTreeConfigurationViewModelTests()
    {
        Directory.CreateDirectory(Folder);

        Store = new TreeDefinitionStore(Folder);

        Store.Load();

        ViewModel = new SnapshotTreeConfigurationViewModel(Store, null);
    }

    private string Folder { get; } = Path.Combine(Path.GetTempPath(), $"iv-configuration-{Guid.NewGuid():N}");

    private TreeDefinitionStore Store { get; }

    private SnapshotTreeConfigurationViewModel ViewModel { get; }

    private static SnapshotTreeConfigurationTarget Target { get; } = new("Child", Field, [ParentClass, BaseClass], [ChildClass, BaseClass]);

    public void Dispose()
    {
        ViewModel.Dispose();

        LocalTreeFile.Load(Path.Combine(Folder, "None"));

        Directory.Delete(Folder, true);
    }

    [Fact]
    public void Without_Field_Lines_The_Field_Holder_Is_The_Parent_Class()
    {
        ViewModel.Select(Target);

        Assert.Equal((ParentClass, ChildClass), (ViewModel.SelectedFieldClass, ViewModel.SelectedNodeClass));
    }

    [Fact]
    public void Checking_A_Field_Option_Saves_A_Field_Line_For_The_Selected_Class()
    {
        ViewModel.Select(Target);

        GetFieldOption("Container").IsChecked = true;

        Assert.Contains($"Field|{ParentClass}|{Field}|Container", File.ReadAllLines(Store.FilePath));
        Assert.Equal(("Container", "Local"), (ViewModel.FieldRulesText, ViewModel.FieldSource));
    }

    [Fact]
    public void The_Field_Holder_Is_The_Class_That_Has_A_Line()
    {
        Save($"Field|{BaseClass}|{Field}|Own");

        ViewModel.Select(Target);

        Assert.Equal(BaseClass, ViewModel.SelectedFieldClass);
    }

    [Fact]
    public void An_Option_Of_Another_Class_Names_That_Class()
    {
        Save($"Field|{BaseClass}|{Field}|Own,Container");

        ViewModel.Select(Target);

        ViewModel.SelectedFieldClass = ParentClass;

        Assert.Equal((true, BaseClass), (GetFieldOption("Container").IsChecked, GetFieldOption("Container").Source));
    }

    [Fact]
    public void Unchecking_An_Option_Takes_It_From_The_Class_That_Holds_It()
    {
        Save($"Field|{BaseClass}|{Field}|Own,Container");

        ViewModel.Select(Target);

        ViewModel.SelectedFieldClass = ParentClass;

        GetFieldOption("Container").IsChecked = false;

        Assert.Equal([VersionLine, $"Field|{BaseClass}|{Field}|Own"], Store.Lines);
    }

    [Fact]
    public void Choosing_A_Position_Adds_It_And_Default_Takes_It_Away()
    {
        ViewModel.Select(Target);

        ViewModel.SelectedPosition = "Left";

        var placed = string.Join(',', Store.Lines);

        ViewModel.SelectedPosition = SnapshotTreeConfigurationViewModel.DefaultPosition;

        Assert.Equal(($"{VersionLine},Field|{ParentClass}|{Field}|Position:Left", VersionLine), (placed, string.Join(',', Store.Lines)));
    }

    [Fact]
    public void Choosing_A_Display_Type_Replaces_The_One_On_The_Line_And_Default_Takes_It_Away()
    {
        Save($"Field|{ParentClass}|{Field}|Own,Embed");

        ViewModel.Select(Target);

        ViewModel.SelectedDisplayType = "Table";

        var table = string.Join(',', Store.Lines);

        ViewModel.SelectedDisplayType = SnapshotTreeConfigurationViewModel.DefaultPosition;

        Assert.Equal(($"{VersionLine},Field|{ParentClass}|{Field}|Own,Table", $"{VersionLine},Field|{ParentClass}|{Field}|Own"),
                     (table, string.Join(',', Store.Lines)));
    }

    [Fact]
    public void A_Value_Line_Reads_As_The_Value_Display_Type()
    {
        Save($"Field|{ParentClass}|{Field}|Value:Name");

        ViewModel.Select(Target);

        Assert.Equal("Value", ViewModel.SelectedDisplayType);
    }

    [Fact]
    public void Display_Types_The_Field_Cannot_Take_Are_Disabled_And_Default_Names_The_One_Drawn()
    {
        ViewModel.Select(Target with
        {
            DisplayType = TraceTreeFieldDisplayType.Embed,
            DisplayTypes = [TraceTreeFieldDisplayType.Reference, TraceTreeFieldDisplayType.Embed, TraceTreeFieldDisplayType.Value]
        });

        Assert.Equal("Default:True:Embed,Reference:True:,Embed:True:,Table:False:,Value:True:",
                     string.Join(',', ViewModel.DisplayTypes.Select(d => $"{d.Name}:{d.IsEnabled}:{d.Detail}")));
    }

    [Theory]
    [InlineData(TraceTreeFieldDisplayType.Reference, "Default", true)]
    [InlineData(TraceTreeFieldDisplayType.Embed, "Default", false)]
    [InlineData(TraceTreeFieldDisplayType.Embed, "Reference", true)]
    [InlineData(TraceTreeFieldDisplayType.Reference, "Table", false)]
    public void Direction_Is_Only_Offered_For_A_Reference(TraceTreeFieldDisplayType drawn, string selected, bool isEnabled)
    {
        ViewModel.Select(Target with { DisplayType = drawn });

        ViewModel.SelectedDisplayType = selected;

        Assert.Equal(isEnabled, ViewModel.IsDirectionEnabled);
    }

    [Fact]
    public void Choosing_A_Direction_Replaces_The_One_On_The_Line()
    {
        Save($"Field|{ParentClass}|{Field}|Own,Right");

        ViewModel.Select(Target);

        ViewModel.SelectedDirection = "Left";

        Assert.Equal([VersionLine, $"Field|{ParentClass}|{Field}|Own,Left"], Store.Lines);
    }

    [Fact]
    public void Choosing_An_Ordinal_Replaces_The_One_On_The_Line_And_Reads_Back()
    {
        Save($"Field|{ParentClass}|{Field}|Own,Ordinal:3");

        ViewModel.Select(Target);

        var read = ViewModel.SelectedOrdinal;

        ViewModel.SelectedOrdinal = "1";

        Assert.Equal(("3", $"{VersionLine},Field|{ParentClass}|{Field}|Own,Ordinal:1"), (read, string.Join(',', Store.Lines)));
    }

    [Fact]
    public void Checking_A_Class_Rule_Saves_It_And_Unchecking_Takes_The_Line_Away()
    {
        ViewModel.Select(Target);

        GetClassOption("Shared").IsChecked = true;

        var shared = string.Join(',', Store.Lines);

        GetClassOption("Shared").IsChecked = false;

        Assert.Equal(($"{VersionLine},Shared|{ChildClass}", VersionLine), (shared, string.Join(',', Store.Lines)));
    }

    [Fact]
    public void Unchecking_A_Class_Rule_Of_A_Base_Class_Takes_It_From_The_Base_Class()
    {
        Save($"Detach|{BaseClass}");

        ViewModel.Select(Target);

        var source = GetClassOption("Detach").Source;

        GetClassOption("Detach").IsChecked = false;

        Assert.Equal((BaseClass, VersionLine), (source, string.Join(',', Store.Lines)));
    }

    [Fact]
    public void Rules_The_Definition_Refuses_Are_Not_Saved()
    {
        Save($"Field|{ParentClass}|{Field}|Own");

        ViewModel.Select(Target);

        ViewModel.FieldRulesText = "Own, Not A Rule";

        ViewModel.ApplyFieldRulesCommand.Execute(null);

        Assert.Equal([VersionLine, $"Field|{ParentClass}|{Field}|Own"], File.ReadAllLines(Store.FilePath));
        Assert.True(ViewModel.HasError);
        Assert.Equal("Own", ViewModel.FieldRulesText);
    }

    [Fact]
    public void Applied_Rules_Replace_The_Field_Line()
    {
        ViewModel.Select(Target);

        ViewModel.FieldRulesText = "Own, Bottom Right";

        ViewModel.ApplyFieldRulesCommand.Execute(null);

        Assert.Equal([VersionLine, $"Field|{ParentClass}|{Field}|Own,Bottom Right"], Store.Lines);
    }

    [Fact]
    public void The_Local_Lines_Leave_Out_The_Version_Line()
    {
        Save($"Shared|{ChildClass}", $"Detach|{BaseClass}");

        Assert.Equal([$"Shared|{ChildClass}", $"Detach|{BaseClass}"], ViewModel.LocalLines);
    }

    [Fact]
    public void Removing_A_Line_Keeps_The_Others()
    {
        Save($"Shared|{ChildClass}", $"Detach|{BaseClass}");

        ViewModel.RemoveLineCommand.Execute($"Shared|{ChildClass}");

        Assert.Equal([$"Detach|{BaseClass}"], ViewModel.LocalLines);
    }

    [Fact]
    public void Clearing_Leaves_Only_The_Version_Line()
    {
        Save($"Shared|{ChildClass}", $"Detach|{BaseClass}");

        ViewModel.ClearCommand.Execute(null);

        Assert.Equal([VersionLine], File.ReadAllLines(Store.FilePath));
        Assert.Empty(ViewModel.LocalLines);
    }

    [Fact]
    public void Selecting_The_Same_Target_Again_Changes_Nothing()
    {
        ViewModel.Select(Target);

        var changes = new List<string?>();

        ViewModel.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        ViewModel.Select(Target with { FieldClasses = [ParentClass, BaseClass], NodeClasses = [ChildClass, BaseClass] });

        Assert.Empty(changes);
    }

    [Fact]
    public void A_Change_Asks_The_Tree_To_Redraw()
    {
        var count = 0;

        ViewModel.DefinitionChanged += (_, _) => count++;

        ViewModel.Select(Target);

        GetClassOption("Shared").IsChecked = true;

        Assert.Equal(1, count);
    }

    [Fact]
    public void Without_Settings_The_Panel_Shows_When_It_Is_Open()
    {
        var hidden = ViewModel.IsVisible;

        ViewModel.IsOpen = true;

        Assert.Equal((true, false, true), (ViewModel.IsAvailable, hidden, ViewModel.IsVisible));
    }

    private SnapshotTreeRuleOption GetFieldOption(string name) => ViewModel.FieldOptions.Single(o => o.Name == name);

    private SnapshotTreeRuleOption GetClassOption(string name) => ViewModel.ClassOptions.Single(o => o.Name == name);

    private void Save(params string[] lines) => Assert.True(Store.Change(_ => [VersionLine, .. lines]));
}
