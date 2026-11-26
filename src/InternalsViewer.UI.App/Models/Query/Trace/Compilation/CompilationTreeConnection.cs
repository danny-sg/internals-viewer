using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed record CompilationTreeConnection(long Source,
                                               int Row,
                                               long Target,
                                               IReadOnlyList<CompilationTreeLine> Lines,
                                               bool IsOutput = false,
                                               bool IsDotted = false,
                                               bool HasArrow = false,
                                               int TargetRow = -1,
                                               long? From = null,
                                               long? To = null);
