using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.UI.App.Models.Query.Trace.Calls.Signatures;

public sealed record ResolvedSignature(FunctionSignature Parsed, string? Text, ArgumentLayout Layout);
