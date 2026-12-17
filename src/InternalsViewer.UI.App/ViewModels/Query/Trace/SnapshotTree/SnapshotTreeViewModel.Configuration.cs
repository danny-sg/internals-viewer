using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

public abstract partial class SnapshotTreeViewModel
{
    private const string PositionPrefix = "Position: ";

    public SnapshotTreeConfigurationViewModel? Configuration { get; private set; }

    private QueryTreeSelection? ConfigurationSelection { get; set; }

    private List<TraceTreeSnapshotNode> Snapshots { get; set; } = [];

    public void SetConfiguration(SnapshotTreeConfigurationViewModel configuration)
    {
        Configuration = configuration;

        configuration.DefinitionChanged += OnDefinitionChanged;
    }

    public void SelectConfiguration(QueryTreeSelection selection)
    {
        ConfigurationSelection = selection;

        Configuration?.Select(GetConfigurationTarget(selection));
    }

    internal static SnapshotTreeConfigurationTarget? GetConfigurationTarget(
        Func<string, IReadOnlyList<string>> getRuleClasses,
        List<TraceTreeSnapshotNode> snapshots,
        QueryTreeSelection selection,
        Func<string, string, List<TraceTreeFieldDisplayType>>? getDisplayTypes = null)
    {
        var nodes = snapshots.DistinctBy(s => s.Key).ToDictionary(s => s.Key);

        var node = nodes.GetValueOrDefault(selection.Node) is { IsStage: false } found ? found : null;

        if (selection.Field is { } field && nodes.TryGetValue(field.Owner, out var owner))
        {
            var item = node is not null && node.Key != owner.Key ? node : null;

            return new SnapshotTreeConfigurationTarget(item?.Title ?? field.Name,
                                                       field.Name,
                                                       GetRuleClasses(getRuleClasses, owner),
                                                       item is null ? [] : GetRuleClasses(getRuleClasses, item))
            {
                Placement = item is null ? [] : GetPlacement(item),
                DisplayType = item is not null ? GetDisplayType(item) : GetDisplayType(snapshots, owner, field.Name),
                DisplayTypes = GetDisplayTypes(getDisplayTypes, owner, field.Name)
            };
        }

        if (node is null)
        {
            return null;
        }

        var parent = nodes.GetValueOrDefault(node.Parent) is { IsStage: false } holder ? holder : null;

        return new SnapshotTreeConfigurationTarget(node.Title,
                                                   parent is null ? null : node.Field,
                                                   parent is null ? [] : GetRuleClasses(getRuleClasses, parent),
                                                   GetRuleClasses(getRuleClasses, node))
        {
            Placement = GetPlacement(node),
            DisplayType = parent is null ? null : GetDisplayType(node),
            DisplayTypes = parent is not null && node.Field is { } nodeField ? GetDisplayTypes(getDisplayTypes, parent, nodeField) : []
        };
    }

    partial void OnSceneChanged(QueryTreeScene value)
    {
        if (Configuration is { } configuration
            && ConfigurationSelection is { } selection
            && GetConfigurationTarget(selection) is { } target)
        {
            configuration.Select(target);
        }
    }

    private SnapshotTreeConfigurationTarget? GetConfigurationTarget(QueryTreeSelection selection)
        => Tree is { } tree ? GetConfigurationTarget(tree.GetRuleClasses, Snapshots, selection, tree.GetDisplayTypes) : null;

    private void CloseConfiguration()
    {
        if (Configuration is not { } configuration)
        {
            return;
        }

        configuration.DefinitionChanged -= OnDefinitionChanged;

        configuration.Dispose();
    }

    private void OnDefinitionChanged(object? sender, EventArgs e)
    {
        FieldsVersion++;

        Refresh();
    }

    private static List<string> GetRuleClasses(Func<string, IReadOnlyList<string>> getRuleClasses, TraceTreeSnapshotNode snapshot)
        => [.. getRuleClasses(snapshot.LayoutClass).Union(getRuleClasses(snapshot.Name)).Where(c => c.Length > 0)];

    private static TraceTreeFieldDisplayType GetDisplayType(TraceTreeSnapshotNode snapshot)
        => snapshot switch
        {
            { Type: TraceTreeNodeType.EmbeddedObject, IsNested: true } => TraceTreeFieldDisplayType.Embed,
            { Type: TraceTreeNodeType.EmbeddedObject } => TraceTreeFieldDisplayType.Table,
            _ => TraceTreeFieldDisplayType.Reference
        };

    private static TraceTreeFieldDisplayType GetDisplayType(List<TraceTreeSnapshotNode> snapshots, TraceTreeSnapshotNode owner, string field)
        => snapshots.Find(s => s.Parent == owner.Key && s.Field == field) is { } member ? GetDisplayType(member)
            : owner.LinkFields.Values.Contains(field) ? TraceTreeFieldDisplayType.Reference
            : TraceTreeFieldDisplayType.Value;

    private static List<TraceTreeFieldDisplayType> GetDisplayTypes(Func<string, string, List<TraceTreeFieldDisplayType>>? getDisplayTypes,
                                                                   TraceTreeSnapshotNode owner,
                                                                   string field)
        => getDisplayTypes is null ? [.. Enum.GetValues<TraceTreeFieldDisplayType>()] : getDisplayTypes(owner.LayoutClass, field);

    private static List<string> GetPlacement(TraceTreeSnapshotNode snapshot)
    {
        List<(bool IsSet, string Name)> flags =
        [
            (snapshot.IsOwned, "Owned"),
            (snapshot.IsInput, "Input"),
            (snapshot.IsRight, "Right"),
            (snapshot.IsBottomRight, "Bottom Right"),
            (snapshot.IsObjectLink, "Object Link"),
            (snapshot.IsEmbedded, "Embedded"),
            (snapshot.IsCollapsed, "Collapsed"),
            (snapshot.IsContainerCollapsed, "Container Collapsed"),
            (snapshot.IsDetached, "Detached"),
            (snapshot.IsList, "List"),
            (IsContainerRoot(snapshot), "Container"),
            (snapshot.Container is not null && !IsContainerRoot(snapshot), "In Container")
        ];

        return [$"{PositionPrefix}{snapshot.NodePosition}", .. flags.Where(f => f.IsSet).Select(f => f.Name)];
    }
}
