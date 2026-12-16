using System.Reflection.PortableExecutable;
using InternalsViewer.Query.FullTrace.Replay.Native;

namespace InternalsViewer.Query.FullTrace.Symbols;

internal static class FunctionRangeReader
{
    private const int EntrySize = 12;

    private const uint IndirectFlag = 1;

    private const int ChainFlag = 4;

    private const int FlagShift = 3;

    private const int CodesOffset = 4;

    private const int CodeSize = 2;

    private const int MaximumChainDepth = 32;

    public static FunctionRange[] Read(string path, SymbolTable table)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        using var stream = File.OpenRead(path);

        using var reader = new PEReader(stream);

        if (reader.PEHeaders.PEHeader?.ExceptionTableDirectory is not { Size: > 0 } directory)
        {
            return [];
        }

        var entries = reader.GetSectionData(directory.RelativeVirtualAddress).GetReader(0, directory.Size);

        var ranges = new FunctionRange[directory.Size / EntrySize];

        for (var index = 0; index < ranges.Length; index++)
        {
            var begin = entries.ReadUInt32();

            var end = entries.ReadUInt32();

            var function = GetFunctionStart(reader, begin, entries.ReadUInt32());

            ranges[index] = new FunctionRange(begin, end, table.FindFunction(function) is null ? 0 : function);
        }

        Array.Sort(ranges, static (left, right) => left.Begin.CompareTo(right.Begin));

        return ranges;
    }

    private static uint GetFunctionStart(PEReader reader, uint begin, uint unwind)
    {
        for (var depth = 0; depth < MaximumChainDepth; depth++)
        {
            if ((unwind & IndirectFlag) != 0)
            {
                var entry = reader.GetSectionData((int)(unwind & ~IndirectFlag)).GetReader();

                begin = entry.ReadUInt32();

                entry.ReadUInt32();

                unwind = entry.ReadUInt32();

                continue;
            }

            var info = reader.GetSectionData((int)unwind).GetReader();

            var flags = info.ReadByte() >> FlagShift;

            if ((flags & ChainFlag) == 0)
            {
                return begin;
            }

            info.ReadByte();

            var codes = info.ReadByte();

            info.Offset = CodesOffset + ((codes + 1) & ~1) * CodeSize;

            begin = info.ReadUInt32();

            info.ReadUInt32();

            unwind = info.ReadUInt32();
        }

        return begin;
    }
}
