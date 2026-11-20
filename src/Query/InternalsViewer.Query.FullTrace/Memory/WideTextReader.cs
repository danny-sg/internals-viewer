using System.Text;
using InternalsViewer.Query.Extensions;

namespace InternalsViewer.Query.FullTrace.Memory;

public static class WideTextReader
{
    private const int MaximumLength = 128;

    private const char FirstPrintable = ' ';

    public static string? Read(ITraceMemoryReader memory, ulong address)
    {
        if (address == 0)
        {
            return null;
        }

        var text = new StringBuilder();

        for (var index = 0; index < MaximumLength; index++)
        {
            if (!memory.TryRead(address + (ulong)(index * sizeof(char)), out ushort character) || character < FirstPrintable)
            {
                break;
            }

            text.Append((char)character);
        }

        return text.Length > 0 ? text.ToString() : null;
    }
}
