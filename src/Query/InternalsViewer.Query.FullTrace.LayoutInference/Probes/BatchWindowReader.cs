namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal static class BatchWindowReader
{
    public static List<ProbeWindow> Read(TraceResult trace, InferenceDefinition definition)
    {
        if (definition.BatchFunction.Length == 0)
        {
            throw new ProbeException("The inference definition has no Batch line, so batched probes cannot be told apart");
        }

        return [.. trace.Store.Timeline.GetSpans(definition.BatchFunction)
                                       .Select(s => new ProbeWindow(s.Span.From.Position, s.Span.To.Position))
                                       .OrderBy(w => w.From)];
    }
}
