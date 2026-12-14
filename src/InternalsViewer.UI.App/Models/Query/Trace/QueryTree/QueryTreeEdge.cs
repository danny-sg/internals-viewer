namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeEdge(long Source,
                                            int Row,
                                            long Target,
                                            string? Label = null,
                                            int TargetRow = -1,
                                            bool IsDotted = false);
