using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

public enum TraceCompileDirection
{
    [Description("Top Down")]
    TopDown,

    [Description("Left Right")]
    LeftRight
}
