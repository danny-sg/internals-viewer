using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.Query.FullTrace.Tree.Templates.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

public abstract partial class SnapshotTreeViewModel
{
    private const string TemplateSettingKey = "QueryTreeTemplates";

    public string? TemplatePath => UserLayouts?.TemplatePath;

    private TraceTreeTemplateLayer AppliedTemplates { get; set; } = TraceTreeTemplateLayer.Empty;

    public List<TraceTreeTemplate> GetTemplates() => UserLayouts?.ReadTemplates() ?? TraceTreeTemplateFile.ReadShipped();

    public void ApplyTemplate(TraceTreeTemplate template)
    {
        var applied = new TraceTreeTemplateLayer(template.Rules);

        if (Tree is { } tree)
        {
            var classes = GetObjectClasses(tree, Snapshots);

            ClearChoices(applied, FieldSettings, CurrentCallSettings, classes, tree.GetRuleClasses, c => tree.GetTemplateFields(applied, c));

            ClearToggles(applied, State, Snapshots, tree.GetRuleClasses);
        }

        AppliedTemplates = AppliedTemplates.Add(template.Rules);

        SaveTemplateSettings();

        SaveCurrentCallSettings();

        SaveFieldSettings();
    }

    public void ApplyDefault()
    {
        AppliedTemplates = TraceTreeTemplateLayer.Empty;

        SaveTemplateSettings();

        State.ClearToggles();

        CurrentCallSettings.Clear();

        SaveCurrentCallSettings();

        IsCurrentCallVisible = false;

        SessionFields.Clear();

        FieldSettings.Clear();

        SaveFieldSettings();
    }

    public void SaveTemplate(string name)
    {
        if (UserLayouts is not { } store || Tree is not { } tree)
        {
            return;
        }

        var rules = GetTemplateRules(AppliedTemplates,
                                     SessionFields.GetSettings(FieldSettings),
                                     SessionFields.GetCurrentCalls(CurrentCallSettings),
                                     GetObjectClasses(tree, Snapshots));

        store.SaveTemplate(new TraceTreeTemplate(name, rules) { IsUser = true });
    }

    internal static Dictionary<string, string> GetObjectClasses(TraceTree tree, List<TraceTreeSnapshotNode> snapshots)
    {
        var classes = new Dictionary<string, string>();

        foreach (var snapshot in snapshots.Where(s => !s.IsStage && s.LayoutClass.Length > 0))
        {
            classes.TryAdd(snapshot.ObjectPath, snapshot.LayoutClass);

            foreach (var (field, function) in tree.GetCallFields(snapshot.LayoutClass))
            {
                classes.TryAdd(TraceTreeFields.GetObjectPath(snapshot.ObjectPath, field), function);
            }
        }

        return classes;
    }

    internal static void ClearChoices(TraceTreeTemplateLayer applied,
                                      Dictionary<string, SnapshotTreeFieldSetting> fieldSettings,
                                      Dictionary<string, bool> currentCalls,
                                      Dictionary<string, string> classes,
                                      Func<string, IReadOnlyList<string>> getRuleClasses,
                                      Func<string, TraceTreeTemplateFields> getTemplateFields)
    {
        foreach (var (path, className) in classes)
        {
            if (applied.GetCurrentCall(getRuleClasses(className)) is not null)
            {
                currentCalls.Remove(path);
            }

            if (!fieldSettings.TryGetValue(path, out var setting))
            {
                continue;
            }

            var fields = getTemplateFields(className);

            setting.Shown.RemoveAll(f => fields.Shown.Contains(f) || fields.Hidden.Contains(f));

            setting.Hidden.RemoveAll(f => fields.Shown.Contains(f) || fields.Hidden.Contains(f));

            if (setting.Shown.Count + setting.Hidden.Count == 0)
            {
                fieldSettings.Remove(path);
            }
        }
    }

    internal static void ClearToggles(TraceTreeTemplateLayer applied,
                                      SnapshotTreeViewState state,
                                      List<TraceTreeSnapshotNode> snapshots,
                                      Func<string, IReadOnlyList<string>> getRuleClasses)
    {
        foreach (var snapshot in snapshots.Where(s => s.LayoutClass.Length > 0
                                                      && getRuleClasses(s.LayoutClass) is var classes
                                                      && (applied.IsExpanded(classes) || applied.IsSummary(classes))))
        {
            state.ClearToggles(snapshot.Key, snapshot.Parent);
        }
    }

    internal static List<TraceTreeTemplateRule> GetTemplateRules(TraceTreeTemplateLayer applied,
                                                                 Dictionary<string, SnapshotTreeFieldSetting> fieldSettings,
                                                                 Dictionary<string, bool> currentCalls,
                                                                 Dictionary<string, string> classes)
    {
        var rules = new List<TraceTreeTemplateRule>();

        foreach (var (path, setting) in fieldSettings.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            if (classes.TryGetValue(path, out var className))
            {
                var pattern = GlobPattern.Parse(className);

                rules.AddRange(setting.Shown.Select(f => new TraceTreeTemplateRule(TraceTreeTemplateRuleType.Show, pattern, f)));

                rules.AddRange(setting.Hidden.Select(f => new TraceTreeTemplateRule(TraceTreeTemplateRuleType.Hide, pattern, f)));
            }
        }

        foreach (var (path, isVisible) in currentCalls.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            if (classes.TryGetValue(path, out var className))
            {
                rules.Add(new TraceTreeTemplateRule(isVisible
                                                        ? TraceTreeTemplateRuleType.CurrentCall
                                                        : TraceTreeTemplateRuleType.HideCurrentCall,
                                                    GlobPattern.Parse(className)));
            }
        }

        return applied.Add(rules).Rules;
    }

    private async Task LoadTemplateSettingsAsync()
    {
        if (Settings is null
            || UserLayouts is not { } store
            || await Settings.ReadSettingAsync<List<string>>(TemplateSettingKey) is not { Count: > 0 } saved)
        {
            return;
        }

        AppliedTemplates = store.ReadAppliedTemplates(saved);

        FieldsVersion++;

        Refresh();
    }

    private void SaveTemplateSettings()
    {
        if (Settings is not null)
        {
            _ = Settings.SaveSettingAsync(TemplateSettingKey, AppliedTemplates.Rules.Select(r => r.Line).ToList());
        }
    }
}
