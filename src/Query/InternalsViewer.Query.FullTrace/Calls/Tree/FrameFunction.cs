using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Calls.Tree;

/// <summary>
/// Call Tree Frame Function
/// </summary>
public sealed class FrameFunction
{
    public string Name { get; init; } = string.Empty;

    public string? ClassName { get; init; }

    public string MethodName { get; init; } = string.Empty;

    internal SymbolCategory SymbolCategory { get; init; }

    public string? OperatorName { get; init; }

    internal IReadOnlyList<GlobPattern> PlanOperator { get; init; } = [];

    public string? Signature { get; set; }

    internal CategoryAttribute? SymbolMetadata => SymbolCategory.GetCategoryMetadata();

    internal string? ModuleName { get; init; }

    internal string Symbol => field ??= ClassName is { Length: > 0 }
                              ? $"{ClassName}::{MethodName}"
                              : MethodName;

    internal static FrameFunction Parse(string module, string name)
    {
        name = TemplateArgumentTable.Default.Apply(name);

        var separator = SymbolHelper.FindClassMethodSeparator(name);

        var className = separator >= 0
                        ? name[..separator].Replace("`", string.Empty).Replace("'", string.Empty)
                        : null;

        var methodName = separator >= 0 ? name[(separator + 2)..] : name;

        var mappings = CategoryRuleTable.Default;

        var (operatorName, planOperator) = mappings.ClassifyOperator(module, className, methodName);

        return new FrameFunction
        {
            Name = name,
            ClassName = className,
            MethodName = methodName,
            SymbolCategory = mappings.Classify(module, className, methodName),
            OperatorName = operatorName,
            PlanOperator = planOperator,
            ModuleName = module
        };
    }
}
