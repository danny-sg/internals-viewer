using System.Runtime.InteropServices;

namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal static partial class SleepHelper
{
    private const uint SystemRequired = 0x00000001;

    private const uint Continuous = 0x80000000;

    public static void KeepSystemAwake()
    {
        if (SetThreadExecutionState(Continuous | SystemRequired) == 0)
        {
            Console.WriteLine("Could not keep the computer awake. It may sleep during the run");
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint state);
}
