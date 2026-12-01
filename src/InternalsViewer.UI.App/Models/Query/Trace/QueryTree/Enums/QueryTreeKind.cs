using System.ComponentModel;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

public enum QueryTreeMode
{
    [Description("Compilation Tree")]
    Compilation,

    [Description("Execution Trace")]
    Execution
}
