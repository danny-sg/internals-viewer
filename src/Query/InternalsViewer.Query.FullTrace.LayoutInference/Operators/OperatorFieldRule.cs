using System.Globalization;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal sealed record OperatorFieldRule(string ClassName,
                                         string Name,
                                         int Offset,
                                         int Length,
                                         IReadOnlyDictionary<long, string> Names,
                                         IReadOnlyList<string> Sources,
                                         ExpressionRuleStatus Status,
                                         string? Existing)
{
    private const char NameSeparator = ';';

    public string Line
    {
        get
        {
            var names = string.Join(NameSeparator, Names.Select(n => string.Create(CultureInfo.InvariantCulture, $"{n.Key}={n.Value}")));

            return $"{ClassName}|{Name}|{GetOffsetText(Offset)}|{Length}|{{0:{GetReader(Length)}:names[{names}]}}||";
        }
    }

    public static string GetOffsetText(int offset) => $"0x{offset.ToString("X2", CultureInfo.InvariantCulture)}";

    private static string GetReader(int length) => length switch
    {
        sizeof(byte) => "byte",
        sizeof(short) => "short",
        sizeof(int) => "int",
        _ => "long"
    };
}
