using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Pages.Enums;

namespace InternalsViewer.Internals.Tests.UnitTests.Engine.Pages;

[Trait("Category", "Unit")]
[Trait("Area", "Pages")]
public class AllocationPageTests
{
    [Theory]
    [InlineData(PageType.Gam, 0, 2)]
    [InlineData(PageType.Gam, 1, 511232)]
    [InlineData(PageType.Gam, 2, 1022464)]
    [InlineData(PageType.Sgam, 0, 3)]
    [InlineData(PageType.Sgam, 1, 511233)]
    [InlineData(PageType.Sgam, 2, 1022465)]
    [InlineData(PageType.Dcm, 0, 6)]
    [InlineData(PageType.Dcm, 1, 511238)]
    [InlineData(PageType.Dcm, 2, 1022470)]
    [InlineData(PageType.Bcm, 0, 7)]
    [InlineData(PageType.Bcm, 1, 511239)]
    [InlineData(PageType.Bcm, 2, 1022471)]
    public void GetPageId_Returns_The_Allocation_Page_Of_The_Interval(PageType pageType, int interval, int expected)
    {
        Assert.Equal(expected, AllocationPage.GetPageId(pageType, interval));
    }

    [Theory]
    [InlineData(PageType.Data)]
    [InlineData(PageType.Pfs)]
    [InlineData(PageType.Iam)]
    public void GetPageId_Rejects_Other_Page_Types(PageType pageType)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AllocationPage.GetPageId(pageType, 0));
    }
}
