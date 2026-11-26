using InternalsViewer.Query.FullTrace.Symbols.Categories;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExistingExpressionRule(string Key,
                                              string ClassName,
                                              string Field,
                                              string ConditionField,
                                              GlobPattern Condition,
                                              string Line,
                                              IReadOnlyDictionary<long, string> Names);
