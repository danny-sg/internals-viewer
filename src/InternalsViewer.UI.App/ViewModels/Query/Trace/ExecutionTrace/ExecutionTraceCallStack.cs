using System.Collections.Generic;
using System.Collections.ObjectModel;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.UI.App.Models.Query.Trace.ExecutionTrace;
using Windows.UI;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

internal static class ExecutionTraceCallStack
{
    public static void Apply(ObservableCollection<ExecutionTraceStackThread> threads,
                             IReadOnlyList<TraceThreadStack> stacks,
                             Func<int, (string Name, Color Colour)?> getCall)
    {
        for (var index = threads.Count - 1; index >= 0; index--)
        {
            if (!Contains(stacks, threads[index].ThreadId))
            {
                threads.RemoveAt(index);
            }
        }

        var row = 0;

        for (var index = 0; index < stacks.Count; index++)
        {
            var stack = stacks[index];

            if (row >= threads.Count || threads[row].ThreadId != stack.ThreadId)
            {
                threads.Insert(row, new ExecutionTraceStackThread(stack.ThreadId));
            }

            Apply(threads[row].Calls, stack.Calls, getCall);

            if (threads[row].Calls.Count == 0)
            {
                threads.RemoveAt(row);
            }
            else
            {
                row++;
            }
        }
    }

    private static void Apply(ObservableCollection<ExecutionTraceStackCall> shown,
                              IReadOnlyList<TraceSpan> spans,
                              Func<int, (string Name, Color Colour)?> getCall)
    {
        var count = 0;

        for (var index = 0; index < spans.Count; index++)
        {
            var span = spans[index];

            if (count < shown.Count && shown[count].Span == span)
            {
                count++;

                continue;
            }

            if (getCall(span.ReplayNodeIndex) is not { } call)
            {
                continue;
            }

            Truncate(shown, count);

            shown.Add(new ExecutionTraceStackCall(span, call.Name, call.Colour, count > 0));

            count++;
        }

        Truncate(shown, count);
    }

    private static void Truncate(ObservableCollection<ExecutionTraceStackCall> shown, int count)
    {
        while (shown.Count > count)
        {
            shown.RemoveAt(shown.Count - 1);
        }
    }

    private static bool Contains(IReadOnlyList<TraceThreadStack> stacks, uint threadId)
    {
        for (var index = 0; index < stacks.Count; index++)
        {
            if (stacks[index].ThreadId == threadId)
            {
                return true;
            }
        }

        return false;
    }
}
