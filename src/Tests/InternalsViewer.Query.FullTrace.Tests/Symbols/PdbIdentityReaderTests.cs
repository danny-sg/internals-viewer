using System.Buffers.Binary;
using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols;

[Trait("Category", "Unit")]
public class PdbIdentityReaderTests
{
    private const string SymbolCache = @"C:\Symbols";

    private const int BlockSize = 512;

    [Fact]
    public void The_Symbol_Id_Takes_The_Age_From_The_Debug_Info_Stream()
    {
        var path = WritePdb(new Guid("443e516b-95f8-4b05-ac2d-73655ee4f524"), pdbInfoAge: 3, debugInfoAge: 1);

        try
        {
            Assert.Equal("443E516B95F84B05AC2D73655EE4F5241", PdbIdentityReader.GetSymbolId(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_File_That_Is_Not_A_Pdb_Is_Rejected()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdb");

        File.WriteAllBytes(path, new byte[BlockSize]);

        try
        {
            Assert.Throws<InvalidDataException>(() => PdbIdentityReader.GetSymbolId(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Every_Pdb_In_The_Symbol_Cache_Matches_Its_Folder()
    {
        if (!Directory.Exists(SymbolCache))
        {
            return;
        }

        List<string> mismatches = [];

        foreach (var folder in Directory.EnumerateDirectories(SymbolCache))
        {
            var pdb = Path.GetFileName(folder);

            foreach (var identity in Directory.EnumerateDirectories(folder))
            {
                var path = Path.Combine(identity, pdb);

                if (!IsMsf(path))
                {
                    continue;
                }

                var symbolId = PdbIdentityReader.GetSymbolId(path);

                if (!string.Equals(symbolId, Path.GetFileName(identity), StringComparison.OrdinalIgnoreCase))
                {
                    mismatches.Add($"{path} is {symbolId}");
                }
            }
        }

        Assert.Empty(mismatches);
    }

    private static bool IsMsf(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        using var file = File.OpenRead(path);

        Span<byte> start = stackalloc byte[24];

        return file.Read(start) == start.Length && start.SequenceEqual("Microsoft C/C++ MSF 7.00"u8);
    }

    private static string WritePdb(Guid guid, uint pdbInfoAge, uint debugInfoAge)
    {
        var pdb = new byte[BlockSize * 5];

        var span = pdb.AsSpan();

        uint[] directory = [4, 0, 28, 0, 12, 3, 4];

        "Microsoft C/C++ MSF 7.00\r\n\u001ADS\0\0\0"u8.CopyTo(span);

        BinaryPrimitives.WriteInt32LittleEndian(span[32..], BlockSize);

        BinaryPrimitives.WriteInt32LittleEndian(span[40..], 5);

        BinaryPrimitives.WriteInt32LittleEndian(span[44..], directory.Length * sizeof(uint));

        BinaryPrimitives.WriteInt32LittleEndian(span[52..], 1);

        BinaryPrimitives.WriteInt32LittleEndian(span[BlockSize..], 2);

        for (var index = 0; index < directory.Length; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(span[(BlockSize * 2 + index * sizeof(uint))..], directory[index]);
        }

        BinaryPrimitives.WriteUInt32LittleEndian(span[(BlockSize * 3)..], 20000404);

        BinaryPrimitives.WriteUInt32LittleEndian(span[(BlockSize * 3 + 8)..], pdbInfoAge);

        guid.TryWriteBytes(span[(BlockSize * 3 + 12)..]);

        BinaryPrimitives.WriteInt32LittleEndian(span[(BlockSize * 4)..], -1);

        BinaryPrimitives.WriteUInt32LittleEndian(span[(BlockSize * 4 + 4)..], 19990903);

        BinaryPrimitives.WriteUInt32LittleEndian(span[(BlockSize * 4 + 8)..], debugInfoAge);

        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdb");

        File.WriteAllBytes(path, pdb);

        return path;
    }
}
