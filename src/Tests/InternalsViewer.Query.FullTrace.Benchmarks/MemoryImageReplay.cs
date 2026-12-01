using System.Runtime.InteropServices;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Interfaces;

namespace InternalsViewer.Query.FullTrace.Benchmarks;

internal sealed class MemoryImageReplay(ulong baseAddress, int size) : ITraceReplay
{
    public EngineLayout Layout { get; } = EngineLayout.Latest;

    public TraceHookFrame[] Frames { get; set; } = [];

    private ulong BaseAddress { get; } = baseAddress;

    private byte[] Image { get; } = new byte[size];

    private ulong[] StackArguments { get; } = new ulong[TraceHookArgumentReader.StackSlotCount];

    public MemoryImageReplay Write<T>(ulong address, T value) where T : unmanaged
    {
        MemoryMarshal.Write(Image.AsSpan(GetOffset(address)), in value);

        return this;
    }

    public int Read(ulong address, Span<byte> destination)
    {
        if (address < BaseAddress || address - BaseAddress >= (ulong)Image.Length)
        {
            return 0;
        }

        var source = Image.AsSpan(GetOffset(address));

        var count = Math.Min(source.Length, destination.Length);

        source[..count].CopyTo(destination);

        return count;
    }

    public bool WatchFrame(uint thread, ulong frame) => true;

    public ReadOnlySpan<TraceHookFrame> GetFrames(uint thread) => Frames;

    public ReadOnlySpan<ulong> GetStackArguments(in TraceHookCall call)
    {
        TraceHookArgumentReader.ReadStackArguments(this, call, StackArguments);

        return StackArguments;
    }

    private int GetOffset(ulong address) => checked((int)(address - BaseAddress));
}
