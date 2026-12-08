using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeLabel(double X,
                                             double Y,
                                             double Width,
                                             double Height,
                                             string Text,
                                             QueryTreeLabelAlign Align = QueryTreeLabelAlign.Centre,
                                             QueryTreeLine? Line = null);
