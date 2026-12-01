using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Interfaces;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Replay.Native.Enums;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Hooks;

[MemoryDiagnoser]
public unsafe class TraceHookDispatcherBenchmarks
{
    private const int EventCount = 1 << 12;

    private const int HookCount = 6;

    private const int FunctionCount = 32;

    private const ulong FunctionBase = 0x7FF6_1000_0000;

    private const ulong InstanceBase = 0x1F4_0000_0000;

    private TraceHookDispatcher Dispatcher { get; set; } = null!;

    private HookEvent* Events { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var hooks = new ITraceHook[HookCount];

        for (var hook = 0; hook < HookCount; hook++)
        {
            hooks[hook] = new ArgumentReadHook(GetFunctions(hook));
        }

        Dispatcher = new TraceHookDispatcher(hooks, EngineLayout.Latest);

        Events = (HookEvent*)NativeMemory.AllocZeroed((nuint)EventCount, (nuint)sizeof(HookEvent));

        for (var index = 0; index < EventCount; index++)
        {
            var function = Dispatcher.Functions[index / 2 % Dispatcher.Functions.Length];

            var hookEvent = Events + index;

            hookEvent->FunctionAddress = function.Address;

            hookEvent->HookMask = function.HookMask;

            hookEvent->Type = index % 2 == 0 ? HookEventType.Entry : HookEventType.Return;

            hookEvent->CallId = (ulong)(index / 2) + 1;

            hookEvent->CallIndex = (uint)(index / 2);

            hookEvent->Thread = 1;

            hookEvent->Sequence = (ulong)index;

            hookEvent->Instructions = (ulong)index * 16;

            hookEvent->Arguments[0] = InstanceBase + (ulong)(index / 2) * 0x40;

            hookEvent->ReturnValue = (ulong)(index % 2);
        }
    }

    [GlobalCleanup]
    public void Cleanup() => NativeMemory.Free(Events);

    [Benchmark(OperationsPerInvoke = EventCount)]
    public void Dispatch_Hook_Events()
    {
        for (var index = 0; index < EventCount; index++)
        {
            Dispatcher.OnHook((IntPtr)(Events + index), IntPtr.Zero, IntPtr.Zero);
        }
    }

    private static TraceHookFunction[] GetFunctions(int hook)
    {
        var functions = new List<TraceHookFunction>();

        for (var function = 0; function < FunctionCount; function++)
        {
            if ((function + hook) % 2 == 0)
            {
                functions.Add(new TraceHookFunction(FunctionBase + (ulong)function * 0x100,
                                                    TraceHookEvents.Entry | TraceHookEvents.Return));
            }
        }

        return [.. functions];
    }

    private sealed class ArgumentReadHook(TraceHookFunction[] functions) : ITraceHook
    {
        public IEnumerable<TraceHookFunction> Functions => functions;

        private ulong Total { get; set; }

        public void OnEntry(in TraceHookCall call, ITraceReplay replay) => Total += call.Arguments[0];

        public void OnReturn(in TraceHookCall call, ITraceReplay replay) => Total += call.ReturnValue;
    }
}
