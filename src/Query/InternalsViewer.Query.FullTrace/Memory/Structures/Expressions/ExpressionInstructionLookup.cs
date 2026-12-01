namespace InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

internal static class ExpressionInstructionLookup
{
    private const string Module = "SqlTsEs";

    private const string Parameters = "(CEsExec *,CXVariant *)";

    private const int LoadCount = -1;

    private const string ManipData = "ManipData";

    private const string SetMultData = "SetMultData";

    private const string Variant = "Xvar";

    public static bool IsInstruction(string module, string signature)
        => module.Equals(Module, StringComparison.OrdinalIgnoreCase) && signature.EndsWith(Parameters, StringComparison.Ordinal);

    public static bool IsOperandAccess(int count, string? handler) => IsLoad(count) || IsStore(handler);

    public static bool IsLoad(int count) => count == LoadCount;

    public static bool IsStore(string? handler) => handler is ManipData or SetMultData;

    public static bool IsVariantLoad(int count, string? handler)
        => IsLoad(count) && handler is not null && handler.Contains(Variant, StringComparison.OrdinalIgnoreCase);
}
