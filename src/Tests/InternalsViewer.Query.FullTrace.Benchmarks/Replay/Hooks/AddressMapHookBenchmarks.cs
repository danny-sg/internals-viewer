using BenchmarkDotNet.Attributes;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Replay.Hooks;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Replay.Hooks;

[MemoryDiagnoser]
public class AddressMapHookBenchmarks
{
    private const int ObjectCount = 1 << 12;

    private const int VisitCount = 1 << 14;

    private const int FrameCount = 1 << 12;

    private const int ClassCount = 16;

    private const int ObjectSize = 0x40;

    private const int StackSize = 0x1000;

    private const int StackObjectOffset = 0x20;

    private const int StackFrameSize = 0x100;

    private const uint Thread = 1;

    private const ulong Allocate = 0x7FF6_1000_1000;

    private const ulong Visit = 0x7FF6_1000_2000;

    private const ulong Construct = 0x7FF6_1000_3000;

    private const ulong VtableBase = 0x7FF6_2000_0000;

    private const ulong HeapBase = 0x1F4_0000_0000;

    private const ulong StackPointer = HeapBase + (ulong)ObjectCount * ObjectSize;

    private const ulong StackObject = StackPointer + StackObjectOffset;

    private MemoryImageReplay Replay { get; set; } = null!;

    private Dictionary<ulong, string> Vtables { get; set; } = [];

    private ulong[] HeapArguments { get; set; } = [];

    private ulong[] StackArguments { get; set; } = [];

    private AddressMapHook MappedHook { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        Replay = new MemoryImageReplay(HeapBase, ObjectCount * ObjectSize + StackSize) { Frames = new TraceHookFrame[1] };

        Vtables = [];

        for (var index = 0; index < ClassCount; index++)
        {
            Vtables[GetVtable(index)] = $"Class{index}";
        }

        HeapArguments = new ulong[ObjectCount * ArgumentLayout.RegisterCount];

        for (var index = 0; index < ObjectCount; index++)
        {
            Replay.Write(GetObject(index), GetVtable(index % ClassCount));

            HeapArguments[index * ArgumentLayout.RegisterCount] = GetObject(index);

            HeapArguments[index * ArgumentLayout.RegisterCount + 1] = GetObject((index + 1) % ObjectCount);

            HeapArguments[index * ArgumentLayout.RegisterCount + 2] = (ulong)index;
        }

        StackArguments = [StackObject, 0, 0, 0];

        MappedHook = CreateHook();

        MapHeapObjects(MappedHook);

        if (MappedHook.Build().Count != ObjectCount)
        {
            throw new InvalidOperationException("The heap objects were not mapped");
        }
    }

    [Benchmark(OperationsPerInvoke = VisitCount)]
    public void Visit_Mapped_Objects()
    {
        for (var index = 0; index < VisitCount; index++)
        {
            var callId = (ulong)(ObjectCount * 2 + index);

            MappedHook.OnEntry(GetHeapCall(Visit, index % ObjectCount, callId), Replay);
        }
    }

    [Benchmark(OperationsPerInvoke = ObjectCount)]
    public int Map_Heap_Objects()
    {
        var hook = CreateHook();

        MapHeapObjects(hook);

        return hook.Build().Count;
    }

    [Benchmark(OperationsPerInvoke = FrameCount)]
    public int Map_Stack_Objects()
    {
        var hook = CreateHook();

        for (var frame = 0; frame < FrameCount; frame++)
        {
            var callId = (ulong)frame + 1;

            Replay.Frames[0] = new TraceHookFrame(callId, StackPointer + StackFrameSize, 0, 0);

            hook.OnEntry(GetStackCall(Construct, callId), Replay);

            hook.OnFrameEnded(GetStackCall(Construct, callId));
        }

        return hook.Build().Count;
    }

    private static ulong GetObject(int index) => HeapBase + (ulong)index * ObjectSize;

    private static ulong GetVtable(int index) => VtableBase + (ulong)index * 0x100;

    private AddressMapHook CreateHook()
    {
        var operations = AddressMapHook.GetOperations([
                                                          new AddressMapFunction(Visit, AddressMapOperation.Visited),
                                                          new AddressMapFunction(Construct, AddressMapOperation.Constructed)
                                                      ]);

        return new AddressMapHook(operations, [new AddressMapFunction(Allocate, AddressMapOperation.Allocated)], Vtables);
    }

    private void MapHeapObjects(AddressMapHook hook)
    {
        for (var index = 0; index < ObjectCount; index++)
        {
            hook.OnReturn(GetHeapCall(Allocate, index, (ulong)index * 2 + 1, GetObject(index)), Replay);

            hook.OnEntry(GetHeapCall(Visit, index, (ulong)index * 2 + 2), Replay);
        }
    }

    private TraceHookCall GetHeapCall(ulong function, int index, ulong callId, ulong returnValue = 0) => new()
    {
        FunctionAddress = function,
        CallId = callId,
        CallIndex = (uint)callId,
        Thread = Thread,
        Arguments = HeapArguments.AsSpan(index * ArgumentLayout.RegisterCount, ArgumentLayout.RegisterCount),
        ReturnValue = returnValue,
        StackPointer = StackPointer,
        Position = new TracePosition(callId, 0)
    };

    private TraceHookCall GetStackCall(ulong function, ulong callId) => new()
    {
        FunctionAddress = function,
        CallId = callId,
        CallIndex = (uint)callId,
        Thread = Thread,
        Arguments = StackArguments,
        StackPointer = StackPointer,
        Position = new TracePosition(callId, 0)
    };
}
