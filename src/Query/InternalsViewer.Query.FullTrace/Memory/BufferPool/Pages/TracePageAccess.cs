using InternalsViewer.Internals.Engine.Address;

namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

public readonly record struct TracePageAccess(TracePosition Position,
                                              PageAddress Page,
                                              ushort DatabaseId,
                                              int? Offset,
                                              int ReplayNodeIndex,
                                              int CallIndex);
