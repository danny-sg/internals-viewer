using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Interfaces;
using InternalsViewer.Query.FullTrace.Replay.Native;
using System.Runtime.InteropServices;
using InternalsViewer.Query.FullTrace.Replay.Native.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Replay.Hooks;

public class TraceHookDispatcherTests
{
    [Fact]
    public void A_Function_Hooked_Twice_Is_Registered_Once_With_Both_Events()
    {
        var entries = new Hook(new TraceHookFunction(0x1000, TraceHookEvents.Entry), new TraceHookFunction(0x2000, TraceHookEvents.Entry));

        var returns = new Hook(new TraceHookFunction(0x2000, TraceHookEvents.Return),
                               new TraceHookFunction(0x3000, TraceHookEvents.Return));

        var hooks = new TraceHookDispatcher([entries, returns], EngineLayout.Latest);

        Assert.Equal([new HookFunction(0x1000, (uint)TraceHookEvents.Entry, 1),
                      new HookFunction(0x2000, (uint)(TraceHookEvents.Entry | TraceHookEvents.Return), 3),
                      new HookFunction(0x3000, (uint)TraceHookEvents.Return, 2)],
                     hooks.Functions);
    }

    [Fact]
    public void Dispatching_A_Hook_Event_Does_Not_Allocate()
    {
        var hook = new Hook(new TraceHookFunction(0x1000, TraceHookEvents.Entry | TraceHookEvents.Return));

        var dispatcher = new TraceHookDispatcher([hook, hook], EngineLayout.Latest);

        HookEvent[] events =
        [
            new() { FunctionAddress = 0x1000, CallId = 1, HookMask = 3, Type = HookEventType.Entry },
            new() { FunctionAddress = 0x1000, CallId = 1, HookMask = 3, Type = HookEventType.Return }
        ];

        var handle = GCHandle.Alloc(events, GCHandleType.Pinned);

        try
        {
            var entry = handle.AddrOfPinnedObject();

            var exit = entry + Marshal.SizeOf<HookEvent>();

            var allocated = AllocationHelper.GetAllocatedBytes(() =>
            {
                dispatcher.OnHook(entry, IntPtr.Zero, IntPtr.Zero);

                dispatcher.OnHook(exit, IntPtr.Zero, IntPtr.Zero);
            });

            Assert.Null(dispatcher.Failure);
            Assert.Equal(0, allocated);
        }
        finally
        {
            handle.Free();
        }
    }

    private sealed class Hook(params TraceHookFunction[] functions) : ITraceHook
    {
        public IEnumerable<TraceHookFunction> Functions { get; } = functions;
    }
}
