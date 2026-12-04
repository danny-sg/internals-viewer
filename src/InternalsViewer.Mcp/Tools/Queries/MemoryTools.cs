using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.MemoryObject;
using System.Buffers.Binary;
using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using InternalsViewer.Mcp.Documents;
using InternalsViewer.Mcp.Formatting;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Timeline;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace InternalsViewer.Mcp.Tools.Queries;

[McpServerToolType]
public sealed class MemoryTools(McpDocumentResolver documents)
{
    private const string DocumentDescription = "Query tab id from list_tabs; the active Query tab when omitted";

    private static readonly TracePosition EndOfTrace = new(TracePosition.MaximumSequence, 0);

    private McpDocumentResolver Documents { get; } = documents;

    [McpServerTool(Name = "query_memory", ReadOnly = true)]
    [Description("Full Trace memory: allocations and frees per thread, peak memory in use, and the memory map grouped by class")]
    public async Task<string> Memory([Description("Regex over class name or allocation site to list matching memory map entries")]
                                     string? grep = null,
                                     [Description("Maximum rows to list")] int limit = 40,
                                     [Description(DocumentDescription)] string? document = null,
                                     CancellationToken cancellationToken = default)
    {
        var scope = await Documents.ResolveAsync(document, cancellationToken);

        var trace = scope.RequireTrace();

        var memory = trace.Allocation;

        var timeline = trace.Store.Timeline;

        var builder = new StringBuilder();

        var table = new TextTable("Thread", "Allocations", "Allocated", "Freed");

        foreach (var thread in timeline.Threads)
        {
            var allocations = memory.GetAllocations(thread.ThreadId).ToList();

            var freed = memory.GetFreedDuring(thread.ThreadId, timeline.Start.Position, EndOfTrace);

            if (allocations.Count == 0 && freed == 0)
            {
                continue;
            }

            table.Add(thread.ThreadId,
                      allocations.Count,
                      Format.Bytes(allocations.Aggregate(0ul, (sum, a) => sum + a.Bytes)),
                      Format.Bytes(freed));
        }

        if (table.Count == 0)
        {
            builder.AppendLine("no allocations recorded in the trace");
        }
        else
        {
            table.Write(builder);
        }

        if (memory.HasAllocations)
        {
            builder.AppendLine();

            builder.AppendLine($"in use: peak {Format.Bytes(memory.GetPeakInUseDuring(timeline.Start.Position, EndOfTrace))}");
        }

        if (memory.HasWorkspace)
        {
            var workspacePeak = memory.GetPeakWorkspaceDuring(timeline.Start.Position, EndOfTrace);

            builder.AppendLine($"workspace (grant) memory: peak {Format.Bytes(workspacePeak)}");
        }

        if (trace.AddressMap.Count > 0)
        {
            builder.AppendLine();

            AppendAddressMap(builder, scope, trace, grep, null, "class", 90, limit);
        }

        return builder.ToString();
    }

    [McpServerTool(Name = "query_addressmap", ReadOnly = true)]
    [Description("Full Trace memory map: allocations labelled by C++ class, allocation site and the SQL Server memory object they " +
                 "came from (MEMOBJ_ type), grouped, and the entries matching a regex or address")]
    public async Task<string> AddressMap([Description("Regex over class name, allocation site or memory object to list matching entries")]
                                        string? grep = null,
                                        [Description("Hex address to list the entries of one block")] string? address = null,
                                        [Description("How to group the totals: class, site, memoryobject or operation")]
                                        string by = "class",
                                        [Description("Truncate long template class names to this width")] int width = 90,
                                        [Description("Maximum rows to list")] int limit = 40,
                                        [Description(DocumentDescription)] string? document = null,
                                        CancellationToken cancellationToken = default)
    {
        var scope = await Documents.ResolveAsync(document, cancellationToken);

        var trace = scope.RequireTrace();

        if (trace.AddressMap.Count == 0)
        {
            return "no memory map in the trace";
        }

        var builder = new StringBuilder();

        AppendAddressMap(builder, scope, trace, grep, address is null ? null : Parse.Hex(address), by, width, limit);

        return builder.ToString();
    }

    [McpServerTool(Name = "query_memoryhistory", ReadOnly = true)]
    [Description("Full Trace memory history: the blocks the query wrote to, and for one block every write with its writer, value " +
                 "and field offset, or every call that read it")]
    public async Task<string> MemoryHistory([Description("Block number (#) whose writes or reads to show")] int? block = null,
                                            [Description("Hex iterator object address: only blocks belonging to this iterator")]
                                            string? iterator = null,
                                            [Description("Hex address: only the block containing it")] string? address = null,
                                            [Description("Regex over the allocating function, for example CBpBatch::")]
                                            string? allocatedIn = null,
                                            [Description("Only blocks of this type: iterator, inline or stack")] string? blockType = null,
                                            [Description("Block order: index, writes or reads")] string sort = "index",
                                            [Description("With block, only writes at this offset or reads covering it, decimal or 0x hex")]
                                            string? field = null,
                                            [Description("With block, list the calls that read it instead of the writes")]
                                            bool reads = false,
                                            [Description("With block, first write or read to show")] int offset = 0,
                                            [Description("With block, how many writers and fields to summarise")] int writers = 8,
                                            [Description("Truncate function names to this width")] int width = 70,
                                            [Description("Maximum blocks, writes or reads to list")] int limit = 50,
                                            [Description("Keep blocks alive and writes or reads at or after this position, " +
                                                         "hex Sequence:Steps")]
                                            string? from = null,
                                            [Description("Keep blocks alive and writes or reads at or before this position, " +
                                                         "hex Sequence:Steps")]
                                            string? to = null,
                                            [Description(DocumentDescription)] string? document = null,
                                            CancellationToken cancellationToken = default)
    {
        var scope = await Documents.ResolveAsync(document, cancellationToken);

        var trace = scope.RequireTrace();

        var history = trace.MemoryHistory;

        if (history.Blocks.Count == 0)
        {
            return "no memory history in the trace";
        }

        var wantedBlockType = blockType?.ToLowerInvariant();

        if (wantedBlockType is not (null or "iterator" or "inline" or "stack"))
        {
            throw new McpException($"blockType must be iterator, inline or stack, not '{blockType}'.");
        }

        var order = sort.ToLowerInvariant() switch
        {
            "index" or "writes" or "reads" => sort.ToLowerInvariant(),
            _ => throw new McpException($"sort must be index, writes or reads, not '{sort}'.")
        };

        var timeline = trace.Store.Timeline;

        var fromPosition = from is null ? (TracePosition?)null : Parse.Position(from);

        var toPosition = to is null ? (TracePosition?)null : Parse.Position(to);

        var builder = new StringBuilder();

        builder.AppendLine($"memory history: {Format.Number(history.Blocks.Count)} watched blocks, " +
                           $"{Format.Number(history.WriteCount)} writes, {Format.Number(history.ReadCount)} reads by call");

        builder.AppendLine("A block is memory the query allocated and wrote to. Type iterator = an operator object, inline = " +
                           "carved from a larger");

        builder.AppendLine("block. Iterator = the operator object the block belongs to (0 when none). Writes are byte changes, " +
                           "each with its writer.");

        builder.AppendLine("Type stack = a local of the allocating function handed to another function, one block for every call " +
                           "of it, read as it");

        builder.AppendLine("is handed over and when that call returns. From and To span all of its calls.");

        builder.AppendLine("Reads = the calls that read the block, one per call, each with the range from the lowest to the highest " +
                           "byte it read.");

        builder.AppendLine("A read is recorded on the memory it lands on, so memory reached through a pointer shows its own reads.");

        var selected = Enumerable.Range(0, history.Blocks.Count).Select(i => (Index: i, Block: history.Blocks[i]));

        if (iterator is not null)
        {
            var wanted = Parse.Hex(iterator);

            selected = selected.Where(b => b.Block.Iterator == wanted || b.Block.Address == wanted);
        }

        if (address is not null)
        {
            var wanted = Parse.Hex(address);

            selected = selected.Where(b => b.Block.Address <= wanted && wanted < b.Block.Address + (ulong)b.Block.Size);
        }

        if (allocatedIn is not null)
        {
            var pattern = Parse.Pattern(allocatedIn);

            selected = selected.Where(b => pattern.IsMatch(GetFunctionName(scope, timeline, b.Block.ReplayNodeIndex)));
        }

        if (wantedBlockType is not null)
        {
            selected = selected.Where(b => GetBlockType(b.Block) == wantedBlockType);
        }

        if (fromPosition is { } alive)
        {
            selected = selected.Where(b => !b.Block.ToPosition.IsKnown || b.Block.ToPosition >= alive);
        }

        if (toPosition is { } until)
        {
            selected = selected.Where(b => b.Block.FromPosition <= until);
        }

        var blocks = selected.ToList();

        if (order == "writes")
        {
            blocks = [.. blocks.OrderByDescending(b => b.Block.WriteCount)];
        }
        else if (order == "reads")
        {
            blocks = [.. blocks.OrderByDescending(b => history.GetReadRange(b.Index).Count)];
        }

        builder.AppendLine($"{blocks.Count} blocks selected");

        var table = new TextTable("#", "Address", "Size", "Type", "Iterator", "Thread", "From", "To", "Writes", "Reads", "Allocated in");

        foreach (var (index, entry) in blocks.Take(limit))
        {
            table.Add(index,
                      Format.Hex(entry.Address),
                      entry.Size,
                      entry.IsStack ? $"stack, {Format.Number(entry.InstanceCount)} calls" : GetBlockType(entry),
                      Format.Hex(entry.Iterator),
                      entry.Thread,
                      Format.Position(entry.FromPosition),
                      Format.Position(entry.ToPosition),
                      entry.WriteCount,
                      history.GetReadRange(index).Count,
                      Format.Truncate(GetFunctionName(scope, timeline, entry.ReplayNodeIndex), width));
        }

        table.Write(builder);

        builder.AppendIfNotEmpty(Format.More(blocks.Count, limit, "raise limit or filter with iterator, address, allocatedIn, blockType"));

        if (block is { } blockIndex)
        {
            if (blockIndex < 0 || blockIndex >= history.Blocks.Count)
            {
                throw new McpException($"No memory history block {blockIndex}; there are {history.Blocks.Count}.");
            }

            var fieldOffset = field is null ? (int?)null : (int)Parse.Integer(field);

            AppendBlock(builder,
                        scope,
                        timeline,
                        history,
                        blockIndex,
                        fieldOffset,
                        reads,
                        offset,
                        writers,
                        limit,
                        fromPosition,
                        toPosition);
        }

        return builder.ToString();
    }

    private static void AppendAddressMap(StringBuilder builder,
                                        McpDocumentScope scope,
                                        TraceResult trace,
                                        string? grep,
                                        ulong? address,
                                        string by,
                                        int width,
                                        int limit)
    {
        var grouping = by.ToLowerInvariant() switch
        {
            "class" or "site" or "memoryobject" or "operation" => by.ToLowerInvariant(),
            _ => throw new McpException($"by must be class, site, memoryobject or operation, not '{by}'.")
        };

        var pattern = grep is null ? null : Parse.Pattern(grep);

        var timeline = trace.Store.Timeline;

        var groups = new Dictionary<string, Group>();

        var operations = new Dictionary<string, int>();

        var matched = new List<AddressMapEntry>();

        var count = 0;

        foreach (var entry in trace.AddressMap.GetEntries())
        {
            count++;

            var operation = entry.Operation.ToString();

            operations[operation] = operations.GetValueOrDefault(operation) + 1;

            var key = grouping switch
            {
                "site" => entry.Site ?? "(no site)",
                "memoryobject" => entry.MemoryObject is { } type ? type: "(no memory object)",
                "operation" => operation,
                _ => entry.ClassName ?? entry.Site ?? "(unlabelled)"
            };

            if (!groups.TryGetValue(key, out var group))
            {
                group = new Group();

                groups[key] = group;
            }

            group.Add(entry);

            var isNamed = pattern is not null
                          && pattern.IsMatch($"{entry.ClassName} {entry.Site} {entry.MemoryObject} {GetMemoryObjectName(entry)}");

            if (isNamed || (address is { } wanted && entry.Address == wanted))
            {
                matched.Add(entry);
            }
        }

        builder.AppendLine($"memory map: {Format.Number(count)} entries; " +
                           string.Join(", ", operations.OrderByDescending(o => o.Value).Select(o => $"{o.Key} {Format.Number(o.Value)}")));

        builder.AppendLine("An entry is one labelling of an address: Allocated at its allocation, Constructed when a constructor " +
                           "ran on it,");

        builder.AppendLine("Declared when a call declared its type, Visited when a method ran on it. Blocks counts distinct addresses.");

        var heading = grouping switch
        {
            "site" => "Allocation site",
            "memoryobject" => "Memory object",
            "operation" => "Operation",
            _ => "Class or site"
        };

        var table = new TextTable(heading, "Entries", "Blocks", "Bytes");

        foreach (var (name, group) in groups.OrderByDescending(g => g.Value.Bytes).Take(limit))
        {
            table.Add(Format.Truncate(name, width), group.Entries, group.Addresses.Count, Format.Bytes(group.Bytes));
        }

        table.Write(builder);

        if (matched.Count == 0)
        {
            return;
        }

        builder.AppendLine();

        builder.AppendLine($"{matched.Count} entries matching:");

        foreach (var entry in matched.OrderBy(e => e.Address).ThenBy(e => e.FromPosition).Take(limit))
        {
            var memoryObject = GetMemoryObjectName(entry) is { } name ? $"from {name} " : string.Empty;

            builder.AppendLine($"  {Format.Hex(entry.Address)} {Format.Bytes(entry.Bytes)} {entry.Operation} " +
                               $"{Format.Truncate(entry.ClassName, width)} {entry.Site ?? string.Empty} {memoryObject}" +
                               $"thread {entry.Thread} " +
                               $"{Format.Position(entry.FromPosition)} to {Format.Position(entry.ToPosition)} " +
                               $"owner {Format.Hex(entry.Owner)} " +
                               $"in {GetFunctionName(scope, timeline, entry.ReplayNodeIndex)}");
        }

        builder.AppendIfNotEmpty(Format.More(matched.Count, limit, "raise limit or narrow grep"));
    }

    private static string? GetMemoryObjectName(AddressMapEntry entry)
        => entry.MemoryObject is { } type ? type : null;

    private static void AppendBlock(StringBuilder builder,
                                    McpDocumentScope scope,
                                    TraceTimeline timeline,
                                    MemoryHistoryStore history,
                                    int block,
                                    int? field,
                                    bool isReads,
                                    int offset,
                                    int writers,
                                    int limit,
                                    TracePosition? fromPosition,
                                    TracePosition? toPosition)
    {
        var entry = history.Blocks[block];

        var writes = history.GetWrites(block);

        var reads = history.GetReads(block);

        var byWriter = new Dictionary<string, int>();

        var byField = new Dictionary<(int Offset, int Length), int>();

        foreach (var write in writes)
        {
            var writer = GetFunctionName(scope, timeline, write.ReplayNodeIndex);

            byWriter[writer] = byWriter.GetValueOrDefault(writer) + 1;

            byField[(write.Offset, write.Length)] = byField.GetValueOrDefault((write.Offset, write.Length)) + 1;
        }

        var byReader = new Dictionary<string, int>();

        var byRange = new Dictionary<(int Offset, int Length), int>();

        foreach (var read in reads)
        {
            var reader = GetFunctionName(scope, timeline, read.ReplayNodeIndex);

            byReader[reader] = byReader.GetValueOrDefault(reader) + 1;

            byRange[(read.Offset, read.Length)] = byRange.GetValueOrDefault((read.Offset, read.Length)) + 1;
        }

        builder.AppendLine();

        builder.AppendLine($"block {block} {Format.Hex(entry.Address)} size {entry.Size}: " +
                           $"{Format.Number(writes.Count)} writes by {byWriter.Count} functions, " +
                           $"read in {Format.Number(reads.Count)} calls by {byReader.Count} functions");

        builder.AppendLine("writers: " + GetTop(byWriter, writers));

        builder.AppendLine("most written fields (offset/length): " + GetTopRanges(byField, writers));

        if (reads.Count > 0)
        {
            builder.AppendLine("readers (calls): " + GetTop(byReader, writers));

            builder.AppendLine("most read ranges (offset/length): " + GetTopRanges(byRange, writers));
        }

        builder.AppendLine();

        if (isReads)
        {
            AppendReads(builder, scope, timeline, reads, field, offset, limit, fromPosition, toPosition);

            return;
        }

        builder.AppendLine("writes (use offset and limit to page, field to follow one offset):");

        var shown = 0;

        for (var index = Math.Max(offset, 0); index < writes.Count; index++)
        {
            var write = writes[index];

            if ((fromPosition is { } first && write.Position < first) || (toPosition is { } last && write.Position > last))
            {
                continue;
            }

            if (field is { } wantedOffset && write.Offset != wantedOffset)
            {
                continue;
            }

            var data = history.GetBytes(write);

            var value = GetValue(data);

            builder.AppendLine($"  {Format.Position(write.Position)} +0x{write.Offset:X} {write.Type} {Convert.ToHexStringLower(data)}" +
                               (value is { } number ? $" (= {Format.Hex(number)})" : string.Empty) +
                               $" by {GetFunctionName(scope, timeline, write.ReplayNodeIndex)} call {write.CallIndex}");

            shown++;

            if (shown >= limit)
            {
                builder.AppendLine($"  (stopped after {limit} writes)");

                break;
            }
        }
    }

    private static void AppendReads(StringBuilder builder,
                                    McpDocumentScope scope,
                                    TraceTimeline timeline,
                                    IReadOnlyList<MemoryHistoryRead> reads,
                                    int? field,
                                    int offset,
                                    int limit,
                                    TracePosition? fromPosition,
                                    TracePosition? toPosition)
    {
        builder.AppendLine("reads, one per call: its first read, the range from the lowest to the highest byte it read and how many " +
                           "reads it made");

        builder.AppendLine("(use offset and limit to page, field to keep the ranges covering one offset):");

        var shown = 0;

        for (var index = Math.Max(offset, 0); index < reads.Count; index++)
        {
            var read = reads[index];

            if ((fromPosition is { } first && read.Position < first) || (toPosition is { } last && read.Position > last))
            {
                continue;
            }

            if (field is { } wantedOffset && (wantedOffset < read.Offset || wantedOffset >= read.Offset + read.Length))
            {
                continue;
            }

            builder.AppendLine($"  {Format.Position(read.Position)} +0x{read.Offset:X}/{read.Length} x{Format.Number(read.Count)}" +
                               $" by {GetFunctionName(scope, timeline, read.ReplayNodeIndex)} call {read.CallIndex}");

            shown++;

            if (shown >= limit)
            {
                builder.AppendLine($"  (stopped after {limit} reads)");

                break;
            }
        }
    }

    private static string GetTop(Dictionary<string, int> counts, int count)
        => string.Join(", ", counts.OrderByDescending(c => c.Value).Take(count).Select(c => $"{c.Key} x{Format.Number(c.Value)}"));

    private static string GetTopRanges(Dictionary<(int Offset, int Length), int> counts, int count)
        => string.Join(", ",
                       counts.OrderByDescending(c => c.Value)
                             .Take(count)
                             .Select(c => $"+0x{c.Key.Offset:X}/{c.Key.Length} x{Format.Number(c.Value)}"));

    private static ulong? GetValue(ReadOnlySpan<byte> data) => data.Length switch
    {
        1 => data[0],
        2 => BinaryPrimitives.ReadUInt16LittleEndian(data),
        4 => BinaryPrimitives.ReadUInt32LittleEndian(data),
        8 => BinaryPrimitives.ReadUInt64LittleEndian(data),
        _ => null
    };

    private static string GetFunctionName(McpDocumentScope scope, TraceTimeline timeline, int replayNodeIndex)
        => timeline.GetNode(replayNodeIndex) is { } node ? scope.Context.GetFunctionName(node) : $"raw node {replayNodeIndex}";

    private static string GetBlockType(MemoryHistoryBlock block)
        => block.IsIterator ? "iterator" : block.IsInline ? "inline" : block.IsStack ? "stack" : string.Empty;

    private sealed class Group
    {
        public int Entries { get; private set; }

        public ulong Bytes { get; private set; }

        public HashSet<ulong> Addresses { get; } = [];

        public void Add(AddressMapEntry entry)
        {
            Entries++;

            Bytes += entry.Bytes;

            Addresses.Add(entry.Address);
        }
    }
}
