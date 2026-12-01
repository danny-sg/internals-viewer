using InternalsViewer.Internals.Connections.File;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Internals.Readers.Pages;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Internals.IntegrationTests.Readers.Pages;

[Collection(nameof(AllocationCollection))]
public class QueryPageReaderTests(ITestOutputHelper testOutputHelper)
{
    public ITestOutputHelper TestOutputHelper { get; set; } = testOutputHelper;

    private const string MdfPath = "./IntegrationTests/Test Data/TestDatabase.mdf";

    private const string AllocationDatabaseName = "master";

    private const int AllocationPageCount = 32;

    private const long MaximumBytesPerPage = 8_192;

    [RequiresConnectionStringFact("local")]
    public async Task Can_Read_Database_Page()
    {
        var connectionString = ConnectionStringHelper.GetConnectionString("local");

        var reader = new QueryPageReader(NullLogger<QueryPageReader>.Instance, connectionString);

        var result = await reader.Read("TestDatabase", new PageAddress(1, 1), CancellationToken.None);

        Assert.NotNull(result);
    }

    [RequiresConnectionStringFact("local")]
    public async Task Reading_A_Page_Stays_Within_Its_Allocation_Budget()
    {
        var connectionString = ConnectionStringHelper.GetConnectionString("local");

        var reader = new QueryPageReader(NullLogger<QueryPageReader>.Instance, connectionString);

        var buffer = new byte[PageData.Size];

        await ReadPages(reader, buffer);

        var before = GC.GetTotalAllocatedBytes(precise: true);

        await ReadPages(reader, buffer);

        var bytesPerPage = (GC.GetTotalAllocatedBytes(precise: true) - before) / AllocationPageCount;

        TestOutputHelper.WriteLine($"Allocated {bytesPerPage:N0} bytes per page");

        Assert.InRange(bytesPerPage, 0, MaximumBytesPerPage);
    }

    [RequiresFileFact(MdfPath)]
    public async Task Can_Read_Mdf_Page()
    {
        var service = ServiceHelper.CreatePageService(TestOutputHelper);

        var connection = new FileConnectionFactory().Create(c => c.Filename = "./IntegrationTests/Test Data/TestDatabase.mdf");

        var result = await service.GetPage(new DatabaseSource(connection),
                                           new PageAddress(1, 9),
                                           CancellationToken.None);

        Assert.Equal(PageType.Boot, result.PageHeader.PageType);
    }

    private static async Task ReadPages(QueryPageReader reader, byte[] buffer)
    {
        for (var page = 0; page < AllocationPageCount; page++)
        {
            await reader.ReadInto(AllocationDatabaseName, new PageAddress(1, page), buffer, CancellationToken.None);
        }
    }
}