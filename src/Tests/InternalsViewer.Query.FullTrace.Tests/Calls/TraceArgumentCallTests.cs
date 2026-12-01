using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;
using static InternalsViewer.Query.FullTrace.Tests.TraceCallRowHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Calls;

[Trait("Category", "Unit")]
public class TraceArgumentCallTests
{
    [Fact]
    public void A_Captured_Call_Is_Decoded_From_Its_Values()
    {
        var call = Decode(Row(99, flags: 1234u | TraceCallColumnSet.ReturnedFlag, rcx: 0xA0, r8: 0xC0, returnValue: 42));

        var layout = ArgumentLayout.GetLayout(new FunctionSignature(["unsigned __int64 *", "int", "int"], FunctionType.Static, "int"));

        Assert.Equal(At(99), call.FromPosition);
        Assert.Equal(1234u, call.ThreadId);
        Assert.True(call.Returned);
        Assert.Equal(0xA0ul, call.GetValue(layout.Slots[0]));
        Assert.Equal(0xC0ul, call.GetValue(layout.Slots[2]));
        Assert.Equal(42ul, call.ReturnValue);
    }

    [Fact]
    public void A_Call_Records_The_Call_Tree_Node_It_Was_Made_On()
    {
        Assert.Equal(7, Decode(Row(1, replayNodeIndex: 7)).ReplayNodeIndex);
    }

    [Fact]
    public void Integer_Register_And_Stack_Arguments_Are_Captured()
    {
        var call = Decode(Row(0));

        var layout = ArgumentLayout.GetLayout(new FunctionSignature(["double", "int", "int", "int", "int"], FunctionType.Free, null));

        Assert.Equal([false, true, true, true, true], layout.Slots.Select(TraceArgumentCall.IsCaptured));
        Assert.Null(call.GetValue(layout.Slots[0]));
        Assert.Null(call.GetValue(layout.Slots[4]));
    }

    private static TraceArgumentCall Decode(ulong[] row) => new TraceCallColumnSet(row, 1).GetCall(0);
}
