using System.Globalization;
using System.Xml.Linq;
using InternalsViewer.Query.Plans;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Known;

internal static class PlanNodeReader
{
    private const string OperatorElement = "RelOp";

    private const string NodeIdAttribute = "NodeId";

    private const string HexPrefix = "0x";

    public static Dictionary<int, PlanNode> Read(List<ExecutionPlan> plans)
    {
        var nodes = new Dictionary<int, PlanNode>();

        var repeated = new HashSet<int>();

        foreach (var plan in plans)
        {
            if (plan.Xml is not { Length: > 0 } xml)
            {
                continue;
            }

            foreach (var element in XElement.Parse(xml).DescendantsAndSelf().Where(e => e.Name.LocalName == OperatorElement))
            {
                if (!int.TryParse((string?)element.Attribute(NodeIdAttribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out var nodeId))
                {
                    continue;
                }

                if (!nodes.TryAdd(nodeId, new PlanNode(nodeId, PlanValueReader.GetSource(element), GetAttributes(element))))
                {
                    repeated.Add(nodeId);
                }
            }
        }

        foreach (var nodeId in repeated)
        {
            nodes.Remove(nodeId);
        }

        return nodes;
    }

    private static Dictionary<string, string> GetAttributes(XElement element)
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);

        var repeated = new HashSet<string>(StringComparer.Ordinal);

        foreach (var attribute in element.Elements().Prepend(element).SelectMany(e => e.Attributes()))
        {
            var value = attribute.Value.Trim();

            if (attribute.IsNamespaceDeclaration || !IsWord(value))
            {
                continue;
            }

            var name = attribute.Name.LocalName;

            if (attributes.TryGetValue(name, out var existing) && existing != value)
            {
                repeated.Add(name);
            }

            attributes[name] = value;
        }

        foreach (var name in repeated)
        {
            attributes.Remove(name);
        }

        return attributes;
    }

    private static bool IsWord(string value)
        => value.Length > 0
           && !value.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase)
           && !KnownValue.TryParseDouble(value, out _);
}
