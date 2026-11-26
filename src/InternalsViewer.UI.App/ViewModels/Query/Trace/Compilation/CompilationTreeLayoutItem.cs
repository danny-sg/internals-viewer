using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal readonly record struct CompilationTreeLayoutItem(CompilationTreeBox Box,
                                                          long Parent,
                                                          bool IsNewLink,
                                                          int Row = -1,
                                                          bool IsOwned = false,
                                                          bool IsWrapped = false,
                                                          bool IsRight = false);
