using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols;

[Trait("Category", "Unit")]
public class FunctionRangeReaderTests
{
    private const int Named = 0x100;

    private const int Unnamed = 0x140;

    private const int OtherNamed = 0x160;

    private const int Chained = 0x180;

    private const int Indirect = 0x1A0;

    private const int BlockSize = 0x10;

    private const int NamedUnwind = 0x200;

    private const int ChainedUnwind = 0x210;

    private const int UnnamedUnwind = 0x230;

    private const int SectionSize = 0x400;

    [Fact]
    public void A_Block_Chained_To_A_Named_Function_Belongs_To_That_Function()
    {
        var (ranges, section) = Read();

        Assert.Equal(section + Named, ranges.Single(r => r.Begin == section + Chained).Function);
        Assert.Equal(section + Named, ranges.Single(r => r.Begin == section + Indirect).Function);
    }

    [Fact]
    public void Code_No_Symbol_Names_Belongs_To_No_Function()
    {
        var (ranges, section) = Read();

        Assert.Equal(0ul, ranges.Single(r => r.Begin == section + Unnamed).Function);
        Assert.Equal(section + OtherNamed, ranges.Single(r => r.Begin == section + OtherNamed).Function);
    }

    [Fact]
    public void Ranges_Are_In_Address_Order()
    {
        var (ranges, section) = Read();

        Assert.Equal([section + Named, section + Unnamed, section + OtherNamed, section + Chained, section + Indirect],
                     ranges.Select(r => r.Begin));
        Assert.All(ranges, r => Assert.Equal(r.Begin + BlockSize, r.End));
    }

    [Fact]
    public void A_Missing_File_Has_No_Ranges()
        => Assert.Empty(FunctionRangeReader.Read(@"Z:\missing\module.dll", new SymbolTable.Builder().Build()));

    private static (FunctionRange[] Ranges, ulong Section) Read()
    {
        var path = Path.GetTempFileName();

        try
        {
            var image = new UnwindImage();

            var output = new BlobBuilder();

            image.Serialize(output);

            File.WriteAllBytes(path, output.ToArray());

            var symbols = new SymbolTable.Builder();

            symbols.Add((uint)(image.SectionStart + Named), true, "Alpha", "Alpha(void)", "?Alpha@@YAXXZ");
            symbols.Add((uint)(image.SectionStart + OtherNamed), true, "Beta", "Beta(void)", "?Beta@@YAXXZ");

            return (FunctionRangeReader.Read(path, symbols.Build()), (ulong)image.SectionStart);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class UnwindImage() : PEBuilder(new PEHeaderBuilder(Machine.Amd64, imageCharacteristics: Characteristics.Dll), null)
    {
        private const int EntrySize = 12;

        private const byte Version = 1;

        private const byte ChainFlag = 4 << 3;

        private static readonly byte[] UnwindInfo = [Version, 0, 0, 0];

        private static readonly byte[] ChainedUnwindInfo = [Version | ChainFlag, 0, 1, 0, 0, 0, 0, 0];

        public int SectionStart { get; private set; }

        protected override ImmutableArray<Section> CreateSections()
            => [new Section(".text", SectionCharacteristics.ContainsCode | SectionCharacteristics.MemRead)];

        protected override BlobBuilder SerializeSection(string name, SectionLocation location)
        {
            SectionStart = location.RelativeVirtualAddress;

            var content = new byte[SectionSize];

            var writer = new BlobWriter(content);

            WriteEntry(ref writer, Unnamed, UnnamedUnwind);
            WriteEntry(ref writer, Named, NamedUnwind);
            WriteEntry(ref writer, Chained, ChainedUnwind);
            WriteEntry(ref writer, Indirect, (SectionStart + EntrySize) | 1);
            WriteEntry(ref writer, OtherNamed, UnnamedUnwind);

            writer.Offset = NamedUnwind;
            writer.WriteBytes(UnwindInfo);

            writer.Offset = ChainedUnwind;
            writer.WriteBytes(ChainedUnwindInfo);
            WriteEntry(ref writer, Named, NamedUnwind);

            writer.Offset = UnnamedUnwind;
            writer.WriteBytes(UnwindInfo);

            var blob = new BlobBuilder();

            blob.WriteBytes(content);

            return blob;
        }

        protected override PEDirectoriesBuilder GetDirectories()
            => new() { ExceptionTable = new DirectoryEntry(SectionStart, EntrySize * 5) };

        private void WriteEntry(ref BlobWriter writer, int begin, int unwind)
        {
            writer.WriteUInt32((uint)(SectionStart + begin));
            writer.WriteUInt32((uint)(SectionStart + begin + BlockSize));
            writer.WriteUInt32((uint)((unwind & 1) != 0 ? unwind : SectionStart + unwind));
        }
    }
}
