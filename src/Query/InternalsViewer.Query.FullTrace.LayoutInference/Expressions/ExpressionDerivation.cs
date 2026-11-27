using InternalsViewer.Query.FullTrace.LayoutInference.Operators;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionDerivation(ExpressionCapture Capture,
                                            IReadOnlyList<string> Traces,
                                            IReadOnlyList<ExpressionGroup> Groups,
                                            IReadOnlyList<ParameterFinding> Findings,
                                            IReadOnlyList<ExpressionRule> Rules,
                                            IReadOnlyList<TemplateArgumentFinding> TemplateFindings,
                                            IReadOnlyList<TemplateArgumentRule> TemplateRules,
                                            IReadOnlyList<OperatorFieldFinding> OperatorFindings,
                                            IReadOnlyList<OperatorFieldRule> OperatorRules,
                                            IReadOnlyList<OperatorClassFinding> OperatorClasses,
                                            IReadOnlyList<string> Conflicts);
