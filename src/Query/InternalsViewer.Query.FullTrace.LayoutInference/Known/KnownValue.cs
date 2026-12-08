using System.Globalization;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Known;

internal sealed record KnownValue(string Name,
                                  KnownValueType ValueType,
                                  ulong Number,
                                  string? Text,
                                  string? ClassPattern,
                                  string Source)
{
    private const string HexPrefix = "0x";

    private const char Quote = '\'';

    private const char PageSeparator = ':';

    private const int FileShift = 32;

    private const char DecimalPoint = '.';

    private const char ExponentMarker = 'e';

    private const char UpperExponentMarker = 'E';

    private const char Zero = '0';

    private const double Ten = 10;

    public string Value => ValueType switch
    {
        KnownValueType.Text => $"{Quote}{Text}{Quote}",
        KnownValueType.Page => GetPageText(Number),
        KnownValueType.Double => Text!,
        _ => Number.ToString(CultureInfo.InvariantCulture)
    };

    public static KnownValue? Parse(string name, string value, string? classPattern, string source)
    {
        var text = value.Trim();

        if (text.Length >= 2 && text[0] == Quote && text[^1] == Quote)
        {
            return new KnownValue(name, KnownValueType.Text, 0, text[1..^1], classPattern, source);
        }

        if (text.Split(PageSeparator) is [var file, var page]
            && ushort.TryParse(file, NumberStyles.None, CultureInfo.InvariantCulture, out var fileId)
            && uint.TryParse(page, NumberStyles.None, CultureInfo.InvariantCulture, out var pageId))
        {
            return new KnownValue(name, KnownValueType.Page, GetPage(fileId, pageId), null, classPattern, source);
        }

        if (TryParseNumber(text, out var number))
        {
            return new KnownValue(name, KnownValueType.Number, number, null, classPattern, source);
        }

        return TryParseDouble(text, out var doubleValue) ? FromDouble(name, text, doubleValue, classPattern, source) : null;
    }

    public static KnownValue FromDouble(string name, string text, double value, string? classPattern, string source)
        => new(name, KnownValueType.Double, BitConverter.DoubleToUInt64Bits(value), text, classPattern, source);

    public static bool TryParseDouble(string text, out double value)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    public static int GetSignificantDigitCount(string text)
    {
        var count = 0;

        foreach (var character in GetMantissa(text))
        {
            if (char.IsAsciiDigit(character) && (count > 0 || character != Zero))
            {
                count++;
            }
        }

        return count;
    }

    public static ulong GetPage(ushort fileId, uint pageId) => (ulong)fileId << FileShift | pageId;

    public static string GetPageText(ulong page)
        => $"{(page >> FileShift).ToString(CultureInfo.InvariantCulture)}{PageSeparator}"
           + $"{((uint)page).ToString(CultureInfo.InvariantCulture)}";

    public (double Low, double High) GetRange()
    {
        var value = BitConverter.UInt64BitsToDouble(Number);

        var half = GetLastDigitPlace(Text!) / 2;

        return (value - half, value + half);
    }

    private static ReadOnlySpan<char> GetMantissa(string text)
    {
        var marker = text.AsSpan().IndexOfAny(ExponentMarker, UpperExponentMarker);

        return marker < 0 ? text.AsSpan() : text.AsSpan(0, marker);
    }

    private static double GetLastDigitPlace(string text)
    {
        var mantissa = GetMantissa(text);

        var exponent = mantissa.Length < text.Length
            ? int.Parse(text.AsSpan(mantissa.Length + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)
            : 0;

        var point = mantissa.IndexOf(DecimalPoint);

        var decimals = point < 0 ? 0 : mantissa.Length - point - 1;

        return Math.Pow(Ten, exponent - decimals);
    }

    private static bool TryParseNumber(string text, out ulong number)
        => text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase)
            ? ulong.TryParse(text.AsSpan(HexPrefix.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out number)
            : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
