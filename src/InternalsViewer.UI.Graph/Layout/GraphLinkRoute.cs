using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed record GraphLinkRoute(GraphLink Link,
                                      IReadOnlyList<GraphLine> Lines,
                                      GraphConnection Connection,
                                      GraphLabel? Label,
                                      int Start = 0);
