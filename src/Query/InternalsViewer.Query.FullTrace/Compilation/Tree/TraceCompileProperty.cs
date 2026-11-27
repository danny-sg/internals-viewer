namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed record TraceCompileProperty(string Name,
                                          string Value,
                                          bool IsData = false,
                                          bool IsHeld = false,
                                          bool IsValue = false,
                                          ulong? Address = null);
