using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.Compilation;

public class CompilationTreeSceneTests
{
    private static CompilationTreeScene Scene { get; } =
        new([], [], [], [new(1, 9, 10), new(16, 24, 10), new(46, 54, 10), new(16, 24, 30)], 0, 0, -1);

    [Fact]
    public void A_Horizontal_Line_Has_The_Hops_Along_It()
        => Assert.Equal([new CompilationTreeHop(1, 9, 10), new CompilationTreeHop(16, 24, 10)],
                        Scene.GetHops(new CompilationTreeLine(40, 10, 0, 10, false)).ToArray());

    [Fact]
    public void A_Vertical_Line_Has_No_Hops()
        => Assert.Equal(0, Scene.GetHops(new CompilationTreeLine(20, 0, 20, 40, false)).Length);
}
