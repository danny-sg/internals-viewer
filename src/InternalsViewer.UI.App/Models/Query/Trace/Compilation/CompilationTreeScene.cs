using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeScene(List<CompilationTreeBox> boxes,
                                         List<CompilationTreeLine> lines,
                                         double boxWidth,
                                         double boxHeight,
                                         double width,
                                         double height,
                                         int focus)
{
    public static CompilationTreeScene Empty { get; } = new([], [], 0, 0, 0, 0, -1);

    public List<CompilationTreeBox> Boxes { get; } = boxes;

    public List<CompilationTreeLine> Lines { get; } = lines;

    public double BoxWidth { get; } = boxWidth;

    public double BoxHeight { get; } = boxHeight;

    public double Width { get; } = width;

    public double Height { get; } = height;

    public int Focus { get; } = focus;
}
