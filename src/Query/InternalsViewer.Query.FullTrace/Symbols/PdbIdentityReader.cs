using System.Buffers.Binary;
using System.Numerics;

namespace InternalsViewer.Query.FullTrace.Symbols;

/// <summary>
/// Reads Symbol Id (GUID + Age) of an MSF 7.00 PDB file
/// </summary>
/// <remarks>
/// The Symbol Id is the folder name a symbol server stores the PDB under, and is checked against the module Id before a downloaded PDB is
/// cached.
///
/// The header is read:
///
///  - Super block: the MSF 7.00 signature, block size, stream directory size and the block that lists the directory's blocks
///  - Stream directory: the size of each stream and the blocks it occupies
///  - PDB info stream (stream 1): the GUID
///  - DBI stream (stream 3): Age
///
/// Age is read from the DBI stream rather than the PDB info stream. The info stream age goes up each time the PDB is rewritten after it is
/// linked, such as when it is stripped to public symbols, so it is often higher than the age in the executable. The DBI age matches the
/// executable, and is the one the symbol server uses.
///
/// A file that is not an MSF 7.00 PDB, or has no PDB info or DBI stream, throws InvalidDataException.
/// </remarks>
internal static class PdbIdentityReader
{
    private const int SuperBlockSize = 56;

    private const int BlockSizeOffset = 32;

    private const int DirectorySizeOffset = 44;

    private const int BlockMapOffset = 52;

    private const int MinimumBlockSize = 512;

    private const int PdbInfoStream = 1;

    private const int GuidOffset = 12;

    private const int GuidSize = 16;

    private const int DebugInfoStream = 3;

    private const int DebugInfoAgeOffset = 8;

    private const uint NilStreamSize = uint.MaxValue;

    private static ReadOnlySpan<byte> Magic => "Microsoft C/C++ MSF 7.00\r\n\u001ADS\0\0\0"u8;

    public static string GetSymbolId(string path)
    {
        using var file = File.OpenRead(path);

        var superBlock = Read(file, 0, SuperBlockSize);

        var blockSize = BinaryPrimitives.ReadInt32LittleEndian(superBlock.AsSpan(BlockSizeOffset));

        var directorySize = BinaryPrimitives.ReadInt32LittleEndian(superBlock.AsSpan(DirectorySizeOffset));

        if (!superBlock.AsSpan(0, Magic.Length).SequenceEqual(Magic)
            || blockSize < MinimumBlockSize
            || !BitOperations.IsPow2(blockSize)
            || directorySize < sizeof(uint)
            || directorySize > file.Length)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} is not an MSF 7.00 PDB");
        }

        var directory = ReadDirectory(file, blockSize, directorySize, ReadUInt32(superBlock, BlockMapOffset));

        var pdbInfo = ReadStreamStart(file, blockSize, directory, PdbInfoStream, GuidOffset + GuidSize);

        var debugInfo = ReadStreamStart(file, blockSize, directory, DebugInfoStream, DebugInfoAgeOffset + sizeof(uint));

        var guid = new Guid(pdbInfo.AsSpan(GuidOffset, GuidSize));

        var age = (int)ReadUInt32(debugInfo, DebugInfoAgeOffset);

        return SymbolDownloader.GetSymbolId(guid.ToString(), age);
    }

    private static byte[] ReadDirectory(FileStream file, int blockSize, int directorySize, uint blockMapBlock)
    {
        var blockCount = (int)GetBlockCount(directorySize, blockSize);

        var blockMap = Read(file, blockMapBlock * blockSize, blockCount * sizeof(uint));

        var directory = new byte[directorySize];

        for (var index = 0; index < blockCount; index++)
        {
            var start = index * blockSize;

            file.Position = ReadUInt32(blockMap, index * sizeof(uint)) * blockSize;

            file.ReadExactly(directory.AsSpan(start, Math.Min(blockSize, directorySize - start)));
        }

        return directory;
    }

    private static byte[] ReadStreamStart(FileStream file, int blockSize, byte[] directory, int stream, int length)
    {
        var streamCount = ReadUInt32(directory, 0);

        var blockListOffset = sizeof(uint) * (1L + streamCount);

        if (stream >= streamCount || blockListOffset > directory.Length)
        {
            throw new InvalidDataException($"The PDB has no stream {stream}");
        }

        for (var index = 0; index < stream; index++)
        {
            blockListOffset += GetBlockCount(GetStreamSize(directory, index), blockSize) * sizeof(uint);
        }

        if (GetStreamSize(directory, stream) < length || blockListOffset + sizeof(uint) > directory.Length)
        {
            throw new InvalidDataException($"Stream {stream} of the PDB is too short");
        }

        return Read(file, ReadUInt32(directory, (int)blockListOffset) * blockSize, length);
    }

    private static long GetStreamSize(byte[] directory, int stream)
        => ReadUInt32(directory, sizeof(uint) * (1 + stream)) is var size and not NilStreamSize ? size : 0;

    private static long GetBlockCount(long size, int blockSize) => (size + blockSize - 1) / blockSize;

    private static uint ReadUInt32(byte[] buffer, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(offset));

    private static byte[] Read(FileStream file, long position, int length)
    {
        var buffer = new byte[length];

        file.Position = position;

        file.ReadExactly(buffer);

        return buffer;
    }
}
