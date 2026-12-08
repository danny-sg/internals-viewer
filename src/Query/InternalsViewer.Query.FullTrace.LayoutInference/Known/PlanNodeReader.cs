using System.Globalization;
using System.Xml.Linq;
using InternalsViewer.Query.Plans;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Known;

internal static class PlanNodeReader
{
    private const string OperatorElement = "RelOp";

    private const string NodeIdAttribute = "NodeId";

    private const string HexPrefix = "0x";

    private const string TrueText = "true";

    private const string FalseText = "false";

    private const string TrueNumber = "1";

    private const string FalseNumber = "0";

    public static Dictionary<int, PlanNode> Read(List<ExecutionPlan> plans, InferenceDefinition definition)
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

                if (!nodes.TryAdd(nodeId, new PlanNode(nodeId, PlanValueReader.GetSource(element), GetAttributes(element, definition))))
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

    private static Dictionary<string, string> GetAttributes(XElement element, InferenceDefinition definition)
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);

        var repeated = new HashSet<string>(StringComparer.Ordinal);

        foreach (var attribute in element.Elements().Prepend(element).SelectMany(e => e.Attributes()))
        {
            var name = attribute.Name.LocalName;

            if (attribute.IsNamespaceDeclaration || GetValue(name, attribute.Value.Trim(), definition) is not { } value)
            {
                continue;
            }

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

    private static string? GetValue(string name, string value, InferenceDefinition definition) => value switch
    {
        TrueText or TrueNumber when definition.IsPlanFlag(name) => TrueText,
        FalseText or FalseNumber when definition.IsPlanFlag(name) => FalseText,
        _ => IsWord(value) ? value : null
    };

    private static bool IsWord(string value)
        => value.Length > 0
           && !value.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase)
           && !KnownValue.TryParseDouble(value, out _);
}
