using InternalsViewer.Query.FullTrace.LayoutInference.Operators;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionTrace(ExpressionProbe Probe, ExpressionCapture Capture, OperatorCapture? Operators);
