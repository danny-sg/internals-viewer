using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Calls;

public interface ITraceSignatureSource
{
    Task<ArgumentLayout?> GetLayoutAsync(CallFrame frame);

    Task<FunctionType?> GetFunctionTypeAsync(CallFrame frame);
}
