using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLayoutInput
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public QueryTreeLayoutInput(List<QueryTreeLayoutItem> items,
                                int focus,
                                List<QueryTreeLink> links,
                                QueryTreeDirection direction,
                                QueryTreeLineage lineage,
                                bool hasData)
    {
        Items = [.. items];

        Focus = focus;

        Links = [.. links];

        Direction = direction;

        Lineage = lineage;

        HasData = hasData;

        Nodes = [.. items.Select(i => i.Node).Distinct()];

        Containers = [.. Nodes.Select(n => n.Container)];
    }

    public List<QueryTreeLayoutItem> Items { get; }

    public int Focus { get; }

    public List<QueryTreeLink> Links { get; }

    public QueryTreeDirection Direction { get; }

    public QueryTreeLineage Lineage { get; }

    public bool HasData { get; }

    private List<QueryTreeNode> Nodes { get; }

    private List<long?> Containers { get; }

    public static QueryTreeLayoutInput FromJson(string json)
    {
        var copy = JsonSerializer.Deserialize<LayoutCopy>(json, Options) ?? throw new JsonException("The layout copy is empty");

        for (var index = 0; index < copy.Nodes.Count; index++)
        {
            copy.Nodes[index].Container = copy.Containers[index];
        }

        List<QueryTreeLayoutItem> items =
        [
            .. copy.Items.Select(i => new QueryTreeLayoutItem(copy.Nodes[i.Node], i.Parent, i.Row, i.IsOwned, i.IsRight, i.BoxPosition))
        ];

        return new QueryTreeLayoutInput(items, copy.Focus, copy.Links, copy.Direction, copy.Lineage, copy.HasData);
    }

    public QueryTreeScene Build(ILogger? logger = null) => QueryTreeLayout.Build(Items, Focus, Links, Direction, Lineage, HasData, logger);

    public string ToJson()
    {
        var indexes = Nodes.Select((n, i) => (Node: n, Index: i)).ToDictionary(p => p.Node, p => p.Index);

        List<CopiedItem> items =
        [
            .. Items.Select(i => new CopiedItem(indexes[i.Node], i.Parent, i.Row, i.IsOwned, i.IsRight, i.BoxPosition))
        ];

        return JsonSerializer.Serialize(new LayoutCopy(Focus, Direction, HasData, Nodes, Containers, items, Links, Lineage), Options);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();

        resolver.Modifiers.Add(SkipUncopied);

        return new JsonSerializerOptions
        {
            IncludeFields = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(), new UncopiedConverterFactory() },
            TypeInfoResolver = resolver
        };
    }

    private static void SkipUncopied(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        var initial = typeInfo.Type is { IsValueType: false } type && type.GetConstructor(Type.EmptyTypes) is not null
            ? Activator.CreateInstance(type)
            : null;

        foreach (var property in typeInfo.Properties)
        {
            var isNodeContainer = typeInfo.Type == typeof(QueryTreeNode) && property.Name == nameof(QueryTreeNode.Container);

            if (isNodeContainer || !IsCopied(property.PropertyType) || (property.Set is null && property.AssociatedParameter is null))
            {
                property.ShouldSerialize = static (_, _) => false;
            }
            else if (initial is not null && property is { IsRequired: false, AssociatedParameter: null, Get: { } get })
            {
                var value = get(initial);

                property.ShouldSerialize = (_, current) => !IsSame(current, value);
            }
        }
    }

    private static bool IsCopied(Type type) => !typeof(Delegate).IsAssignableFrom(type) && type != typeof(QueryTreeFieldMenu);

    private static bool IsSame(object? current, object? initial)
        => Equals(current, initial) || (current is ICollection { Count: 0 } && initial is ICollection { Count: 0 });

    private sealed record LayoutCopy(int Focus,
                                     QueryTreeDirection Direction,
                                     bool HasData,
                                     List<QueryTreeNode> Nodes,
                                     List<long?> Containers,
                                     List<CopiedItem> Items,
                                     List<QueryTreeLink> Links,
                                     QueryTreeLineage Lineage);

    private readonly record struct CopiedItem(int Node,
                                              long Parent,
                                              int Row,
                                              bool IsOwned,
                                              bool IsRight,
                                              QueryTreeBoxPosition BoxPosition);

    private sealed class UncopiedConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) => !IsCopied(typeToConvert);

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
            => (JsonConverter)Activator.CreateInstance(typeof(UncopiedConverter<>).MakeGenericType(typeToConvert))!;
    }

    private sealed class UncopiedConverter<T> : JsonConverter<T>
    {
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            reader.Skip();

            return default;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteNullValue();
    }
}
