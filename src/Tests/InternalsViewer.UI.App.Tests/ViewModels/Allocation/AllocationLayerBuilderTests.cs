using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.UI.App.ViewModels.Allocation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Allocation;

[Trait("Category", "Unit")]
[Trait("Area", "Allocation")]
public class AllocationLayerBuilderTests
{
    private const int Interval = AllocationPage.AllocationPageCount;

    [Theory]
    [InlineData(1, 0, "File Header")]
    [InlineData(2, 0, "File Header")]
    [InlineData(1, 9, "Boot Page")]
    [InlineData(2, 9, null)]
    [InlineData(1, 1, "PFS")]
    [InlineData(1, 8088, "PFS")]
    [InlineData(1, 2, "GAM")]
    [InlineData(1, Interval, "GAM")]
    [InlineData(1, 2 * Interval, "GAM")]
    [InlineData(1, 3, "SGAM")]
    [InlineData(1, Interval + 1, "SGAM")]
    [InlineData(1, (2 * Interval) + 1, "SGAM")]
    [InlineData(1, 6, "DCM")]
    [InlineData(1, Interval + 6, "DCM")]
    [InlineData(1, (2 * Interval) + 6, "DCM")]
    [InlineData(1, 7, "BCM")]
    [InlineData(1, Interval + 7, "BCM")]
    [InlineData(1, (2 * Interval) + 7, "BCM")]
    [InlineData(3, Interval, "GAM")]
    [InlineData(1, Interval + 2, null)]
    [InlineData(1, Interval + 3, null)]
    [InlineData(1, 100, null)]
    public void System_Page_Name_Uses_The_Page_Address(short fileId, int pageId, string? expected)
    {
        Assert.Equal(expected, AllocationLayerBuilder.GetSystemPageName(fileId, pageId));
    }

    [Fact]
    public void Database_Layer_Holds_The_Allocation_Pages_Of_Every_Interval()
    {
        var database = new DatabaseSource(null!);

        database.Files.Add(new DatabaseFile(1) { FileType = FileType.Rows, Size = 3 * Interval });

        var layers = AllocationLayerBuilder.GenerateLayers(database, false, true);

        var pages = layers.Single(l => l.Name == "Database Pages").SinglePages;

        int[] expected =
        [
            2, Interval, 2 * Interval,
            3, Interval + 1, (2 * Interval) + 1,
            6, Interval + 6, (2 * Interval) + 6,
            7, Interval + 7, (2 * Interval) + 7
        ];

        foreach (var pageId in expected)
        {
            Assert.Contains(new PageAddress(1, pageId), pages);
        }

        Assert.Equal(expected.Length, pages.Count(p => AllocationLayerBuilder.GetSystemPageName(p.FileId, p.PageId) is "GAM" or "SGAM" or "DCM" or "BCM"));
    }

    [Fact]
    public void Database_Layer_Leaves_Out_Pages_Next_To_The_Allocation_Pages()
    {
        var database = new DatabaseSource(null!);

        database.Files.Add(new DatabaseFile(1) { FileType = FileType.Rows, Size = 3 * Interval });

        var layers = AllocationLayerBuilder.GenerateLayers(database, false, true);

        var pages = layers.Single(l => l.Name == "Database Pages").SinglePages;

        Assert.DoesNotContain(new PageAddress(1, Interval + 2), pages);
        Assert.DoesNotContain(new PageAddress(1, Interval + 3), pages);
        Assert.DoesNotContain(new PageAddress(1, (2 * Interval) + 2), pages);
        Assert.DoesNotContain(new PageAddress(1, (2 * Interval) + 3), pages);
    }
}
