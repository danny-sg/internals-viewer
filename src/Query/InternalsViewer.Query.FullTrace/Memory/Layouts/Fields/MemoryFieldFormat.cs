using System.Globalization;
using System.Numerics;
using System.Text;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Parsers;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Locators.Values;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

public sealed class MemoryFieldFormat
{
    public const char Start = '{';

    private const char End = '}';

    private const char OptionalStart = '[';

    private const char OptionalEnd = ']';

    private const char PartSeparator = ':';

    private const char ArgumentStart = '[';

    private const char ArgumentEnd = ']';

    private const string EnumConverter = "enum";

    private const string FlagsConverter = "flags";

    private const string BitmapConverter = "bitmap";

    private const string HexConverter = "hex";

    private const string NegativeConverter = "negative";

    private const string LatchConverter = "latch";

    private const string TypeInfoConverter = "typeinfo";

    private const string SqlTypeConverter = "sqltype";

    private const string NamesConverter = "names";

    private const string HoBtConverter = "hobt";

    private const string ObjectConverter = "object";

    private const string PageConverter = "page";

    private const char NameSeparator = ';';

    private const char NameValueSeparator = '=';

    private const string NoneText = "None";

    private const string FlagSeparator = ", ";

    private const string HexPrefix = "0x";

    private const string WordSeparator = " ";

    private static readonly Dictionary<string, int> ReaderSizes = new(StringComparer.Ordinal)
    {
        ["byte"] = 1,
        ["sbyte"] = 1,
        ["short"] = 2,
        ["ushort"] = 2,
        ["int"] = 4,
        ["uint"] = 4,
        ["long"] = 8,
        ["ulong"] = 8,
        ["double"] = 8
    };

    private MemoryFieldFormat(string text, List<Segment> segments)
    {
        Text = text;

        Segments = segments;

        Length = GetLength(segments);
    }

    public string Text { get; }

    public int Length { get; }

    internal bool IsId => Segments is [{ Placeholder.Converter: HoBtConverter or ObjectConverter }];

    internal bool IsHoBtId => Segments is [{ Placeholder.Converter: HoBtConverter }];

    internal bool IsPage => Segments is [{ Placeholder.Converter: PageConverter }];

    private List<Segment> Segments { get; }

    internal static bool IsFormat(string fieldType) => fieldType.Contains(Start);

    internal static MemoryFieldFormat Parse(string text)
    {
        var segments = new List<Segment>();

        List<Segment>? optional = null;

        var literal = new StringBuilder();

        void Flush()
        {
            if (literal.Length > 0)
            {
                (optional ?? segments).Add(new Segment(literal.ToString(), null, null));

                literal.Clear();
            }
        }

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (character == Start)
            {
                var end = text.IndexOf(End, index);

                if (end < 0)
                {
                    throw Refuse(text);
                }

                Flush();

                (optional ?? segments).Add(new Segment(null, ReadPlaceholder(text, text[(index + 1)..end]), null));

                index = end;
            }
            else if (character == OptionalStart && optional is null)
            {
                Flush();

                optional = [];
            }
            else if (character == OptionalEnd && optional is not null)
            {
                Flush();

                segments.Add(new Segment(null, null, optional));

                optional = null;
            }
            else
            {
                literal.Append(character);
            }
        }

        if (optional is not null)
        {
            throw Refuse(text);
        }

        Flush();

        return new MemoryFieldFormat(text, segments);
    }

    internal string GetText(EngineLayout layout, ulong value, SchemaProvider? schema = null)
    {
        var text = new StringBuilder();

        Append(text, Segments, layout, value, schema);

        return text.ToString();
    }

    internal (string Id, string? Name)? GetId(ulong value, SchemaProvider? schema)
        => Segments is [{ Placeholder: { Converter: HoBtConverter or ObjectConverter } placeholder }]
            ? (placeholder.GetId(value), placeholder.GetName(value, schema))
            : null;

    internal PageAddress? GetPage(ulong value)
        => Segments is [{ Placeholder: { Converter: PageConverter } placeholder }] ? ToPage((ulong)placeholder.Read(value)) : null;

    private static PageAddress ToPage(ulong value) => PageAddressParser.Parse(BitConverter.GetBytes(value));

    private static void Append(StringBuilder text, List<Segment> segments, EngineLayout layout, ulong value, SchemaProvider? schema)
    {
        foreach (var segment in segments)
        {
            if (segment.Literal is { } literal)
            {
                text.Append(literal);
            }
            else if (segment.Placeholder is { } placeholder)
            {
                text.Append(placeholder.GetText(layout, value, schema));
            }
            else if (segment.Optional is { } optional && optional.Exists(s => s.Placeholder?.Read(value) is not (0 or null)))
            {
                Append(text, optional, layout, value, schema);
            }
        }
    }

    private static int GetLength(List<Segment> segments)
        => segments.Select(s => s switch
                    {
                        { Placeholder: { } placeholder } => placeholder.Offset + ReaderSizes[placeholder.Reader],
                        { Optional: { } optional } => GetLength(optional),
                        _ => 0
                    })
                   .DefaultIfEmpty()
                   .Max();

    private static Placeholder ReadPlaceholder(string text, string placeholder)
    {
        var parts = placeholder.Split(PartSeparator, 3);

        if (parts.Length < 2
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var offset)
            || !ReaderSizes.ContainsKey(parts[1]))
        {
            throw Refuse(text);
        }

        var converter = parts.Length == 3 ? parts[2] : null;

        var start = converter?.IndexOf(ArgumentStart) ?? -1;

        var name = start >= 0 ? converter![..start] : converter;

        var argument = start >= 0 && converter![^1] == ArgumentEnd ? converter[(start + 1)..^1] : null;

        var type = name is EnumConverter or FlagsConverter ? FindEnum(argument) ?? throw Refuse(text) : null;

        if (name is not (null or EnumConverter or FlagsConverter or BitmapConverter or HexConverter or NegativeConverter
                         or LatchConverter or TypeInfoConverter or SqlTypeConverter or NamesConverter or HoBtConverter
                         or ObjectConverter or PageConverter))
        {
            throw Refuse(text);
        }

        var names = name == NamesConverter ? ReadNames(argument) ?? throw Refuse(text) : null;

        return new Placeholder(offset, parts[1], name, argument, type) { Names = names };
    }

    private static Dictionary<long, string>? ReadNames(string? argument)
    {
        if (argument is null)
        {
            return null;
        }

        var names = new Dictionary<long, string>();

        foreach (var pair in argument.Split(NameSeparator))
        {
            var parts = pair.Split(NameValueSeparator, 2);

            if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            names[value] = parts[1];
        }

        return names;
    }

    private static Type? FindEnum(string? name)
        => name is null
            ? null
            : AppDomain.CurrentDomain
                       .GetAssemblies()
                       .Select(a => a.GetType(name))
                       .FirstOrDefault(t => t is { IsEnum: true });

    private static string Humanise(string name)
    {
        var text = new StringBuilder();

        for (var index = 0; index < name.Length; index++)
        {
            if (index > 0 && char.IsUpper(name[index]) && !char.IsUpper(name[index - 1]))
            {
                text.Append(WordSeparator);
            }

            text.Append(name[index]);
        }

        return text.ToString();
    }

    public static string GetBitmapText(IEnumerable<byte> bytes) => string.Join(WordSeparator, bytes.Select(b => b.ToBinaryString()));

    private static string GetBitmapText(ulong value)
    {
        var count = Math.Max(1, (sizeof(ulong) * 8 - BitOperations.LeadingZeroCount(value) + 7) / 8);

        return GetBitmapText(BitConverter.GetBytes(value).Take(count));
    }

    private static string GetLatchText(EngineLayout.BufferLayout layout, ulong state)
    {
        var shared = BufferDescriptor.GetSharedCount(layout, state);

        var keep = BufferDescriptor.GetKeepCount(layout, state);

        var mode = BufferDescriptor.IsExclusive(layout, state)
            ? "Exclusive"
            : shared > 0
                ? GetCountText("Shared", shared)
                : null;

        if (keep > 0)
        {
            mode = mode is null ? GetCountText("Keep", keep) : $"{mode}, {GetCountText("Keep", keep)}";
        }

        mode ??= "Released";

        return BufferDescriptor.HasWaiters(layout, state) ? $"{mode}, Waiters" : mode;
    }

    private static string GetCountText(string mode, int count) => $"{mode} ({count})";

    private static InvalidDataException Refuse(string text) => new($"The field format is not valid: {text}");

    private sealed record Segment(string? Literal, Placeholder? Placeholder, List<Segment>? Optional);

    private sealed record Placeholder(int Offset, string Reader, string? Converter, string? Argument, Type? EnumType)
    {
        internal IReadOnlyDictionary<long, string>? Names { get; init; }

        private bool IsSigned => Reader is "sbyte" or "short" or "int" or "long";

        private bool IsDouble => Reader is "double";

        public long Read(ulong value)
        {
            var size = ReaderSizes[Reader];

            var raw = Offset >= sizeof(ulong) ? 0 : value >> (Offset * 8);

            var masked = size == sizeof(ulong) ? raw : raw & ((1UL << (size * 8)) - 1);

            return Reader switch
            {
                "sbyte" => (sbyte)masked,
                "short" => (short)masked,
                "int" => (int)masked,
                _ => (long)masked
            };
        }

        internal string GetText(EngineLayout layout, ulong value, SchemaProvider? schema)
        {
            var number = Read(value);

            var unsigned = (ulong)number;

            return Converter switch
            {
                EnumConverter => Enum.ToObject(EnumType!, number) is var item && Enum.IsDefined(EnumType!, item)
                    ? Humanise(item.ToString()!)
                    : $"{number}",
                FlagsConverter => GetFlagsText(unsigned),
                BitmapConverter => GetBitmapText(unsigned),
                HexConverter => $"{HexPrefix}{unsigned:X}",
                NegativeConverter => number < 0 ? $"{Argument}{-number}" : $"{number}",
                LatchConverter => GetLatchText(layout.Buffer, unsigned),
                TypeInfoConverter => SqlTypeInfo.Create(unsigned, 0).ToString(),
                SqlTypeConverter => SqlTypeHelpers.TryGetSqlType((byte)unsigned, out var sqlType)
                    ? $"{sqlType}"
                    : $"{HexPrefix}{unsigned:X2}",
                NamesConverter => Names!.TryGetValue(number, out var found) ? found : $"{number}",
                HoBtConverter or ObjectConverter => GetName(value, schema) is { } name ? $"{GetId(value)} ({name})" : GetId(value),
                PageConverter => ToPage(unsigned) is var page ? $"{page.FileId}:{page.PageId}" : string.Empty,
                _ => IsDouble
                    ? BitConverter.Int64BitsToDouble(number).ToString(CultureInfo.InvariantCulture)
                    : IsSigned ? $"{number}" : $"{unsigned}"
            };
        }

        internal string GetId(ulong value) => Converter == HoBtConverter ? $"{(ulong)Read(value)}" : $"{Read(value)}";

        internal string? GetName(ulong value, SchemaProvider? schema) => Converter switch
        {
            HoBtConverter => schema?.GetHoBt(Read(value))?.DisplayName,
            ObjectConverter => schema?.GetObjectName((int)Read(value)),
            _ => null
        };

        private string GetFlagsText(ulong value)
        {
            var names = Enum.GetValues(EnumType!)
                            .Cast<object>()
                            .Select(v => (Value: Convert.ToUInt64(v, CultureInfo.InvariantCulture), Name: v.ToString()!))
                            .Where(v => v.Value != 0 && (value & v.Value) == v.Value)
                            .Select(v => Humanise(v.Name))
                            .ToList();

            return names.Count > 0 ? string.Join(FlagSeparator, names) : NoneText;
        }
    }
}
