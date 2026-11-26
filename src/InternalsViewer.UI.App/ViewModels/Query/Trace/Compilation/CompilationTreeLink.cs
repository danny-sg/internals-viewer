namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal readonly record struct CompilationTreeLink(long Source,
                                                    int Row,
                                                    long Target,
                                                    bool IsDotted = false,
                                                    string? Label = null,
                                                    int TargetRow = -1,
                                                    long? From = null,
                                                    long? To = null);
