using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Allocation;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Interfaces.Engine;
using InternalsViewer.Internals.Interfaces.Services.Records;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Page;
using InternalsViewer.UI.App.ViewModels.Allocation;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Page;

/// <summary>
/// Projects a parsed page into the state the page tab binds to
/// </summary>
internal sealed class PageDisplayBuilder(ILogger logger, IRecordService recordService)
{
    public const int RowDataTabIndex = 1;
    public const int AllocationsTabIndex = 2;

    public const short PageHeaderSlot = -100;
    public const short OffsetTableSlot = -200;
    public const short IamHeaderSlot = -10;
    public const short BootPageSlot = -9;
    public const short FileHeaderSlot = -8;
    public const short CompressionInfoSlot = -90;

    private ILogger Logger { get; } = logger;

    private IRecordService RecordService { get; } = recordService;

    public PageDisplay Build(Internals.Engine.Pages.Page resultPage, short? slot, PageAddress pageAddress)
    {
        var slots = GetSlots(resultPage);

        var display = new PageDisplay(resultPage, slots, slot);

        switch (resultPage)
        {
            case FileHeaderPage:
                slots.Add(new PageSlot
                {
                    Index = FileHeaderSlot,
                    Description = "File Header"
                });

                display = display with
                {
                    IsAllocationsTabVisible = false,
                    IsRowDataTabVisible = true,
                    IsPfsTabVisible = false,
                    TabSwitch = (RowDataTabIndex, RowDataTabIndex)
                };
                break;
            case AllocationUnitPage allocationUnitPage:
                var records = LoadRecords(allocationUnitPage);

                if (allocationUnitPage.CompressionInfo != null)
                {
                    slots.Insert(1, new PageSlot
                    {
                        Index = CompressionInfoSlot,
                        Description = "Compression Info"
                    });
                }

                display = display with
                {
                    AllocationUnit = allocationUnitPage.AllocationUnit,
                    Records = records,
                    RecordsResultSet = RecordResultSetHelper.ToResultSet(records),
                    IsAllocationsTabVisible = false,
                    IsRowDataTabVisible = true,
                    IsPfsTabVisible = false,
                    TabSwitch = (AllocationsTabIndex, RowDataTabIndex)
                };
                break;
            case IamPage iamPage:
                slots.Add(new PageSlot
                {
                    Index = IamHeaderSlot,
                    Description = "IAM Header"
                });

                display = display with
                {
                    AllocationUnit = iamPage.AllocationUnit,
                    AllocationLayer = BuildIamLayer(iamPage),
                    // IAMs are not necessarily in the same file as where they are tracking. The Start Page file determines the file
                    AllocationFileId = iamPage.StartPage.FileId,
                    AllocationStartPage = iamPage.StartPage.PageId,
                    IsRowDataTabVisible = true,
                    IsAllocationsTabVisible = true,
                    IsPfsTabVisible = false,
                    TabSwitch = (RowDataTabIndex, AllocationsTabIndex)
                };
                break;
            case AllocationPage allocationPage:
                display = display with
                {
                    AllocationLayer = BuildAllocationLayer(allocationPage),
                    AllocationFileId = allocationPage.PageAddress.FileId,
                    AllocationStartPage = GetIntervalStartPage(allocationPage.PageAddress.PageId),
                    IsAllocationsTabVisible = true,
                    IsRowDataTabVisible = true,
                    IsPfsTabVisible = false,
                    TabSwitch = (RowDataTabIndex, AllocationsTabIndex)
                };
                break;
            case BootPage:
                slots.Add(new PageSlot
                {
                    Index = BootPageSlot,
                    Description = "Boot Page"
                });
                display = display with
                {
                    IsAllocationsTabVisible = false,
                    IsRowDataTabVisible = true,
                    IsPfsTabVisible = false,
                    TabSwitch = (RowDataTabIndex, RowDataTabIndex)
                };
                break;
            case PfsPage pfsPage:
                display = display with
                {
                    PfsChain = new PfsChain { PfsPages = { pfsPage } },
                    AllocationFileId = pfsPage.PageAddress.FileId,
                    AllocationStartPage = pageAddress.PageId == 1 ? 0 : pageAddress.PageId,
                    IsAllocationsTabVisible = false,
                    IsRowDataTabVisible = true,
                    IsPfsTabVisible = true,
                    TabSwitch = (RowDataTabIndex, AllocationsTabIndex)
                };
                break;
            default:
                display = display with { AllocationUnit = null };
                break;
        }

        return display;
    }

    public static List<PageSlot> GetSlots(Internals.Engine.Pages.Page page)
    {
        var headerSlot = new PageSlot
        {
            Index = PageHeaderSlot,
            Description = "Page Header"
        };

        var slots = new List<PageSlot> { headerSlot };

        if (page is not AllocationPage and not BootPage)
        {
            var offsetTableSlot = new PageSlot()
            {
                Index = OffsetTableSlot,
                Description = "Offset Table"
            };

            slots.Add(offsetTableSlot);

            slots.AddRange(page.OffsetTable.Select((s, i) => new PageSlot
            {
                Index = (short)i,
                Offset = s,
                Description = $"0x{s:X}"
            }).ToList());
        }

        return slots;
    }

    /// <summary>
    /// First page of the allocation interval a GAM, SGAM, DCM or BCM page belongs to
    /// </summary>
    internal static int GetIntervalStartPage(int pageId)
    {
        return pageId / AllocationPage.AllocationPageCount * AllocationPage.AllocationPageCount;
    }

    /// <summary>
    /// Address of a page clicked in a map that reports pages relative to the start of its interval
    /// </summary>
    internal static PageAddress ToAbsoluteAddress(short fileId, int relativePageId, int startPage)
    {
        return new PageAddress(fileId, relativePageId + startPage);
    }

    private static AllocationLayer BuildIamLayer(IamPage iamPage)
    {
        // The map is drawn from the start of the interval it tracks, so no offset. The Start Page file is the one it
        // describes, which is not necessarily the file the IAM page is stored in
        var layer = AllocationLayerBuilder.GenerateLayer(iamPage, iamPage.StartPage.FileId);

        layer.Name = $"IAM Page {iamPage.PageAddress}";
        layer.Colour = System.Drawing.Color.Brown;

        layer.IsVisible = true;

        return layer;
    }

    private static AllocationLayer BuildAllocationLayer(AllocationPage allocationPage)
    {
        var layer = AllocationLayerBuilder.GenerateLayer(allocationPage, allocationPage.PageAddress.FileId);

        layer.Name = $"Allocation Page {allocationPage.PageAddress}";
        layer.Colour = System.Drawing.Color.Brown;

        layer.IsVisible = true;

        return layer;
    }

    private List<IRecord> LoadRecords(AllocationUnitPage target)
    {
        Logger.LogDebug("Loading Records");

        List<IRecord> records = [];

        try
        {
            records.AddRange(RecordService.GetRecords(target));
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, $"Error loading record(s)");
        }

        Logger.LogDebug("{RecordCount} Record(s) loaded", records.Count);

        return records;
    }
}