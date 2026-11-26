using InternalsViewer.UI.App.Models.Query.Trace.Compilation.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public readonly record struct CompilationTreeLabel(double X,
                                                   double Y,
                                                   double Width,
                                                   double Height,
                                                   string Text,
                                                   CompilationTreeLabelAlign Align = CompilationTreeLabelAlign.Centre);
