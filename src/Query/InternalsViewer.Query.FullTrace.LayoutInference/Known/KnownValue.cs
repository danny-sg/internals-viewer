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

    public string Value => ValueType switch
    {
        KnownValueType.Text => $"{Quote}{Text}{Quote}",
        KnownValueType.Page => GetPageText(Number),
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

        return TryParseNumber(text, out var number)
            ? new KnownValue(name, KnownValueType.Number, number, null, classPattern, source)
            : null;
    }

    public static ulong GetPage(ushort fileId, uint pageId) => (ulong)fileId << FileShift | pageId;

    public static string GetPageText(ulong page)
        => $"{(page >> FileShift).ToString(CultureInfo.InvariantCulture)}{PageSeparator}"
           + $"{((uint)page).ToString(CultureInfo.InvariantCulture)}";

    private static bool TryParseNumber(string text, out ulong number)
        => text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase)
            ? ulong.TryParse(text.AsSpan(HexPrefix.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out number)
            : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
