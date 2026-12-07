using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Tests.Iterators.PlanNodes.Output;

[Trait("Category", "Unit")]
public class PlanOutputValueLayoutTests
{
    private const ulong CachedSwitch = 0x1F4_0000_1000;

    private const ulong Value = 0x1F4_0000_2000;

    [Fact]
    public void A_Cached_Switch_Points_To_The_Value_It_Caches()
    {
        var memory = new FakeTraceReplay().Write(CachedSwitch + (ulong)EngineLayout.Latest.CachedSwitch.ValueField.Offset, Value);

        Assert.Equal(Value, PlanOutputValueLayout.GetCachedSwitchValue(memory, CachedSwitch));
    }
}
