using InternalsViewer.Internals.Engine.Allocation;

namespace InternalsViewer.Internals.Tests.UnitTests.Engine.Allocation;

[Trait("Category", "Unit")]
[Trait("Area", "Allocation")]
public class IamChainTests
{
    // StartPage PageId 1 gives Extent 0 and a start extent of 0, so an extent maps directly to its
    // bitmap index (relIndex == extent).
    private static IamPage BuildPage(short fileId, params int[] setExtents)
    {
        var page = new IamPage { StartPage = new PageAddress(fileId, 1) };

        foreach (var extent in setExtents)
        {
            var relIndex = extent - page.StartPage.Extent;

            page.AllocationMap[relIndex >> 3] |= (byte)(1 << (relIndex & 7));
        }

        return page;
    }

    private static IamChain BuildChain(params IamPage[] pages)
    {
        var chain = new IamChain();

        chain.Pages.AddRange(pages);
        chain.BuildLookup();

        return chain;
    }

    [Fact]
    public void IsExtentAllocated_Returns_True_For_Allocated_Extent()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        Assert.True(chain.IsExtentAllocated(5, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Returns_False_For_Unallocated_Extent()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        Assert.False(chain.IsExtentAllocated(6, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Invert_Negates_Result()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        Assert.False(chain.IsExtentAllocated(5, fileId: 1, invert: true));
        Assert.True(chain.IsExtentAllocated(6, fileId: 1, invert: true));
    }

    [Fact]
    public void IsExtentAllocated_Returns_False_For_File_Mismatch()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        Assert.False(chain.IsExtentAllocated(5, fileId: 2, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Invert_True_On_File_Mismatch_Returns_True()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        Assert.True(chain.IsExtentAllocated(5, fileId: 2, invert: true));
    }

    [Fact]
    public void IsExtentAllocated_Returns_False_For_Extent_Beyond_Page_Range()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        Assert.False(chain.IsExtentAllocated(200000, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Without_BuildLookup_Returns_False()
    {
        var chain = new IamChain();

        chain.Pages.Add(BuildPage(fileId: 1, 5));

        Assert.False(chain.IsExtentAllocated(5, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Selects_Page_By_FileId()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5), BuildPage(fileId: 2, 10));

        Assert.True(chain.IsExtentAllocated(5, fileId: 1, invert: false));
        Assert.True(chain.IsExtentAllocated(10, fileId: 2, invert: false));
        Assert.False(chain.IsExtentAllocated(10, fileId: 1, invert: false));
        Assert.False(chain.IsExtentAllocated(5, fileId: 2, invert: false));
    }

    [Fact]
    public void AnyExtentsAllocated_Inverted_True_Returns_True_When_Any_Allocated()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 0, 1));

        Assert.True(chain.AnyExtentsAllocated(0, 3, fileId: 1, isInverted: true));
    }

    [Fact]
    public void AnyExtentsAllocated_Inverted_True_Returns_False_When_None_Allocated()
    {
        var chain = BuildChain(BuildPage(fileId: 1));

        Assert.False(chain.AnyExtentsAllocated(0, 3, fileId: 1, isInverted: true));
    }

    [Fact]
    public void AnyExtentsAllocated_Inverted_False_Returns_True_When_Any_Unallocated()
    {
        // isInverted: false matches unallocated extents (IsExtentAllocated == isInverted), so extents 2 and 3
        // being unallocated make the result true.
        var chain = BuildChain(BuildPage(fileId: 1, 0, 1));

        Assert.True(chain.AnyExtentsAllocated(0, 3, fileId: 1, isInverted: false));
    }

    [Fact]
    public void AnyExtentsAllocated_Inverted_False_Returns_False_When_All_Allocated()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 0, 1, 2, 3));

        Assert.False(chain.AnyExtentsAllocated(0, 3, fileId: 1, isInverted: false));
    }

    [Fact]
    public void IsExtentAllocated_Correct_When_StartPage_Is_On_An_Extent_Boundary()
    {
        var page = new IamPage { StartPage = new PageAddress(1, 8) };

        const int extent = 2;
        var relIndex = extent - (page.StartPage.PageId / 8);
        page.AllocationMap[relIndex >> 3] |= (byte)(1 << (relIndex & 7));

        var chain = BuildChain(page);

        Assert.True(chain.IsExtentAllocated(extent, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Last_Extent_Of_Interval_Is_Read_From_The_Map()
    {
        var last = AllocationPage.AllocationExtentInterval - 1;

        var chain = BuildChain(BuildPage(fileId: 1, last));

        Assert.True(chain.IsExtentAllocated(last, fileId: 1, invert: false));
        Assert.False(chain.IsExtentAllocated(last - 1, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_First_Extent_After_Interval_Does_Not_Throw_And_Is_Not_Allocated()
    {
        var chain = BuildChain(BuildPage(fileId: 1, 5));

        var next = AllocationPage.AllocationExtentInterval;

        Assert.False(chain.IsExtentAllocated(next, fileId: 1, invert: false));
        Assert.True(chain.IsExtentAllocated(next, fileId: 1, invert: true));
    }

    [Fact]
    public void IsExtentAllocated_Two_Pages_Split_At_The_Interval_Boundary()
    {
        var first = BuildPage(fileId: 1, AllocationPage.AllocationExtentInterval - 1);

        // The second IAM page starts one interval (63,904 extents, 511,232 pages) after the first
        var second = new IamPage { StartPage = new PageAddress(1, AllocationPage.AllocationPageCount) };

        second.AllocationMap[0] = 1;

        var chain = BuildChain(first, second);

        var lastOfFirst = AllocationPage.AllocationExtentInterval - 1;
        var firstOfSecond = AllocationPage.AllocationExtentInterval;
        var lastOfSecond = (AllocationPage.AllocationExtentInterval * 2) - 1;

        Assert.True(chain.IsExtentAllocated(lastOfFirst, fileId: 1, invert: false));
        Assert.True(chain.IsExtentAllocated(firstOfSecond, fileId: 1, invert: false));
        Assert.False(chain.IsExtentAllocated(firstOfSecond + 1, fileId: 1, invert: false));
        Assert.False(chain.IsExtentAllocated(lastOfSecond, fileId: 1, invert: false));
    }

    [Fact]
    public void IsExtentAllocated_Past_The_End_Of_The_Last_Page_Does_Not_Throw()
    {
        var second = new IamPage { StartPage = new PageAddress(1, AllocationPage.AllocationPageCount) };

        var chain = BuildChain(second);

        var end = AllocationPage.AllocationExtentInterval * 2;

        Assert.False(chain.IsExtentAllocated(end, fileId: 1, invert: false));
        Assert.False(chain.AnyExtentsAllocated(end - 2, end + 2, fileId: 1, isInverted: true));
    }

    [Fact]
    public void SinglePageSlots_Defaults_To_Empty()
    {
        var chain = new IamChain();

        Assert.Empty(chain.SinglePageSlots);
    }
}
