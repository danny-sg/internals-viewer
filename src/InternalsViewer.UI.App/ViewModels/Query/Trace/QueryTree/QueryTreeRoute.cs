using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed record QueryTreeRoute(IReadOnlyList<QueryTreeLine> Lines, IReadOnlyList<QueryTreeLine> Path);
