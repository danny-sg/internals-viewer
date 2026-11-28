using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Allocation;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.UI.App.ViewModels.Allocation;
using InternalsViewer.UI.App.ViewModels.Page;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.UI.App.Tests.ViewModels.Allocation;

[Trait("Category", "Unit")]
[Trait("Area", "Allocation")]
public class PageDisplayBuilderAllocationTests
{
    private static PageDisplayBuilder Builder() => new(NullLogger.Instance, null!);

    // IAM page stored in file 2, tracking the second interval of file 1
    private static IamPage IamPageForSecondInterval()
    {
        var page = new IamPage
        {
            PageAddress = new PageAddress(2, 100),
            StartPage = new PageAddress(1, AllocationPage.AllocationPageCount)
        };

        // First extent of the interval
        page.AllocationMap[0] = 1;

        // Last extent of the interval
        page.AllocationMap[AllocationPage.AllocationMapBytes - 1] = 0x80;

        return page;
    }

    [Fact]
    public void Iam_Layer_Reads_Extents_From_The_Start_Of_The_Map_For_A_Later_Interval()
    {
        var page = IamPageForSecondInterval();

        var display = Builder().Build(page, null, page.PageAddress);

        var chain = Assert.Single(display.AllocationLayer!.AllocationChains);

        var last = AllocationPage.AllocationExtentInterval - 1;

        Assert.True(chain.IsExtentAllocated(0, 1, false));
        Assert.False(chain.IsExtentAllocated(1, 1, false));
        Assert.True(chain.IsExtentAllocated(last, 1, false));
    }

    [Fact]
    public void Iam_Layer_Uses_The_Start_Page_File_Not_The_File_The_Iam_Is_Stored_In()
    {
        var page = IamPageForSecondInterval();

        var display = Builder().Build(page, null, page.PageAddress);

        var chain = Assert.Single(display.AllocationLayer!.AllocationChains);

        Assert.Equal((short?)1, display.AllocationFileId);
        Assert.True(chain.IsExtentAllocated(0, 1, false));
        Assert.False(chain.IsExtentAllocated(0, 2, false));
    }

    [Fact]
    public void Iam_Display_Sets_The_Interval_Start_Page()
    {
        var page = IamPageForSecondInterval();

        var display = Builder().Build(page, null, page.PageAddress);

        Assert.Equal(AllocationPage.AllocationPageCount, display.AllocationStartPage);
    }

    [Fact]
    public void Iam_Display_For_The_First_Interval_Resets_The_Start_Page_To_Zero()
    {
        var page = new IamPage
        {
            PageAddress = new PageAddress(1, 100),
            StartPage = new PageAddress(1, 0)
        };

        var display = Builder().Build(page, null, page.PageAddress);

        Assert.Equal(0, display.AllocationStartPage);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(7, 0)]
    [InlineData(AllocationPage.AllocationPageCount, AllocationPage.AllocationPageCount)]
    [InlineData(AllocationPage.AllocationPageCount + 6, AllocationPage.AllocationPageCount)]
    [InlineData((AllocationPage.AllocationPageCount * 2) + 7, AllocationPage.AllocationPageCount * 2)]
    public void Interval_Start_Page_Is_The_First_Page_Of_The_Allocation_Interval(int pageId, int expected)
    {
        Assert.Equal(expected, PageDisplayBuilder.GetIntervalStartPage(pageId));
    }

    [Fact]
    public void Allocation_Layer_Of_A_Later_Interval_Reads_Its_Own_Map()
    {
        var page = new AllocationPage { PageAddress = new PageAddress(1, AllocationPage.AllocationPageCount) };

        page.AllocationMap[AllocationPage.AllocationMapBytes - 1] = 0x80;

        var layer = AllocationLayerBuilder.GenerateLayer(page, page.PageAddress.FileId);

        var chain = Assert.Single(layer.AllocationChains);

        Assert.True(chain.IsExtentAllocated(AllocationPage.AllocationExtentInterval - 1, 1, false));
    }

    [Fact]
    public void Clicked_Relative_Page_Is_Offset_By_The_Interval_Start_Page()
    {
        var address = PageDisplayBuilder.ToAbsoluteAddress(1, 5, AllocationPage.AllocationPageCount);

        Assert.Equal(new PageAddress(1, AllocationPage.AllocationPageCount + 5), address);
    }

    [Fact]
    public void Clicked_Relative_Page_Is_Unchanged_In_The_First_Interval()
    {
        var address = PageDisplayBuilder.ToAbsoluteAddress(2, 9, 0);

        Assert.Equal(new PageAddress(2, 9), address);
    }
}
