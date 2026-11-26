namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record AlignedInstruction(int Index,
                                          ExpressionInstruction Reference,
                                          IReadOnlyDictionary<string, ExpressionInstruction> Variants);
