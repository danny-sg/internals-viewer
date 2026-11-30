using InternalsViewer.Internals.Engine.Pages.Enums;

namespace InternalsViewer.Internals.Engine.Pages;

/// <summary>
/// Allocation Page containing an allocation bitmap (IAM, GAM, SGAM, DCM, BCM)
/// </summary>
/// <remarks>
/// Allocation Pages are used to track the allocation of pages and extents within a database file
/// </remarks>
public class AllocationPage : Page
{
    /// <summary>
    /// Interval between allocation pages
    /// </summary>
    /// <remarks>
    /// 1 bit per extent representing allocation status of the extent. Page covers 63,904 extents.
    /// 
    /// 63,904 bits = 7,988 bytes = 1 page (8,192 bytes) less page header/overhead.
    /// </remarks>
    public const int AllocationExtentInterval = 63904;

    /// <summary>
    /// Pages covered by 63,904 = 63,904 * 8 = 511,232 pages
    /// </summary>
    public const int AllocationPageCount = AllocationExtentInterval * 8;

    public const int AllocationMapBytes = AllocationExtentInterval / 8;

    public const int AllocationArrayOffset = 194;

    public const int SinglePageSlotOffset = 142;

    public const int SlotCount = 8;

    public const int FirstGamPage = 2;

    public const int FirstSgamPage = 3;

    public const int FirstDcmPage = 6;

    public const int FirstBcmPage = 7;

    /// <summary>
    /// Page id of the GAM, SGAM, DCM or BCM page for an allocation interval
    /// </summary>
    public static int GetPageId(PageType pageType, int interval)
    {
        return pageType switch
        {
            PageType.Gam => interval == 0 ? FirstGamPage : interval * AllocationPageCount,
            PageType.Sgam => interval == 0 ? FirstSgamPage : (interval * AllocationPageCount) + 1,
            PageType.Dcm => (interval * AllocationPageCount) + FirstDcmPage,
            PageType.Bcm => (interval * AllocationPageCount) + FirstBcmPage,
            _ => throw new ArgumentOutOfRangeException(nameof(pageType), pageType, "Page type is not a database allocation page")
        };
    }

    /// <summary>
    /// Allocation bitmap
    /// </summary>
    /// <remarks>
    /// Packed into bytes to save space
    /// </remarks>
    public byte[] AllocationMap { get; } = new byte[AllocationMapBytes];
}