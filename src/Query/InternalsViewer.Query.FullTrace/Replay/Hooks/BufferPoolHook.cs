using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Internals.Engine.Parsers;
using InternalsViewer.Internals.Services.Pages.Parsers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Enums;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Interfaces;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Replay.Hooks;

/// <summary>
/// Hook to capture BUF buffer pool structure
/// </summary>
/// <remarks>
/// The buffer pool contains 8 KB frames that are slots for pages to be loaded into. It manages the frames with an array of BUF structures,
/// one for each frame.
///
/// BUFs are the link between a database + page address (e.g. 1:200) and the memory address for the frame that is currently holding that
/// page.
///
/// Query execution uses the BUF to get the address of the frame holding a page at that point in time, and may also hold addresses inside
/// the frame directly, such as the address of a record. The latch in the BUF keeps the page in its frame and protects its bytes while the
/// page is being read or changed.
///
/// Page contents are not captured in the trace, but every page access goes through the page’s BUF. Capturing the BUF gives the frame
/// address, page address and database, because all three are fields of the BUF.
///
/// Two function types are hooked:
///
/// - Get       - functions returning a BUF. The frame, page, file and database are read from the BUF fields at the return point.
///
/// - PostRead  - page read completion. The frame and page number arguments are captured at entry and validated against the frame's page
///               header at return. These calls carry a File Control Block rather than a database id - the database is resolved later by
///               correlation, when a Get observes the same frame holding the same page the BUF's database id is recorded against the FCB,
///               and Build applies it to the reads.
///
/// Frames are ignored unless they are page size aligned and, for reads, the frame header matches the expected page number.
///
/// The hook produces the TraceBufferPool of frame/page/database entries (Build) and the BUF descriptors seen, as memory blocks
/// (GetBuffers).
/// </remarks>
internal sealed class BufferPoolHook(AddressTable<BufferPoolFunctionType> functions) : ITraceHook
{
    private const int FileControlBlockArgument = 0;

    private const int FrameArgument = 1;

    private const int PageNumberArgument = 2;

    private const int LatchArgument = 0;

    public IEnumerable<TraceHookFunction> Functions
        => functions.Select(f => new TraceHookFunction(f.Key,
                                                       f.Value == BufferPoolFunctionType.LatchRelease
                                                           ? TraceHookEvents.Entry
                                                           : TraceHookEvents.Entry | TraceHookEvents.Return));

    private ReplayBufferPool Pages { get; } = new();

    private Dictionary<(uint Thread, ulong Id), CallStart> Starts { get; } = [];

    private List<PageRead> Reads { get; } = [];

    private Dictionary<ulong, PageRead> LatestReads { get; } = [];

    private Dictionary<ulong, ushort> FileDatabases { get; } = [];

    private Dictionary<ulong, (uint Thread, TracePosition Position, int Size)> Buffers { get; } = [];

    private Dictionary<ulong, bool[]> Captured { get; } = [];

    private List<ReplayBufferSnapshot> Snapshots { get; } = [];

    private HashSet<(ulong Frame, PageAddress Page)> Layouts { get; } = [];

    private Dictionary<ulong, FrameLayout> PendingLayouts { get; } = [];

    private static int MaximumSlotCount => (PageData.Size - PageHeader.Size) / sizeof(ushort);

    public ReplayBufferPool Build()
    {
        foreach (var read in Reads)
        {
            if (FileDatabases.TryGetValue(read.FileControlBlock, out var databaseId))
            {
                Pages.AddSighting(new TraceBufferPage(read.Frame, read.Page, databaseId, read.Position));

                if (read.Layout is { Offsets: { } offsets } layout && Layouts.Add((read.Frame, read.Page)))
                {
                    Pages.AddLayout(read.Page, databaseId, offsets, layout.Type);
                }
            }
        }

        foreach (var buffer in PendingLayouts.Keys.ToList())
        {
            FinishLayout(buffer);
        }

        return Pages;
    }

    public MemoryBlock[] GetBufferBlocks()
        => [.. Buffers.Select(b => new MemoryBlock(b.Key, (ulong)b.Value.Size, b.Value.Thread, b.Value.Position, TracePosition.Unknown))];

    public ReplayBufferSnapshot[] GetBufferSnapshots() => [.. Snapshots];

    public void OnEntry(in TraceHookCall call, ITraceReplay replay)
    {
        var type = functions.TryGetValue(call.FunctionAddress, out var value) ? value : BufferPoolFunctionType.Get;

        if (type == BufferPoolFunctionType.LatchRelease)
        {
            OnLatchRelease(call, replay);

            return;
        }

        Starts[(call.Thread, call.CallId)] = type == BufferPoolFunctionType.PostRead && call.Arguments.Length > PageNumberArgument
            ? new CallStart(call.Position,
                            call.Arguments[FileControlBlockArgument],
                            call.Arguments[FrameArgument],
                            (uint)call.Arguments[PageNumberArgument])
            : new CallStart(call.Position, 0, 0, 0);
    }

    public void OnAbandoned(in TraceHookCall call) => Starts.Remove((call.Thread, call.CallId));

    public void OnReturn(in TraceHookCall call, ITraceReplay replay)
    {
        var start = Starts.Remove((call.Thread, call.CallId), out var entry) ? entry : new CallStart(call.Position, 0, 0, 0);

        if (IsPostRead(call))
        {
            AddRead(start, replay);
        }
        else
        {
            AddGet(call, start.Position, replay);
        }
    }

    private void AddRead(CallStart start, ITraceReplay replay)
    {
        if (start.Frame == 0
            || start.Frame % PageData.Size != 0
            || !replay.TryRead(start.Frame + PageHeaderParser.PageAddressOffset, out uint pageId)
            || pageId != start.PageNumber
            || !replay.TryRead(start.Frame + PageHeaderParser.PageAddressOffset + sizeof(uint), out short fileId))
        {
            return;
        }

        var page = new PageAddress(fileId, (int)pageId);

        var layout = new FrameLayout(start.Frame, page, 0);

        layout.Update(replay);

        var read = new PageRead(start.FileControlBlock, start.Frame, page, start.Position, layout);

        Reads.Add(read);

        LatestReads[read.Frame] = read;
    }

    private void AddGet(in TraceHookCall call, TracePosition start, ITraceReplay replay)
    {
        var buffer = call.ReturnValue;

        var layout = replay.Layout.Buffer;

        Span<byte> pageBytes = stackalloc byte[PageAddress.Size];

        if (buffer == 0
            || !replay.TryRead(buffer, layout.FrameField, out ulong frame)
            || frame == 0
            || frame % PageData.Size != 0
            || replay.Read(buffer + (ulong)layout.PageField.Offset, pageBytes) != PageAddress.Size
            || !replay.TryRead(buffer, layout.DatabaseIdField, out ushort databaseId))
        {
            return;
        }

        var page = PageAddressParser.Parse(pageBytes);

        if (LatestReads.TryGetValue(frame, out var read) && read.Page == page)
        {
            FileDatabases[read.FileControlBlock] = databaseId;
        }

        Pages.AddSighting(new TraceBufferPage(frame, page, databaseId, start, buffer));

        TrackLayout(buffer, frame, page, databaseId, replay);

        if (!Buffers.TryGetValue(buffer, out var first) || start < first.Position)
        {
            Buffers[buffer] = (call.Thread, start, layout.Size);
        }

        AddSnapshots(buffer, call.Thread, start, call.Position, layout.Size, replay);
    }

    private void AddSnapshots(ulong buffer, uint thread, TracePosition start, TracePosition position, int size, ITraceReplay replay)
    {
        if (!Captured.TryGetValue(buffer, out var captured))
        {
            captured = new bool[size];

            Captured[buffer] = captured;
        }

        Span<byte> bytes = stackalloc byte[size];

        var offset = Array.IndexOf(captured, false);

        while (offset >= 0)
        {
            var end = Array.IndexOf(captured, true, offset) is >= 0 and var known ? known : size;

            var read = replay.Read(buffer + (ulong)offset, bytes[offset..end]);

            if (read > 0)
            {
                var data = bytes.Slice(offset, read).ToArray();

                Snapshots.Add(new ReplayBufferSnapshot(buffer + (ulong)offset, thread, start, position, data));

                captured.AsSpan(offset, read).Fill(true);
            }

            offset = Array.IndexOf(captured, false, offset + read + (offset + read < end ? 1 : 0));
        }
    }

    private void TrackLayout(ulong buffer, ulong frame, PageAddress page, ushort databaseId, ITraceReplay replay)
    {
        if (Layouts.Contains((frame, page)))
        {
            return;
        }

        if (PendingLayouts.TryGetValue(buffer, out var pending) && (pending.Frame != frame || pending.Page != page))
        {
            FinishLayout(buffer);
        }

        if (!PendingLayouts.TryGetValue(buffer, out var layout))
        {
            layout = new FrameLayout(frame, page, databaseId);

            PendingLayouts[buffer] = layout;
        }

        UpdateLayout(buffer, layout, replay);
    }

    private void OnLatchRelease(in TraceHookCall call, ITraceReplay replay)
    {
        if (call.Arguments.Length > LatchArgument
            && call.Arguments[LatchArgument] - (ulong)replay.Layout.Buffer.LatchWaitersField.Offset is var buffer
            && PendingLayouts.TryGetValue(buffer, out var layout))
        {
            UpdateLayout(buffer, layout, replay);
        }
    }

    private void UpdateLayout(ulong buffer, FrameLayout layout, ITraceReplay replay)
    {
        layout.Update(replay);

        if (layout.IsComplete)
        {
            FinishLayout(buffer);
        }
    }

    private void FinishLayout(ulong buffer)
    {
        if (!PendingLayouts.Remove(buffer, out var layout) || layout.Offsets is not { } offsets)
        {
            return;
        }

        if (Layouts.Add((layout.Frame, layout.Page)))
        {
            Pages.AddLayout(layout.Page, layout.DatabaseId, offsets, layout.Type);
        }
    }

    private bool IsPostRead(in TraceHookCall call)
        => functions.TryGetValue(call.FunctionAddress, out var type) && type == BufferPoolFunctionType.PostRead;

    private readonly record struct CallStart(TracePosition Position, ulong FileControlBlock, ulong Frame, uint PageNumber);

    private readonly record struct PageRead(ulong FileControlBlock,
                                            ulong Frame,
                                            PageAddress Page,
                                            TracePosition Position,
                                            FrameLayout Layout);

    private sealed class FrameLayout(ulong frame, PageAddress page, ushort databaseId)
    {
        public ulong Frame => frame;

        public PageAddress Page => page;

        public ushort DatabaseId => databaseId;

        public PageType Type { get; private set; } = PageType.None;

        public ushort[]? Offsets { get; private set; }

        public bool IsComplete => Type != PageType.None && IsCountKnown && Unknown == 0;

        private bool IsCountKnown { get; set; }

        private int Unknown { get; set; }

        public void Update(ITraceReplay replay)
        {
            if (Type == PageType.None && replay.TryRead(frame + PageHeaderParser.PageTypeOffset, out byte type))
            {
                Type = (PageType)type;
            }

            if (!IsCountKnown)
            {
                if (!replay.TryRead(frame + PageHeaderParser.SlotCountOffset, out ushort count) || count > MaximumSlotCount)
                {
                    Offsets = ReadLeadingOffsets(replay) ?? Offsets;

                    return;
                }

                Offsets = new ushort[count];

                Unknown = count;

                IsCountKnown = true;
            }

            if (Offsets != null)
            {
                for (var slot = 0; slot < Offsets.Length && Unknown > 0; slot++)
                {
                    if (Offsets[slot] == 0 && replay.TryRead(GetSlotAddress(slot), out ushort offset) && offset != 0)
                    {
                        Offsets[slot] = offset;

                        Unknown--;
                    }
                }
            }
        }

        private ushort[]? ReadLeadingOffsets(ITraceReplay replay)
        {
            var offsets = new List<ushort>();

            while (offsets.Count < MaximumSlotCount && replay.TryRead(GetSlotAddress(offsets.Count), out ushort offset) && offset != 0)
            {
                offsets.Add(offset);
            }

            return offsets.Count > 0 ? [.. offsets] : null;
        }

        private ulong GetSlotAddress(int slot) => frame + PageData.Size - (ulong)((slot + 1) * sizeof(ushort));
    }
}
