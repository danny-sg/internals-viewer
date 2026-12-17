using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.Services.Query.Trace;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

public sealed partial class SnapshotTreeConfigurationViewModel : ObservableObject, IDisposable
{
    public const string DefaultPosition = "Default";

    private const string RuleSeparator = ", ";

    private const string LocalSource = "Local";

    private const int MaximumOrdinal = 9;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible))]
    private bool _isOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTarget))]
    [NotifyPropertyChangedFor(nameof(HasField))]
    [NotifyPropertyChangedFor(nameof(HasNodeClasses))]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(FieldName))]
    [NotifyPropertyChangedFor(nameof(FieldClasses))]
    [NotifyPropertyChangedFor(nameof(NodeClasses))]
    [NotifyPropertyChangedFor(nameof(PlacementText))]
    [NotifyPropertyChangedFor(nameof(DisplayTypes))]
    [NotifyPropertyChangedFor(nameof(IsDirectionEnabled))]
    private SnapshotTreeConfigurationTarget? _target;

    [ObservableProperty]
    private string? _selectedFieldClass;

    [ObservableProperty]
    private string _selectedPosition = DefaultPosition;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirectionEnabled))]
    private string _selectedDisplayType = DefaultPosition;

    [ObservableProperty]
    private string _selectedDirection = DefaultPosition;

    [ObservableProperty]
    private string _selectedOrdinal = DefaultPosition;

    [ObservableProperty]
    private string _fieldRulesText = string.Empty;

    [ObservableProperty]
    private string _fieldSource = string.Empty;

    [ObservableProperty]
    private string? _selectedNodeClass;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    public SnapshotTreeConfigurationViewModel(TreeDefinitionStore store, SettingsViewModel? settings)
    {
        Store = store;

        Settings = settings;

        FieldOptions = [.. TraceTreeRuleTable.FieldOptions.Select(o => new SnapshotTreeRuleOption(o, OnFieldOptionChanged))];

        ClassOptions = [.. TraceTreeRuleTable.ClassRules.Select(r => new SnapshotTreeRuleOption(r, OnClassOptionChanged))];

        Store.Changed += OnStoreChanged;

        if (Settings is not null)
        {
            Settings.PropertyChanged += OnSettingsChanged;
        }

        RefreshLines();
    }

    public event EventHandler? DefinitionChanged;

    public bool IsAvailable => Settings?.IsDeveloperOptionsEnabled ?? true;

    public bool IsVisible => IsOpen && IsAvailable;

    public bool HasTarget => Target is not null;

    public bool HasField => Target is { Field: not null, FieldClasses.Count: > 0 };

    public bool HasNodeClasses => Target is { NodeClasses.Count: > 0 };

    public bool HasError => Error is not null;

    public string Title => Target?.Title ?? string.Empty;

    public string FieldName => Target?.Field ?? string.Empty;

    public List<string> FieldClasses => Target?.FieldClasses ?? [];

    public List<string> NodeClasses => Target?.NodeClasses ?? [];

    public string PlacementText => Target is { } target ? string.Join(RuleSeparator, target.Placement) : string.Empty;

    public List<string> Positions { get; } = [DefaultPosition, .. TraceTreeRuleTable.Positions.Select(p => $"{p}")];

    public List<SnapshotTreeRuleChoice> DisplayTypes
        =>
        [
            new(DefaultPosition, true, Target?.DisplayType is { } displayType ? $"{displayType}" : string.Empty),
            .. Enum.GetValues<TraceTreeFieldDisplayType>().Select(t => new SnapshotTreeRuleChoice($"{t}", Target?.DisplayTypes.Contains(t) == true))
        ];

    public List<string> Directions { get; } = [DefaultPosition, .. Enum.GetValues<TraceTreeFieldDirection>().Select(d => $"{d}")];

    public List<string> Ordinals { get; } = [DefaultPosition, .. Enumerable.Range(1, MaximumOrdinal).Select(o => $"{o}")];

    public bool IsDirectionEnabled
        => (Enum.TryParse<TraceTreeFieldDisplayType>(SelectedDisplayType, out var displayType) ? displayType : Target?.DisplayType)
           == TraceTreeFieldDisplayType.Reference;

    public List<SnapshotTreeRuleOption> FieldOptions { get; }

    public List<SnapshotTreeRuleOption> ClassOptions { get; }

    public ObservableCollection<string> LocalLines { get; } = [];

    public string FilePath => Store.GetPhysicalPath();

    private TreeDefinitionStore Store { get; }

    private SettingsViewModel? Settings { get; }

    private TraceTreeRuleTable Rules => Store.Rules;

    private bool IsUpdating { get; set; }

    public void Select(SnapshotTreeConfigurationTarget? target)
    {
        var (previous, previousField, previousNode) = (Target, SelectedFieldClass, SelectedNodeClass);

        if (previous is not null && target is not null && IsSame(previous, target))
        {
            return;
        }

        IsUpdating = true;

        Target = target;

        var isSameField = previous is not null
                          && target is not null
                          && previous.Field == target.Field
                          && previous.FieldClasses.SequenceEqual(target.FieldClasses);

        var isSameNode = previous is not null && target is not null && previous.NodeClasses.SequenceEqual(target.NodeClasses);

        SelectedFieldClass = isSameField ? previousField : GetFieldHolder(target);

        SelectedNodeClass = isSameNode ? previousNode : target?.NodeClasses.FirstOrDefault();

        IsUpdating = false;

        RefreshRules();
    }

    [RelayCommand]
    public void Clear() => Store.Clear();

    public void Dispose()
    {
        Store.Changed -= OnStoreChanged;

        if (Settings is not null)
        {
            Settings.PropertyChanged -= OnSettingsChanged;
        }
    }

    internal static List<string> RemoveRule(TraceTreeRuleTable table,
                                            List<string> classNames,
                                            string field,
                                            Func<string, bool> isRemoved)
    {
        var current = table;

        foreach (var className in classNames)
        {
            if (current.GetFieldRules(className, field) is { } rules && rules.Exists(r => isRemoved(r)))
            {
                current = current.With(current.SetFieldRules(className, field, [.. rules.Where(r => !isRemoved(r))]));
            }
        }

        return current.LocalLines;
    }

    internal static List<string> ClearClassRule(TraceTreeRuleTable table, List<string> classNames, string rule)
    {
        var current = table;

        foreach (var className in classNames.Where(c => table.HasClassRule(rule, c)))
        {
            current = current.With(current.SetClassRule(rule, className, false));
        }

        return current.LocalLines;
    }

    internal static List<string> SetRule<T>(List<string> rules, Func<string, T?> read, string? rule) where T : struct
        => [.. rules.Where(r => read(r) is null), .. rule is null ? [] : new[] { rule }];

    internal static List<string> SetPosition(List<string> rules, TraceTreeNodePosition? position)
    {
        var kept = rules.Where(r => TraceTreeRuleTable.GetPosition(r) is null).ToList();

        if (position is { } side)
        {
            kept.Add(TraceTreeRuleTable.GetPositionRule(side));
        }

        return kept;
    }

    [RelayCommand]
    private void ApplyFieldRules()
    {
        if (GetField() is var (className, field))
        {
            Change(t => t.SetFieldRules(className, field, TraceTreeRuleTable.ReadRules(FieldRulesText)));
        }
    }

    [RelayCommand]
    private void RemoveLine(string line) => Store.RemoveLine(line);

    [RelayCommand]
    private void Reload() => Store.Load();

    partial void OnSelectedFieldClassChanged(string? value)
    {
        if (IsUpdating)
        {
            return;
        }

        if (value is null && GetFieldHolder(Target) is { } holder)
        {
            SelectedFieldClass = holder;

            return;
        }

        RefreshRules();
    }

    partial void OnSelectedNodeClassChanged(string? value)
    {
        if (IsUpdating)
        {
            return;
        }

        if (value is null && Target is { NodeClasses: [var first, ..] })
        {
            SelectedNodeClass = first;

            return;
        }

        RefreshRules();
    }

    partial void OnSelectedPositionChanged(string value)
    {
        if (IsUpdating || GetField() is not var (className, field))
        {
            return;
        }

        TraceTreeNodePosition? position = Enum.TryParse<TraceTreeNodePosition>(value, out var side) ? side : null;

        Change(t => t.SetFieldRules(className, field, SetPosition(t.GetFieldRules(className, field) ?? [], position)));
    }

    partial void OnSelectedDisplayTypeChanged(string value)
    {
        if (IsUpdating || GetField() is not var (className, field))
        {
            return;
        }

        var rule = Enum.TryParse<TraceTreeFieldDisplayType>(value, out var displayType) ? $"{displayType}" : null;

        Change(t => t.SetFieldRules(className, field, SetRule(t.GetFieldRules(className, field) ?? [], TraceTreeRuleTable.GetDisplayType, rule)));
    }

    partial void OnSelectedDirectionChanged(string value)
    {
        if (IsUpdating || GetField() is not var (className, field))
        {
            return;
        }

        var rule = Enum.TryParse<TraceTreeFieldDirection>(value, out var direction) ? $"{direction}" : null;

        Change(t => t.SetFieldRules(className, field, SetRule(t.GetFieldRules(className, field) ?? [], TraceTreeRuleTable.GetDirection, rule)));
    }

    partial void OnSelectedOrdinalChanged(string value)
    {
        if (IsUpdating || GetField() is not var (className, field))
        {
            return;
        }

        var rule = int.TryParse(value, out var ordinal) ? TraceTreeRuleTable.GetOrdinalRule(ordinal) : null;

        Change(t => t.SetFieldRules(className, field, SetRule(t.GetFieldRules(className, field) ?? [], TraceTreeRuleTable.GetOrdinal, rule)));
    }

    private static bool IsSame(SnapshotTreeConfigurationTarget previous, SnapshotTreeConfigurationTarget target)
        => previous.Title == target.Title
           && previous.Field == target.Field
           && previous.FieldClasses.SequenceEqual(target.FieldClasses)
           && previous.NodeClasses.SequenceEqual(target.NodeClasses)
           && previous.Placement.SequenceEqual(target.Placement);

    private string? GetFieldHolder(SnapshotTreeConfigurationTarget? target)
        => target is { Field: { } field, FieldClasses: var classes }
            ? classes.Find(c => Rules.GetFieldRules(c, field) is not null) ?? classes.FirstOrDefault()
            : null;

    private (string ClassName, string Field)? GetField()
        => Target is { Field: { } field } && SelectedFieldClass is { } className ? (className, field) : null;

    private void OnFieldOptionChanged(SnapshotTreeRuleOption option)
    {
        if (GetField() is not var (className, field))
        {
            return;
        }

        if (option.IsChecked)
        {
            Change(t => t.SetFieldRules(className, field, [.. t.GetFieldRules(className, field) ?? [], option.Name]));
        }
        else
        {
            Change(t => RemoveRule(t, FieldClasses, field, r => r == option.Name));
        }
    }

    private void OnClassOptionChanged(SnapshotTreeRuleOption option)
    {
        if (SelectedNodeClass is not { } className)
        {
            return;
        }

        if (option.IsChecked)
        {
            Change(t => t.SetClassRule(option.Name, className, true));
        }
        else
        {
            Change(t => ClearClassRule(t, NodeClasses, option.Name));
        }
    }

    private void Change(Func<TraceTreeRuleTable, List<string>> change)
    {
        if (!Store.Change(change))
        {
            RefreshRules();
        }
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        RefreshLines();

        RefreshRules();

        DefinitionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsViewModel.IsDeveloperOptionsEnabled))
        {
            return;
        }

        OnPropertyChanged(nameof(IsAvailable));

        OnPropertyChanged(nameof(IsVisible));
    }

    private void RefreshLines()
    {
        LocalLines.Clear();

        foreach (var line in Store.Lines.Where(LocalTreeFile.IsRule))
        {
            LocalLines.Add(line);
        }

        Error = Store.ChangeError ?? Store.Error;

        OnPropertyChanged(nameof(FilePath));
    }

    private void RefreshRules()
    {
        IsUpdating = true;

        RefreshField();

        RefreshClass();

        IsUpdating = false;
    }

    private void RefreshField()
    {
        if (GetField() is not var (className, field))
        {
            foreach (var option in FieldOptions)
            {
                option.Set(false, string.Empty);
            }

            SelectedPosition = DefaultPosition;

            SelectedDisplayType = DefaultPosition;

            SelectedDirection = DefaultPosition;

            SelectedOrdinal = DefaultPosition;

            FieldRulesText = string.Empty;

            FieldSource = string.Empty;

            return;
        }

        var rules = Rules.GetFieldRules(className, field) ?? [];

        foreach (var option in FieldOptions)
        {
            var holder = FieldClasses.Find(c => Rules.GetFieldRules(c, field)?.Contains(option.Name) == true);

            option.Set(holder is not null, holder is not null && holder != className ? holder : string.Empty);
        }

        var position = rules.Select(TraceTreeRuleTable.GetPosition).FirstOrDefault(p => p is not null);

        SelectedPosition = position is { } side ? $"{side}" : DefaultPosition;

        SelectedDisplayType = rules.Select(TraceTreeRuleTable.GetDisplayType).FirstOrDefault(d => d is not null) is { } displayType
            ? $"{displayType}"
            : DefaultPosition;

        SelectedDirection = rules.Select(TraceTreeRuleTable.GetDirection).FirstOrDefault(d => d is not null) is { } direction
            ? $"{direction}"
            : DefaultPosition;

        SelectedOrdinal = rules.Select(TraceTreeRuleTable.GetOrdinal).FirstOrDefault(o => o is not null) is { } ordinal
            ? $"{ordinal}"
            : DefaultPosition;

        FieldRulesText = string.Join(RuleSeparator, rules);

        FieldSource = Rules.IsLocalField(className, field) ? LocalSource : string.Empty;
    }

    private void RefreshClass()
    {
        foreach (var option in ClassOptions)
        {
            var holder = NodeClasses.Find(c => Rules.HasClassRule(option.Name, c));

            var isLocal = SelectedNodeClass is { } className && Rules.IsLocalClassRule(option.Name, holder ?? className);

            option.Set(holder is not null, GetSource(holder, SelectedNodeClass, isLocal));
        }
    }

    private static string GetSource(string? holder, string? selected, bool isLocal)
        => holder is not null && holder != selected ? holder
            : isLocal ? LocalSource
            : string.Empty;
}
