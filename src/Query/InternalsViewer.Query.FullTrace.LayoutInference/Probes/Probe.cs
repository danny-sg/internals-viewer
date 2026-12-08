namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal sealed record Probe(string Name, string Path, string SqlText, IReadOnlyList<ProbeFind> Finds, bool IsClearBufferPool = false);
