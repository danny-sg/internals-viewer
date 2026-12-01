using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Export;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Timeline;

public sealed partial class TraceTimeline
{
    private const int FormatVersion = 4;

    private TraceTimeline(IReadOnlyList<TraceTimelineThread> threads,
                          TraceNodeMap nodes,
                          TraceScale scale,
                          TracePoint start,
                          TracePoint end)
    {
        Threads = threads;
        Nodes = nodes;
        Scale = scale;
        SpanCount = threads.Sum(t => t.CallCount);
        Start = start;
        End = end;
    }

    internal static bool IsSupported(BinaryReader reader) => reader.ReadInt32() == -FormatVersion;

    internal static TraceTimeline Read(BinaryReader reader, IReadOnlyList<CallTreeNode> nodesById)
    {
        if (!IsSupported(reader))
        {
            throw new InvalidDataException("The trace timeline was exported in an earlier format and must be re-recorded");
        }

        var scale = new TraceScale(reader.ReadDouble());

        var start = TracePointExport.Read(reader);

        var end = TracePointExport.Read(reader);

        var nodes = TraceNodeMap.Read(reader, nodesById);

        var threads = new TraceTimelineThread[reader.ReadInt32()];

        for (var index = 0; index < threads.Length; index++)
        {
            var threadId = reader.ReadUInt32();

            var calls = reader.ReadInt64();

            var clock = TraceThreadClock.Read(reader);

            var store = new TraceSpanStore(checked((int)calls));

            var rows = new TraceTimelineRow[reader.ReadInt32()];

            var offset = 0;

            for (var depth = 0; depth < rows.Length; depth++)
            {
                rows[depth] = TraceTimelineRow.Read(reader, scale, clock, store, offset);

                offset += rows[depth].Count;
            }

            threads[index] = new TraceTimelineThread(threadId, clock, store, rows, calls);
        }

        var timeline = new TraceTimeline(threads, nodes, scale, start, end);

        timeline.SetCuts();

        return timeline;
    }

    internal void Write(BinaryWriter writer, Func<CallTreeNode, int> getId)
    {
        writer.Write(-FormatVersion);

        writer.Write(Scale.StepsPerSequence);

        TracePointExport.Write(writer, Start);

        TracePointExport.Write(writer, End);

        Nodes.Write(writer, getId);

        writer.Write(Threads.Count);

        foreach (var thread in Threads)
        {
            writer.Write(thread.ThreadId);

            writer.Write(thread.CallCount);

            thread.Clock.Write(writer);

            writer.Write(thread.Rows.Count);

            foreach (var row in thread.Rows)
            {
                row.Write(writer);
            }
        }
    }
}
