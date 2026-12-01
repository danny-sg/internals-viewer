namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal readonly record struct QueryTreeLink(long Source,
                                              int Row,
                                              long Target,
                                              bool IsDotted = false,
                                              string? Label = null,
                                              int TargetRow = -1,
                                              long? From = null,
                                              long? To = null);
