using System;
using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed record CompilationTreeFieldMenu(Func<IReadOnlyList<CompilationTreeFieldChoice>> GetChoices,
                                              Action<string> Toggle,
                                              Action Reset);
