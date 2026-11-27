using System.ComponentModel;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation.Enums;

public enum CompilationTreeKind
{
    [Description("Compilation Tree")]
    Compilation,

    [Description("Execution Trace")]
    Execution
}
