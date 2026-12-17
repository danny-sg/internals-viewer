using System.Globalization;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Symbols.Signatures;

internal sealed class TemplateArgumentRole
{
    private const string SqlTypeText = "Type";

    private const string KeepText = "-";

    private const string NamesStart = "names[";

    private const char NamesEnd = ']';

    private const char NameSeparator = ';';

    private const char NameValueSeparator = '=';

    private const char Space = ' ';

    private TemplateArgumentRole(TemplateArgumentType argumentType, IReadOnlyDictionary<long, string> names)
    {
        ArgumentType = argumentType;

        Names = names;
    }

    public static TemplateArgumentRole Keep { get; } = new(TemplateArgumentType.Keep, new Dictionary<long, string>());

    public static TemplateArgumentRole SqlType { get; } = new(TemplateArgumentType.SqlType, new Dictionary<long, string>());

    public TemplateArgumentType ArgumentType { get; }

    public IReadOnlyDictionary<long, string> Names { get; }

    public static TemplateArgumentRole Named(IReadOnlyDictionary<long, string> names) => new(TemplateArgumentType.Named, names);

    public static TemplateArgumentRole? Parse(string text)
        => text switch
        {
            SqlTypeText => SqlType,
            KeepText => Keep,
            _ when text.StartsWith(NamesStart, StringComparison.Ordinal) && text.EndsWith(NamesEnd)
                => ReadNames(text[NamesStart.Length..^1]) is { } names ? Named(names) : null,
            _ => null
        };

    public string GetText(string argument)
        => ArgumentType switch
        {
            TemplateArgumentType.SqlType when byte.TryParse(argument, out var type) && SqlTypeHelpers.TryGetSqlType(type, out var sqlType)
                => $"{sqlType}",
            TemplateArgumentType.Named when TryParse(argument, out var value) && Names.TryGetValue(value, out var name)
                => name,
            _ => argument
        };

    public bool TryGetValue(string argument, out long value)
    {
        if (TryParse(argument, out value))
        {
            return true;
        }

        foreach (var (key, name) in Names)
        {
            if (name == argument)
            {
                value = key;

                return true;
            }
        }

        return false;
    }

    public override string ToString()
        => ArgumentType switch
        {
            TemplateArgumentType.SqlType => SqlTypeText,
            TemplateArgumentType.Named
                => $"{NamesStart}{string.Join(NameSeparator, Names.Select(n => $"{n.Key}{NameValueSeparator}{n.Value}"))}{NamesEnd}",
            _ => KeepText
        };

    private static bool TryParse(string argument, out long value)
        => long.TryParse(argument, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private static Dictionary<long, string>? ReadNames(string text)
    {
        var names = new Dictionary<long, string>();

        foreach (var pair in text.Split(NameSeparator))
        {
            var parts = pair.Split(NameValueSeparator, 2);

            if (parts.Length != 2 || !TryParse(parts[0], out var value) || !IsName(parts[1]) || !names.TryAdd(value, parts[1]))
            {
                return null;
            }
        }

        return names;
    }

    private static bool IsName(string name)
        => name.Length > 0
           && name[0] != Space
           && name[^1] != Space
           && name.Any(char.IsLetter)
           && name.All(c => char.IsLetterOrDigit(c) || c == Space);
}
