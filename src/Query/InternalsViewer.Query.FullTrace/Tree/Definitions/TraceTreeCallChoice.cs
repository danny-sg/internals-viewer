namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

public sealed record TraceTreeCallChoice(string Field,
                                         string Function,
                                         List<TraceTreeFieldChoice> Arguments,
                                         TraceTreeFieldChoice? Return);
