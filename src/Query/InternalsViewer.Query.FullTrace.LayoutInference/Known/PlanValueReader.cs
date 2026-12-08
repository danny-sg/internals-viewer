using System.Globalization;
using System.Xml.Linq;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.Plans;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Known;

internal static class PlanValueReader
{
    private const string OperatorElement = "RelOp";

    private const string NodeIdAttribute = "NodeId";

    private const string PhysicalOperatorAttribute = "PhysicalOp";

    private const string PlanSource = "Plan";

    private const string HexPrefix = "0x";

    public static List<KnownValue> Read(List<ExecutionPlan> plans, InferenceDefinition definition, List<KnownValue> existing)
    {
        var taken = existing.Where(v => v.ValueType == KnownValueType.Number).Select(v => v.Number).ToHashSet();

        var values = new List<KnownValue>();

        var added = new HashSet<KnownValue>();

        foreach (var plan in plans)
        {
            if (plan.Xml is not { Length: > 0 } xml)
            {
                continue;
            }

            foreach (var element in XElement.Parse(xml).DescendantsAndSelf())
            {
                var source = GetSource(element);

                foreach (var attribute in element.Attributes())
                {
                    if (attribute.IsNamespaceDeclaration)
                    {
                        continue;
                    }

                    var attributeName = attribute.Name.LocalName;

                    var name = definition.Expand(InferenceDefinition.GetWords(attributeName));

                    var isDouble = definition.IsPlanDouble(attributeName);

                    foreach (var value in GetValues(name, attribute.Value.Trim(), isDouble, source, definition))
                    {
                        if ((value.ValueType != KnownValueType.Number || !taken.Contains(value.Number)) && added.Add(value))
                        {
                            values.Add(value);
                        }
                    }
                }
            }
        }

        return values;
    }

    private static IEnumerable<KnownValue> GetValues(string name,
                                                     string text,
                                                     bool isDouble,
                                                     string source,
                                                     InferenceDefinition definition)
    {
        if (text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (ulong.TryParse(text.AsSpan(HexPrefix.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex)
                && hex >= definition.PlanMinimumNumber)
            {
                yield return new KnownValue(name, KnownValueType.Number, hex, null, null, source);
            }

            yield break;
        }

        if (!KnownValue.TryParseDouble(text, out var value))
        {
            yield break;
        }

        var isWhole = value == Math.Floor(value);

        if (!isDouble)
        {
            if (isWhole && value >= definition.PlanMinimumNumber && value <= ulong.MaxValue)
            {
                yield return new KnownValue(name, KnownValueType.Number, (ulong)value, null, null, source);
            }

            yield break;
        }

        var isDistinct = isWhole
            ? Math.Abs(value) >= definition.PlanMinimumDouble
            : KnownValue.GetSignificantDigitCount(text) >= definition.PlanMinimumDigits;

        if (isDistinct)
        {
            yield return KnownValue.FromDouble(name, text, value, null, source);
        }
    }

    private static string GetSource(XElement element)
        => element.AncestorsAndSelf().FirstOrDefault(e => e.Name.LocalName == OperatorElement) is { } node
            ? $"{PlanSource} Node {(string?)node.Attribute(NodeIdAttribute)} {(string?)node.Attribute(PhysicalOperatorAttribute)}"
            : PlanSource;
}
