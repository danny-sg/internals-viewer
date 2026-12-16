using System.Runtime.InteropServices;

namespace InternalsViewer.Query.FullTrace.Replay.Native;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct FunctionRange(ulong Begin, ulong End, ulong Function)
{
    public FunctionRange Rebase(ulong address) => new(Begin + address, End + address, Function == 0 ? 0 : Function + address);
}
