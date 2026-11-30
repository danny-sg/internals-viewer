using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Internals.Interfaces.Connections;
using InternalsViewer.Internals.Interfaces.Services.Loaders.Pages;
using InternalsViewer.Internals.Services.Loaders.Chains;
using InternalsViewer.Internals.Tests.Helpers;
using Moq;

namespace InternalsViewer.Internals.Tests.UnitTests.Services.Loaders.Chains;

[Trait("Category", "Unit")]
[Trait("Area", "Pages")]
public class AllocationChainServiceTests(ITestOutputHelper testOutput)
{
    [Theory]
    [InlineData(PageType.Gam, 2, 511232, 1022464)]
    [InlineData(PageType.Sgam, 3, 511233, 1022465)]
    [InlineData(PageType.Dcm, 6, 511238, 1022470)]
    [InlineData(PageType.Bcm, 7, 511239, 1022471)]
    public async Task LoadChain_Requests_The_Allocation_Page_Of_Each_Interval(PageType pageType,
                                                                              int first,
                                                                              int second,
                                                                              int third)
    {
        var requested = new List<PageAddress>();

        var pageService = new Mock<IPageService>();

        pageService.Setup(p => p.GetPage<AllocationPage>(It.IsAny<DatabaseSource>(),
                                                         It.IsAny<PageAddress>(),
                                                         It.IsAny<CancellationToken>(),
                                                         It.IsAny<bool>()))
                   .Returns((DatabaseSource _, PageAddress address, CancellationToken _, bool _) =>
                   {
                       requested.Add(address);

                       return Task.FromResult(new AllocationPage());
                   });

        var database = new DatabaseSource(new Mock<IConnectionType>().Object);

        database.Files.Add(new DatabaseFile(1) { Size = (AllocationPage.AllocationPageCount * 2) + 8 });

        var service = new AllocationChainService(TestLogger.GetLogger<AllocationChainService>(testOutput),
                                                 pageService.Object);

        var chain = await service.LoadChain(database, 1, pageType, CancellationToken.None);

        Assert.Equal(3, chain.Pages.Count);
        Assert.Equal([new PageAddress(1, first), new PageAddress(1, second), new PageAddress(1, third)], requested);
    }
}
