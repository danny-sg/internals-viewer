using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Calls.Tree;

public interface ICallTreeState
{
    List<CallTreeRow> ExpandedRows { get; }

    CallTreeRow? SelectedRow { get; }
}
