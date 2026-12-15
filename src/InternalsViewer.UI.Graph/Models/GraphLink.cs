namespace InternalsViewer.UI.Graph.Models;

public readonly record struct GraphLink(long Source,
                                        int Row,
                                        long Target,
                                        bool IsDotted = false,
                                        string? Label = null,
                                        int TargetRow = -1,
                                        long? From = null,
                                        long? To = null);
