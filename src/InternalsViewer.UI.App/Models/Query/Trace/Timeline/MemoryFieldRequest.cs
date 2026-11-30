using System.Collections.Generic;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.UI.App.Models.Query.Trace.Timeline;

public sealed record MemoryFieldRequest(EngineLayout Layout,
                                        string Type,
                                        IReadOnlyList<string> Types,
                                        int Offset,
                                        int Length,
                                        string Name,
                                        string FieldType,
                                        int Count);
