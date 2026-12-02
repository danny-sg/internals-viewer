using InternalsViewer.Query.FullTrace.Calls.Tree;

namespace InternalsViewer.Query.FullTrace.InstructionHistory.Listing;

public sealed record InstructionRequest(CallTreeFrame Frame, uint Thread, TracePosition From, TracePosition To);
