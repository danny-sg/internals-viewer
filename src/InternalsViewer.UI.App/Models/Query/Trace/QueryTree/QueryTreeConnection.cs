using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeConnection(long Source,
                                         int Row,
                                         long Target,
                                         IReadOnlyList<QueryTreeLine> Lines,
                                         bool IsOutput = false,
                                         bool IsDotted = false,
                                         bool HasArrow = false,
                                         int TargetRow = -1,
                                         long? From = null,
                                         long? To = null)
{
    public const double ArrowLength = 7;

    public const double ArrowHalfWidth = 3.5;

    public bool IsSameTarget(QueryTreeConnection other) => Target == other.Target && TargetRow == other.TargetRow;
}
