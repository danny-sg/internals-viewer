using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Models;

public readonly record struct GraphLabel(double X,
                                         double Y,
                                         double Width,
                                         double Height,
                                         string Text,
                                         GraphLabelAlign Align = GraphLabelAlign.Centre,
                                         GraphLine? Line = null);
