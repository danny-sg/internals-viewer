using System.Text.Json;
using System.Text.Json.Serialization;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Models;

public sealed partial record GraphLayoutInput
{
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Converters = { new JsonStringEnumConverter() }
    };

    public static GraphLayoutInput FromJson(string json)
    {
        var copy = JsonSerializer.Deserialize<LayoutCopy>(json, Options) ?? throw new JsonException("The layout copy is empty");

        var nodes = copy.Nodes.ToDictionary(n => n.Id, n => n.ToNode());

        return new GraphLayoutInput([.. copy.Items.Select(i => i.ToItem(nodes[i.Node]))],
                                    [.. copy.Links.Select(l => l.ToLink())],
                                    copy.Direction,
                                    new GraphFlow(copy.HasData, copy.Flow, copy.Ends));
    }

    public string ToJson()
    {
        var copy = new LayoutCopy
        {
            Direction = Direction,
            HasData = Flow.HasData,
            Nodes = [.. Items.Select(i => i.Node).Distinct().Select(CopiedNode.Create)],
            Items = [.. Items.Select(CopiedItem.Create)],
            Links = [.. Links.Select(CopiedLink.Create)],
            Flow = Flow.Edges,
            Ends = Flow.Ends
        };

        return JsonSerializer.Serialize(copy, Options);
    }

    private sealed class LayoutCopy
    {
        public GraphDirection Direction { get; init; }

        public bool HasData { get; init; }

        public List<CopiedNode> Nodes { get; init; } = [];

        public List<CopiedItem> Items { get; init; } = [];

        public List<CopiedLink> Links { get; init; } = [];

        public List<GraphFlowEdge> Flow { get; init; } = [];

        public List<GraphFlowEdge> Ends { get; init; } = [];
    }

    private sealed class CopiedNode
    {
        public long Id { get; init; }

        public string? Name { get; init; }

        public List<GraphRow> Rows { get; init; } = [];

        public double X { get; init; }

        public double Y { get; init; }

        public double Width { get; init; }

        public double Height { get; init; }

        public double TitleTop { get; init; }

        public long? Container { get; init; }

        public long? Panel { get; init; }

        public string? Align { get; init; }

        public bool HasContainerHeader { get; init; }

        public bool IsContainerCollapsed { get; init; }

        public bool IsPinned { get; init; }

        public static CopiedNode Create(GraphNode node)
            => new()
            {
                Id = node.Id,
                Name = node.Name,
                Rows = node.Rows,
                X = node.X,
                Y = node.Y,
                Width = node.Width,
                Height = node.Height,
                TitleTop = node.TitleTop,
                Container = node.Container,
                Panel = node.Panel,
                Align = node.Align,
                HasContainerHeader = node.HasContainerHeader,
                IsContainerCollapsed = node.IsContainerCollapsed,
                IsPinned = node.IsPinned
            };

        public GraphNode ToNode()
            => new()
            {
                Id = Id,
                Name = Name,
                Rows = Rows,
                X = X,
                Y = Y,
                Width = Width,
                Height = Height,
                TitleTop = TitleTop,
                Container = Container,
                Panel = Panel,
                Align = Align,
                HasContainerHeader = HasContainerHeader,
                IsContainerCollapsed = IsContainerCollapsed,
                IsPinned = IsPinned
            };
    }

    private sealed class CopiedItem
    {
        public long Node { get; init; }

        public long Parent { get; init; }

        public int Row { get; init; }

        public bool IsOwned { get; init; }

        public bool IsRight { get; init; }

        public GraphBoxPosition BoxPosition { get; init; }

        public static CopiedItem Create(GraphItem item)
            => new()
            {
                Node = item.Node.Id,
                Parent = item.Parent,
                Row = item.Row,
                IsOwned = item.IsOwned,
                IsRight = item.IsRight,
                BoxPosition = item.BoxPosition
            };

        public GraphItem ToItem(GraphNode node) => new(node, Parent, Row, IsOwned, IsRight, BoxPosition);
    }

    private sealed class CopiedLink
    {
        public long Source { get; init; }

        public int Row { get; init; }

        public long Target { get; init; }

        public bool IsDotted { get; init; }

        public string? Label { get; init; }

        public int TargetRow { get; init; }

        public long? From { get; init; }

        public long? To { get; init; }

        public static CopiedLink Create(GraphLink link)
            => new()
            {
                Source = link.Source,
                Row = link.Row,
                Target = link.Target,
                IsDotted = link.IsDotted,
                Label = link.Label,
                TargetRow = link.TargetRow,
                From = link.From,
                To = link.To
            };

        public GraphLink ToLink() => new(Source, Row, Target, IsDotted, Label, TargetRow, From, To);
    }
}
