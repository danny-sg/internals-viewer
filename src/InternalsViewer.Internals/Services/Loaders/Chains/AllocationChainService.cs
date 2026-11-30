using System.Threading;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Allocation;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Internals.Interfaces.Services.Loaders.Chains;
using InternalsViewer.Internals.Interfaces.Services.Loaders.Pages;

namespace InternalsViewer.Internals.Services.Loaders.Chains;

/// <summary>
/// Service responsible for building allocation chains
/// </summary>
/// <remarks>
/// GAM/SGAM/DCM/BCM pages are fixed length bitmaps of extent coverage of around 4GB. Pages are chained based on the
/// GAM interval and file size. The number of pages is derived from the size of the file divided by the GAM interval. 
/// 
/// The GAM interval is sometimes described as 64,000 extents. It is actually 63,904 extents. 
/// 
///  Page header - 96 bytes
///  Bitmap size - 7,988 bytes (63,904 bits)
///  Unused      - 108 bytes
/// </remarks>
public sealed class AllocationChainService(ILogger<AllocationChainService> logger, IPageService pageService)
    : IAllocationChainService
{
    public ILogger<AllocationChainService> Logger { get; } = logger;

    public async Task<AllocationChain> LoadChain(DatabaseSource database, 
                                                 short fileId, 
                                                 PageType pageType, 
                                                 CancellationToken cancellationToken)
    {
        if (pageType is not (PageType.Gam or PageType.Sgam or PageType.Dcm or PageType.Bcm))
        {
            throw new InvalidOperationException("Page type is not a database allocation page");
        }

        var startPageAddress = new PageAddress(fileId, AllocationPage.GetPageId(pageType, 0));

        Logger.LogDebug("Loading allocation chain ({Type}) starting at {PageAddress}", pageType, startPageAddress);

        return await LoadChain(database, startPageAddress, pageType, cancellationToken);
    }

    /// <summary>
    /// Load a Chain from a start page address
    /// </summary>
    public async Task<AllocationChain> LoadChain(DatabaseSource database,
                                                 PageAddress startPageAddress,
                                                 CancellationToken cancellationToken)
    {
        var pageType = startPageAddress.PageId switch
        {
            AllocationPage.FirstGamPage => PageType.Gam,
            AllocationPage.FirstSgamPage => PageType.Sgam,
            AllocationPage.FirstDcmPage => PageType.Dcm,
            AllocationPage.FirstBcmPage => PageType.Bcm,
            _ => throw new InvalidOperationException("Page is not the first page of an allocation chain")
        };

        return await LoadChain(database, startPageAddress, pageType, cancellationToken);
    }

    private async Task<AllocationChain> LoadChain(DatabaseSource database,
                                                  PageAddress startPageAddress,
                                                  PageType pageType,
                                                  CancellationToken cancellationToken)
    {
        var allocation = new AllocationChain
        {
            FileId = startPageAddress.FileId
        };

        var pageCount = database.GetFilePageCount(startPageAddress.FileId);

        // File page count in terms of extents
        var extentCount = pageCount / 8;

        // Number of allocation pages that cover the extent count
        var allocationPageCount = (int)Math.Ceiling(extentCount
                                                    / (decimal)AllocationPage.AllocationExtentInterval);

        Logger.LogDebug(
            "Allocation Count: {AllocationCount} ⌈Extent Count / Allocation Internal⌉ = ⌈{Count} / {Interval}⌉",
            allocationPageCount,
            extentCount,
            AllocationPage.AllocationExtentInterval);

        for (var i = 0; i < allocationPageCount; i++)
        {
            var address = new PageAddress(startPageAddress.FileId, AllocationPage.GetPageId(pageType, i));

            Logger.LogDebug("Page {Index}: {PageAddress}", i, address);

            try
            {
                var page = await pageService.GetPage<AllocationPage>(database, address, cancellationToken);

                allocation.Pages.Add(page);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error loading allocation page - {PageAddress}", address);
            }
        }

        return allocation;
    }
}