using InternalsViewer.Query.FullTrace;

namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTreeIndicatorStep(List<McpQueryTreeIndicatorTarget> Targets,
                                               string Comment,
                                               bool HasNext,
                                               TracePoint? Playhead = null);
