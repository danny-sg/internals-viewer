using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Allocations;
using AllocationLayer = InternalsViewer.UI.App.Models.Allocations.AllocationLayer;

namespace InternalsViewer.UI.App.Controls.Allocation;

public enum AllocationLayerRowType
{
    Layer,
    Index,
    Unit
}

public sealed partial class AllocationLayerRow : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpanderGlyph))]
    private bool _isExpanded;

    private AllocationLayerRow(AllocationLayer layer,
                               AllocationLayerRowType rowType,
                               string key,
                               int depth,
                               List<AllocationLayerUnit> units,
                               string indexName,
                               string indexTypeDescription,
                               List<AllocationLayerRow> children,
                               bool isExpanded)
    {
        Layer = layer;
        RowType = rowType;
        Key = key;
        Depth = depth;
        Units = units;
        IndexName = indexName;
        IndexTypeDescription = indexTypeDescription;
        Children = children;
        _isExpanded = isExpanded;
    }

    public AllocationLayer Layer { get; }

    public AllocationLayerRowType RowType { get; }

    public string Key { get; }

    public int Depth { get; }

    public List<AllocationLayerUnit> Units { get; }

    public List<AllocationLayerRow> Children { get; }

    public bool HasChildren => Children.Count > 0;

    public Thickness Indent => new(Depth * 16, 0, 0, 0);

    public Visibility ExpanderVisibility => HasChildren ? Visibility.Visible : Visibility.Collapsed;

    public Visibility KeyVisibility => RowType == AllocationLayerRowType.Layer ? Visibility.Visible : Visibility.Collapsed;

    public string ExpanderGlyph => ((char)(IsExpanded ? 0xE70D : 0xE76C)).ToString();

    public string ObjectName => RowType switch
    {
        AllocationLayerRowType.Layer => Layer.ObjectName,
        AllocationLayerRowType.Unit => Units[0].ColumnstoreUsage,
        _ => string.Empty
    };

    public string IndexName { get; }

    public string IndexTypeDescription { get; }

    public string TypeDescription => RowType == AllocationLayerRowType.Unit ? Units[0].AllocationUnitTypeDescription : IndexTypeDescription;

    public Thickness TextMargin => new(RowType == AllocationLayerRowType.Unit ? 28 : 12, 0, 12, 0);

    public long TotalPages => RowType == AllocationLayerRowType.Layer ? Layer.TotalPages : Units.Sum(u => u.TotalPages);

    public long AllocationUnitId => DefaultUnit?.AllocationUnitId ?? Layer.AllocationUnitId;

    public PageAddress RootPage => DefaultUnit?.RootPage ?? PageAddress.Empty;

    public PageAddress FirstPage => DefaultUnit?.FirstPage ?? PageAddress.Empty;

    public PageAddress FirstIamPage => DefaultUnit?.FirstIamPage ?? PageAddress.Empty;

    public bool HasEntryPoints => DefaultUnit is not null;

    public bool IsIndex => DefaultUnit?.IsIndex ?? false;

    public bool IsColumnstore => DefaultUnit?.IsColumnstore ?? false;

    private AllocationLayerUnit? DefaultUnit
    {
        get
        {
            if (RowType == AllocationLayerRowType.Unit)
            {
                return Units[0];
            }

            return Layer.IsPartitioned || Units.Count == 0 ? null : Units[0];
        }
    }

    public static AllocationLayerRow ForLayer(AllocationLayer layer, IReadOnlyDictionary<string, bool> expansionOverrides)
    {
        var key = $"L:{layer.Name}";

        var indexGroups = layer.Units
                               .GroupBy(u => (u.IndexName, u.IndexType))
                               .ToList();

        var children = indexGroups.Count > 1
                       ? [.. indexGroups.Select(g => ForIndex(layer, [.. g], expansionOverrides))]
                       : UnitRows(layer, layer.Units, depth: 1);

        return new AllocationLayerRow(layer,
                                      AllocationLayerRowType.Layer,
                                      key,
                                      depth: 0,
                                      layer.Units,
                                      layer.IndexName,
                                      layer.IndexTypeDescription,
                                      children,
                                      IsExpandedByDefault(key, layer.IndexType, expansionOverrides));
    }

    private static AllocationLayerRow ForIndex(AllocationLayer layer,
                                               List<AllocationLayerUnit> units,
                                               IReadOnlyDictionary<string, bool> expansionOverrides)
    {
        var first = units[0];

        var key = $"I:{layer.Name}|{first.IndexName}";

        return new AllocationLayerRow(layer,
                                      AllocationLayerRowType.Index,
                                      key,
                                      depth: 1,
                                      units,
                                      first.IndexName,
                                      first.IndexTypeDescription,
                                      UnitRows(layer, units, depth: 2),
                                      IsExpandedByDefault(key, first.IndexType, expansionOverrides));
    }

    private static bool IsExpandedByDefault(string key, IndexType indexType, IReadOnlyDictionary<string, bool> expansionOverrides)
    {
        if (expansionOverrides.TryGetValue(key, out var isExpanded))
        {
            return isExpanded;
        }

        return indexType is not (IndexType.ClusteredColumnStore or IndexType.NonClusteredColumnStore);
    }

    private static List<AllocationLayerRow> UnitRows(AllocationLayer layer, List<AllocationLayerUnit> units, int depth)
    {
        if (units.Count <= 1)
        {
            return [];
        }

        return [.. units.Select(u => new AllocationLayerRow(layer,
                                                            AllocationLayerRowType.Unit,
                                                            $"U:{u.AllocationUnitId}",
                                                            depth,
                                                            [u],
                                                            u.PartitionNumber is { } partition ? $"Partition {partition}" : string.Empty,
                                                            string.Empty,
                                                            [],
                                                            isExpanded: false))];
    }
}
