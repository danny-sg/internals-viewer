using System.Buffers.Binary;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.Symbols.Categories;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class KnownValueMatcher
{
    public const int WideSize = sizeof(ulong);

    public const int NarrowSize = sizeof(uint);

    public const int PageSize = sizeof(uint) + sizeof(ushort);

    private const int FileShift = 32;

    public KnownValueMatcher(IReadOnlyList<KnownValue> values, Func<ulong, bool> isAddress)
    {
        IsAddress = isAddress;

        foreach (var value in values)
        {
            var entry = new KnownEntry(value, GlobPattern.Parse(value.ClassPattern));

            switch (value.ValueType)
            {
                case KnownValueType.Number:
                    Add(Wide, value.Number, entry);

                    if (value.Number <= uint.MaxValue)
                    {
                        Add(Narrow, value.Number, entry);
                    }

                    break;

                case KnownValueType.Page:
                    Add(Pages, value.Number, entry);
                    break;

                case KnownValueType.Text:
                    Texts.Add(entry);
                    break;

                case KnownValueType.Double:
                    var (low, high) = value.GetRange();

                    Doubles.Add(new DoubleEntry(low, high, entry));
                    break;
            }
        }
    }

    public bool IsEmpty => Wide.Count == 0 && Pages.Count == 0 && Texts.Count == 0 && Doubles.Count == 0;

    private Func<ulong, bool> IsAddress { get; }

    private Dictionary<ulong, List<KnownEntry>> Wide { get; } = [];

    private Dictionary<ulong, List<KnownEntry>> Narrow { get; } = [];

    private Dictionary<ulong, List<KnownEntry>> Pages { get; } = [];

    private List<KnownEntry> Texts { get; } = [];

    private List<DoubleEntry> Doubles { get; } = [];

    public static ulong Read(ReadOnlySpan<byte> data, int offset, int size) => size switch
    {
        WideSize => BinaryPrimitives.ReadUInt64LittleEndian(data[offset..]),
        PageSize => BinaryPrimitives.ReadUInt32LittleEndian(data[offset..])
                    | (ulong)BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + NarrowSize)..]) << FileShift,
        _ => BinaryPrimitives.ReadUInt32LittleEndian(data[offset..])
    };

    public static bool IsKnown(ReadOnlySpan<bool> known, int offset, int size)
        => offset + size <= known.Length && !known.Slice(offset, size).Contains(false);

    public void Match(string className,
                      string structure,
                      ReadOnlySpan<byte> data,
                      ReadOnlySpan<bool> known,
                      int offset,
                      List<(int Size, KnownValue Value)> matches)
    {
        ulong? wide = null;

        if (offset % WideSize == 0 && IsKnown(known, offset, WideSize))
        {
            wide = Read(data, offset, WideSize);

            AddMatches(Wide, wide.Value, className, structure, WideSize, matches);

            AddDoubleMatches(wide.Value, className, structure, matches);
        }

        if (IsUpperHalfOfAddress(data, known, offset))
        {
            return;
        }

        if (IsKnown(known, offset, NarrowSize) && Read(data, offset, NarrowSize) is var narrow && wide != narrow)
        {
            AddMatches(Narrow, narrow, className, structure, NarrowSize, matches);
        }

        if (Pages.Count > 0 && IsKnown(known, offset, PageSize))
        {
            AddMatches(Pages, Read(data, offset, PageSize), className, structure, PageSize, matches);
        }
    }

    public void MatchText(string className, string structure, string text, List<(int Size, KnownValue Value)> matches)
    {
        foreach (var entry in Texts)
        {
            if (IsFor(entry, className, structure) && text.StartsWith(entry.Value.Text!, StringComparison.Ordinal))
            {
                matches.Add((WideSize, entry.Value));
            }
        }
    }

    private bool IsUpperHalfOfAddress(ReadOnlySpan<byte> data, ReadOnlySpan<bool> known, int offset)
    {
        var slot = offset - NarrowSize;

        return offset % WideSize == NarrowSize && IsKnown(known, slot, WideSize) && IsAddress(Read(data, slot, WideSize));
    }

    private static void Add(Dictionary<ulong, List<KnownEntry>> entries, ulong key, KnownEntry entry)
    {
        if (!entries.TryGetValue(key, out var list))
        {
            list = [];

            entries[key] = list;
        }

        list.Add(entry);
    }

    private static void AddMatches(Dictionary<ulong, List<KnownEntry>> entries,
                                   ulong value,
                                   string className,
                                   string structure,
                                   int size,
                                   List<(int Size, KnownValue Value)> matches)
    {
        if (!entries.TryGetValue(value, out var list))
        {
            return;
        }

        foreach (var entry in list)
        {
            if (IsFor(entry, className, structure))
            {
                matches.Add((size, entry.Value));
            }
        }
    }

    private void AddDoubleMatches(ulong bits, string className, string structure, List<(int Size, KnownValue Value)> matches)
    {
        if (Doubles.Count == 0)
        {
            return;
        }

        var value = BitConverter.UInt64BitsToDouble(bits);

        if (!double.IsNormal(value))
        {
            return;
        }

        foreach (var entry in Doubles)
        {
            if (value >= entry.Low && value <= entry.High && IsFor(entry.Entry, className, structure))
            {
                matches.Add((WideSize, entry.Entry.Value));
            }
        }
    }

    private static bool IsFor(KnownEntry entry, string className, string structure)
        => entry.Class.IsAny || entry.Class.Matches(className) || entry.Class.Matches(structure);

    private sealed record KnownEntry(KnownValue Value, GlobPattern Class);

    private sealed record DoubleEntry(double Low, double High, KnownEntry Entry);
}
