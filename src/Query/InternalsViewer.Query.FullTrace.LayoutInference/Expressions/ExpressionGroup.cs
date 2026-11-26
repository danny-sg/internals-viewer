namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionGroup(ExpressionProbe Probe,
                                       IReadOnlyList<string> Variants,
                                       IReadOnlyList<AlignedProgram> Programs,
                                       IReadOnlyList<(string Variant, ExpressionProgram Program)> Singles,
                                       IReadOnlyList<string> Unchanged);
