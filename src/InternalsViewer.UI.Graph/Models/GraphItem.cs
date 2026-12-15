using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Models;

public readonly record struct GraphItem(GraphNode Node,
                                        long Parent,
                                        int Row = -1,
                                        bool IsOwned = false,
                                        bool IsRight = false,
                                        GraphBoxPosition BoxPosition = GraphBoxPosition.Bottom);
