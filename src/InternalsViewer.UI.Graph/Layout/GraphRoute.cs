using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed record GraphRoute(List<GraphLine> Lines, List<GraphLine> Path, int Start);
