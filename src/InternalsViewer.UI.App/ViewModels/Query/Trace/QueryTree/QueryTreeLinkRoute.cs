using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed record QueryTreeLinkRoute(QueryTreeLink Link,
                                          IReadOnlyList<QueryTreeLine> Lines,
                                          QueryTreeConnection Connection,
                                          QueryTreeLabel? Label,
                                          int Start = 0);
