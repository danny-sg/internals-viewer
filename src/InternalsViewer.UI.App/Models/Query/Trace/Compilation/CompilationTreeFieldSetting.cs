using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeFieldSetting
{
    public List<string> Shown { get; set; } = [];

    public List<string> Hidden { get; set; } = [];
}
