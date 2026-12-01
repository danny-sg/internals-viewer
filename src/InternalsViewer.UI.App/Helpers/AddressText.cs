using System;
using System.Globalization;
using System.Linq;

namespace InternalsViewer.UI.App.Helpers;

public static class AddressText
{
    private const string HexPrefix = "0x";

    private const char WinDbgSeparator = '`';

    private const char DescriptionSeparator = ' ';

    public static int GetAddressLength(string text)
    {
        var end = text.IndexOf(DescriptionSeparator);

        var length = end < 0 ? text.Length : end;

        return text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase) && Parse(text[..length]) is not null ? length : 0;
    }

    public static ulong? Parse(string? text)
    {
        var digits = new string([.. (text ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != WinDbgSeparator)]);

        if (digits.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase))
        {
            digits = digits[HexPrefix.Length..];
        }

        return digits.Length > 0 && ulong.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var address)
            ? address
            : null;
    }
}
