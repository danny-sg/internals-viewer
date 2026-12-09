namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed record TraceCompileCall(ulong Owner,
                                      string Field,
                                      string Function,
                                      TracePoint From,
                                      TracePoint To,
                                      List<TraceCompileArgument> Arguments,
                                      TraceCompileArgument? Return);
