using CommunityToolkit.Mvvm.ComponentModel;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

public sealed partial class SnapshotTreeRuleOption(string name, Action<SnapshotTreeRuleOption> changed) : ObservableObject
{
    [ObservableProperty]
    private bool _isChecked;

    [ObservableProperty]
    private string _source = string.Empty;

    public string Name { get; } = name;

    private Action<SnapshotTreeRuleOption> Changed { get; } = changed;

    private bool IsUpdating { get; set; }

    internal void Set(bool isChecked, string source)
    {
        IsUpdating = true;

        IsChecked = isChecked;

        Source = source;

        IsUpdating = false;
    }

    partial void OnIsCheckedChanged(bool value)
    {
        if (!IsUpdating)
        {
            Changed(this);
        }
    }
}
