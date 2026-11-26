using System.Globalization;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionInstruction(string? Handler, int Count, IReadOnlyList<long> Values, IReadOnlyList<string?> Functions)
{
    private const string EndText = "End";

    private const string AddressText = "Address";

    private const long SmallLimit = 0x10000;

    public string HandlerText => Handler ?? EndText;

    public string Signature => $"{HandlerText}|{Count}|{string.Join('|', Values.Select((_, i) => GetSignatureText(i)))}";

    public static bool IsAddress(long value) => value is > uint.MaxValue or < int.MinValue;

    public string GetText(int parameter) => Functions[parameter] ?? GetValueText(Values[parameter]);

    public static string GetValueText(long value)
        => value is > -SmallLimit and < SmallLimit
            ? value.ToString(CultureInfo.InvariantCulture)
            : $"0x{value.ToString("X", CultureInfo.InvariantCulture)}";

    private string GetSignatureText(int parameter)
        => Functions[parameter] ?? (IsAddress(Values[parameter]) ? AddressText : GetValueText(Values[parameter]));
}
