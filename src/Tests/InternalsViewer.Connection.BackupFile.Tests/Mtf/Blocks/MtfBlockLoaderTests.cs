using Xunit.Abstractions;
using InternalsViewer.Connection.BackupFile.Mtf.Blocks;

namespace InternalsViewer.Connection.BackupFile.Tests.Mtf.Blocks;

[Trait("Category", "Unit")]
public class MtfBlockLoaderTests(ITestOutputHelper testOutput) : IDisposable
{
    private readonly List<string> tempFiles = [];

    public ITestOutputHelper TestOutput { get; } = testOutput;

    public void Dispose()
    {
        foreach (var file in tempFiles)
        {
            File.Delete(file);
        }
    }

    private string CreateTempFile(byte[] content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.bak");

        File.WriteAllBytes(path, content);

        tempFiles.Add(path);

        return path;
    }

    [Fact]
    public void Compressed_Backup_Signature_Throws_NotSupportedException()
    {
        var path = CreateTempFile([.."MSSQLBAK"u8, ..new byte[100]]);

        var loader = new MtfBlockLoader(TestLogger.GetLogger<MtfBlockLoader>(TestOutput), path);

        try
        {
            var exception = Assert.Throws<NotSupportedException>(() => loader.Load());

            Assert.Contains("compressed", exception.Message);
        }
        finally
        {
            loader.Reader.Dispose();
        }
    }

    [Fact]
    public void Non_Backup_File_Throws_InvalidDataException()
    {
        var path = CreateTempFile([.."This is not a backup file"u8]);

        var loader = new MtfBlockLoader(TestLogger.GetLogger<MtfBlockLoader>(TestOutput), path);

        try
        {
            Assert.Throws<InvalidDataException>(() => loader.Load());
        }
        finally
        {
            loader.Reader.Dispose();
        }
    }

}
