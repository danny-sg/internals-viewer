using InternalsViewer.Connection.BackupFile.Mtf;
using InternalsViewer.Connection.BackupFile.Mtf.Blocks;
using Xunit.Abstractions;

namespace InternalsViewer.Connection.BackupFile.IntegrationTests.Mtf.Blocks;

[Trait("Category", "Integration")]
public class MtfBlockLoaderTests(ITestOutputHelper testOutput)
{
    private const string CompressedBackupPath = @"C:\Temp\AdventureWorks2025.bak";

    private const string WideWorldImportersBackupPath = @"C:\Temp\TestBackups\WideWorldImporters_Uncompressed.bak";

    public ITestOutputHelper TestOutput { get; } = testOutput;

    [RequiresFileFact(WideWorldImportersBackupPath)]
    public void Unknown_Sections_Are_Skipped_And_Load_Continues_To_End_Of_Set()
    {
        var loader = new MtfBlockLoader(TestLogger.GetLogger<MtfBlockLoader>(TestOutput), WideWorldImportersBackupPath);

        try
        {
            var blocks = loader.Load();

            var blockTypes = blocks.Select(b => b.BlockType).ToList();

            TestOutput.WriteLine(string.Join(", ", blockTypes));

            Assert.Contains(BlockType.MSDA, blockTypes);
            Assert.Contains(BlockType.MSTL, blockTypes);
            Assert.Equal(BlockType.EndOfSet, blockTypes.Last());
        }
        finally
        {
            loader.Reader.Dispose();
        }
    }

    [RequiresFileFact(CompressedBackupPath)]
    public void Real_Compressed_Backup_Throws_NotSupportedException()
    {
        var loader = new MtfBlockLoader(TestLogger.GetLogger<MtfBlockLoader>(TestOutput), CompressedBackupPath);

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
}
