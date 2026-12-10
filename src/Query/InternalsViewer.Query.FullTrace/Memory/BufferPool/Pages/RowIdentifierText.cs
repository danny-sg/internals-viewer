using System.Globalization;
using InternalsViewer.Internals.Engine.Address;

namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

internal static class RowIdentifierText
{
    public static string GetText(RowIdentifier row) => GetText(row.PageAddress, row.SlotId);

    public static string GetText(PageAddress page, int slot)
        => string.Create(CultureInfo.InvariantCulture, $"{page.FileId}:{page.PageId}:{slot}");
}
