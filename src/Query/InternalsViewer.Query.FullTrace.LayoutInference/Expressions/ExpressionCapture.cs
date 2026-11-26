namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionCapture(string Layout,
                                         string InstructionClass,
                                         string HandlerField,
                                         IReadOnlyList<ExpressionParameter> Parameters,
                                         IReadOnlyList<ExpressionProgram> Programs);
