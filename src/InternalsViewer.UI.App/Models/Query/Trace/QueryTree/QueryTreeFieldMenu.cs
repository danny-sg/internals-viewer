using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeFieldMenu(Func<IReadOnlyList<QueryTreeFieldChoice>> GetChoices,
                                        Action<string> Toggle,
                                        Action Reset,
                                        Action ResetSession);
