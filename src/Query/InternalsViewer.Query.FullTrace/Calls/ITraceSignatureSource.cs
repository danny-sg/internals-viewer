using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Calls;

public interface ITraceSignatureSource
{
    Task<ArgumentLayout?> GetLayoutAsync(CallTreeFrame frame);

    Task<FunctionType?> GetFunctionTypeAsync(CallTreeFrame frame);
}
