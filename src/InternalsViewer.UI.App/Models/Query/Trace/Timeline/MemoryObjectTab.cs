using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Query.Results;

namespace InternalsViewer.UI.App.Models.Query.Trace.Timeline;

public sealed partial class MemoryObjectTab(string header,
                                            List<MemoryObjectTab> tabs,
                                            Action<ResultRow<long>?>? select = null)
    : ObservableObject
{
    [ObservableProperty]
    private QueryResultSet? _table;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isOffsetVisible = true;

    public string Header { get; } = header;

    public List<MemoryObjectTab> Tabs { get; } = tabs;

    public bool HasTabs => Tabs.Count > 0;

    public bool HasTable => Tabs.Count == 0;

    public Action<ResultRow<long>, int>? Configure { get; set; }

    public ResultRow<long>? SelectedRow
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            field = value;

            OnPropertyChanged();

            select?.Invoke(value);
        }
    }

    internal string ValueKey { get; set; } = string.Empty;
}
