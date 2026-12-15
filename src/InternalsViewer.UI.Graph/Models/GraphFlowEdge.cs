using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Models;

public readonly record struct GraphFlowEdge(long Source, long Target, bool IsData, GraphArrow Arrow);
