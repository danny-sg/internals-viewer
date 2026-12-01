using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Allocation;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Allocations;
using AllocationLayer = InternalsViewer.UI.App.Models.Allocations.AllocationLayer;

namespace InternalsViewer.UI.App.ViewModels;

public interface IAllocationViewModel : INotifyPropertyChanged
{
    bool IsTooltipEnabled { get; }

    double AllocationMapHeight { get; }

    int ExtentCount { get; }

    ObservableCollection<AllocationLayer> AllocationLayers { get; }

    IReadOnlyList<AllocationBorder> AllocationBorders { get; }

    PfsChain PfsChain { get; }

    bool IsPfsVisible { get; }

    long PagePlayhead { get; }

    RowIdentifier? SelectedRowIdentifier { get; }

    int SelectedRowSlotCount { get; }

    PageAddress? ScrollTarget { get; }
}
