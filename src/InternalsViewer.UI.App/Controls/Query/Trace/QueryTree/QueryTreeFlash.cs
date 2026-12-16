using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

internal readonly record struct QueryTreeFlash(HighlightFade Fade, bool IsActual, bool IsCopy, GraphArrow Arrow)
{
    public static QueryTreeFlash Light(HighlightFade fade,
                                       GraphConnection connection,
                                       QueryTreeValueRoute updated,
                                       QueryTreeFlow flow,
                                       bool isCopy,
                                       long now)
    {
        fade.Light(now);

        var arrow = isCopy
            ? GraphArrow.Target
            : flow.GetArrow(connection.Source, connection.Target, connection.From, connection.To, true);

        return new(fade, updated.IsActual(connection), isCopy, arrow);
    }
}
