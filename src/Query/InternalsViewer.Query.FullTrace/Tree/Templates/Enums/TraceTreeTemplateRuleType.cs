using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Tree.Templates.Enums;

public enum TraceTreeTemplateRuleType
{
    [Description("Show")]
    Show,

    [Description("Hide")]
    Hide,

    [Description("Show Class")]
    ShowClass,

    [Description("Current Call")]
    CurrentCall,

    [Description("Hide Current Call")]
    HideCurrentCall,

    [Description("Expand")]
    Expand,

    [Description("Summary")]
    Summary,

    [Description("No Embed")]
    NoEmbed
}
