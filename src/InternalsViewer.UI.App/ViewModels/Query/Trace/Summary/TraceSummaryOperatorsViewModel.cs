using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.UI.App.Models.Query.Trace.Summary;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Summary;

public sealed class TraceSummaryOperatorsViewModel : TraceSummaryPaneViewModel
{
    private const string OperatorsTitle = "Operators";

    private const string NotAvailable = "No Operators";

    private const string ExecutionContextName = "Execution Context";

    private const string CompiledPlanObjectName = "Compiled Plan Object";

    private const string ProfilerName = "Profiler";

    private const string PlanObjectName = "Plan Object";

    private const string InputsName = "Inputs";

    private const string IteratorName = "Iterator";

    private const string OutputsName = "Outputs";

    private const string OperatorKeyPrefix = "operator/";

    private const string StatementKey = "statement";

    private const string ExecutionContextKey = "context";

    private static readonly TimeSpan ValueInterval = TimeSpan.FromMilliseconds(50);

    public TraceSummaryOperatorsViewModel(MemoryHistoryViewModel history, Func<ITraceNavigator> getNavigator)
        : base(OperatorsTitle, history, getNavigator)
    {
        Loader = new PlayheadLoader<LoadedOperators?>(TimeSpan.Zero, Apply, b => IsLoading = b);

        ValueLoader = new PlayheadLoader<LiveValues>(ValueInterval, ApplyValues);
    }

    private PlayheadLoader<LoadedOperators?> Loader { get; }

    private PlayheadLoader<LiveValues> ValueLoader { get; }

    private List<LiveValue> Live { get; set; } = [];

    private TracePosition? Position { get; set; }

    private int Version { get; set; }

    public override void SetPlayhead(TracePosition position)
    {
        if (position == Position)
        {
            return;
        }

        Position = position;

        RequestValues();
    }

    protected override void Build()
    {
        if (!History.IsAvailable)
        {
            EmptyText = NotAvailable;

            return;
        }

        EmptyText = string.Empty;

        var history = History;

        Loader.Request(() => Read(history));
    }

    protected override void Clear()
    {
        Loader.Cancel();

        ValueLoader.Cancel();

        Live = [];
    }

    private static LoadedOperators Read(MemoryHistoryViewModel history)
    {
        var operators = history.IteratorTargets
                               .Where(t => t.Value.Operator?.PlanNodeIdentifier is not null)
                               .GroupBy(t => t.Value.Operator!.PlanNodeIdentifier!.NodeId)
                               .ToDictionary(g => g.Key, g => (Event: g.First().Value.Operator!, Targets: g.ToList()));

        var live = new List<LiveValue>();

        TraceSummaryNode CreateOperator(int nodeId)
        {
            var (operatorEvent, targets) = operators[nodeId];

            var key = OperatorKeyPrefix + nodeId.ToString(CultureInfo.InvariantCulture);

            var iterator = FindTarget(targets, IteratorTargetType.Iterator);

            var profiler = FindTarget(targets, IteratorTargetType.ProfilingIterator);

            var planObject = FindTarget(targets, IteratorTargetType.PlanObject);

            var position = GetPosition(history, targets);

            var setup = GetSetupPosition(history, iterator ?? profiler, position);

            var memory = new MemoryHistoryReader(history.Store, setup);

            var children = new List<TraceSummaryNode>();

            if (planObject is { } compiled)
            {
                children.Add(CreateTarget(history, compiled, CompiledPlanObjectName, position, key, position));
            }

            if (profiler is { } wrapper)
            {
                children.Add(CreateProfiler(history, memory, wrapper, position, key));
            }

            if (iterator is { } own)
            {
                children.Add(CreateIterator(history, memory, nodeId, own, planObject ?? 0, position, key, live));
            }

            children.AddRange(operators.Where(o => o.Value.Event.ParentNodeId == nodeId)
                                       .OrderBy(o => o.Key)
                                       .Select(o => CreateOperator(o.Key)));

            return new TraceSummaryNode(operatorEvent.Label, string.Empty, key)
            {
                Children = children,
                HasChildren = children.Count > 0
            };
        }

        var tops = operators.Where(o => o.Value.Event.ParentNodeId is not { } parent || !operators.ContainsKey(parent))
                            .OrderBy(o => o.Key)
                            .ToList();

        List<TraceSummaryNode> roots = [.. tops.Select(o => CreateOperator(o.Key))];

        if (tops.Count > 0 && CreateExecutionContext(history, tops[0].Value.Targets, roots) is { } context)
        {
            roots = [context];
        }

        if (tops.Count > 0
            && tops[0].Value.Event.PlanNodeIdentifier is { } identifier
            && history.GetStatementName(identifier) is { } statement)
        {
            roots = [new TraceSummaryNode(statement, string.Empty, StatementKey) { Children = roots, HasChildren = true }];
        }

        return new LoadedOperators(roots, live);
    }

    private static ulong? FindTarget(List<KeyValuePair<ulong, IteratorTarget>> targets, IteratorTargetType type)
        => targets.FindIndex(t => t.Value.Type == type) is >= 0 and var index ? targets[index].Key : null;

    private static TracePosition GetPosition(MemoryHistoryViewModel history, List<KeyValuePair<ulong, IteratorTarget>> targets)
    {
        var iterator = targets.Find(t => t.Value.Type == IteratorTargetType.Iterator);

        var block = history.GetIteratorBlock(iterator.Value is null ? targets[0].Key : iterator.Key);

        return block >= 0 ? history.Store.Blocks[block].FromPosition : TracePosition.Unknown;
    }

    private static TracePosition GetSetupPosition(MemoryHistoryViewModel history, ulong? iterator, TracePosition position)
    {
        if (iterator is not { } address)
        {
            return position;
        }

        if (history.GetRowRange(address) is { } range)
        {
            return range.From;
        }

        var block = history.GetIteratorBlock(address);

        return block >= 0 && history.Store.GetWrites(block) is { Count: > 0 } writes ? writes[^1].Position : position;
    }

    private static int GetTargetBlock(MemoryHistoryViewModel history, ulong address, TracePosition position)
        => history.GetIteratorBlock(address) is >= 0 and var block ? block : history.Store.GetBlock(address, position);

    private static TraceSummaryNode? CreateExecutionContext(MemoryHistoryViewModel history,
                                                            List<KeyValuePair<ulong, IteratorTarget>> targets,
                                                            List<TraceSummaryNode> children)
    {
        if ((FindTarget(targets, IteratorTargetType.Iterator) ?? FindTarget(targets, IteratorTargetType.ProfilingIterator))
            is not { } iterator)
        {
            return null;
        }

        var setup = GetSetupPosition(history, iterator, GetPosition(history, targets));

        var memory = new MemoryHistoryReader(history.Store, setup);

        var field = history.Store.Layout.Iterator.ExecutionContextField;

        return memory.TryRead(iterator + (ulong)field.Offset, out ulong context) && context != 0
            ? CreateTarget(history, context, ExecutionContextName, setup, ExecutionContextKey, null, children)
            : null;
    }

    private static TraceSummaryNode CreateProfiler(MemoryHistoryViewModel history,
                                                   MemoryHistoryReader memory,
                                                   ulong profiler,
                                                   TracePosition position,
                                                   string key)
    {
        var profilerKey = $"{key}/{ProfilerName}";

        var children = new List<TraceSummaryNode>();

        var field = history.Store.Layout.Iterator.PlanObjectField;

        if (memory.TryRead(profiler + (ulong)field.Offset, out ulong planObject) && planObject != 0)
        {
            children.Add(CreateTarget(history, planObject, PlanObjectName, position, profilerKey, position));
        }

        if (CreateInputs(history, memory, profiler, position, profilerKey) is { } inputs)
        {
            children.Add(inputs);
        }

        return CreateTarget(history, profiler, ProfilerName, position, key, null, children);
    }

    private static TraceSummaryNode? CreateInputs(MemoryHistoryViewModel history,
                                                  MemoryHistoryReader memory,
                                                  ulong iterator,
                                                  TracePosition position,
                                                  string key)
    {
        var targets = history.IteratorTargets;

        var inputsKey = $"{key}/{InputsName}";

        var inputs = IteratorLayout.GetInputs(memory, iterator, targets)
                                   .Select((a, i) => CreateTarget(history,
                                                                  a,
                                                                  $"{targets[a].TypeName} › {targets[a].Label}",
                                                                  position,
                                                                  $"{inputsKey}/{i}",
                                                                  null))
                                   .ToList();

        return inputs.Count == 0
            ? null
            : new TraceSummaryNode(InputsName, string.Empty, inputsKey) { Children = inputs, HasChildren = true };
    }

    private static TraceSummaryNode CreateIterator(MemoryHistoryViewModel history,
                                                   MemoryHistoryReader memory,
                                                   int nodeId,
                                                   ulong iterator,
                                                   ulong planObject,
                                                   TracePosition position,
                                                   string key,
                                                   List<LiveValue> live)
    {
        var iteratorKey = $"{key}/{IteratorName}";

        var children = new List<TraceSummaryNode>();

        if (history.GetOutputColumns(nodeId) is { Count: > 0 } columns)
        {
            children.Add(CreateOutputs(history, nodeId, columns, iterator, planObject, position, iteratorKey, live));
        }

        children.AddRange(CreateProperties(history, memory, iterator, position, iteratorKey, live));

        return CreateTarget(history, iterator, IteratorName, position, key, null, children);
    }

    private static List<TraceSummaryNode> CreateProperties(MemoryHistoryViewModel history,
                                                           MemoryHistoryReader memory,
                                                           ulong iterator,
                                                           TracePosition position,
                                                           string key,
                                                           List<LiveValue> live)
    {
        var block = GetTargetBlock(history, iterator, position);

        var className = block >= 0 ? history.GetLayoutType(block) : null;

        var properties = new List<TraceSummaryNode>();

        foreach (var field in IteratorLayout.GetDerivedFields(history.Store.Layout, className))
        {
            var propertyKey = $"{key}/{field.Name}";

            if (field is { IsNumber: true, Decoder: null, Length: > 0 and <= sizeof(ulong) })
            {
                var node = new TraceSummaryNode(field.Name, string.Empty, propertyKey) { Block = block, Address = iterator };

                live.Add(new LiveValue(node, m => ReadNumber(m, iterator, field), _ => null));

                properties.Add(node);
            }
            else if (field is { IsPointer: true, Structure: null, IsFunction: false, IsText: false, IsLiteral: false }
                     && memory.TryRead(iterator + (ulong)field.Offset, out ulong target)
                     && target != 0)
            {
                properties.Add(CreateTarget(history, target, field.Name, memory.Position, key, null));
            }
        }

        return properties;
    }

    private static string ReadNumber(MemoryHistoryReader memory, ulong address, MemoryField field)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];

        bytes.Clear();

        if (memory.Read(address + (ulong)field.Offset, bytes[..field.Length]) != field.Length)
        {
            return string.Empty;
        }

        var value = BinaryPrimitives.ReadUInt64LittleEndian(bytes);

        if (field.Format is { } format)
        {
            return format.GetText(memory.Layout, value);
        }

        return field.IsHex ? MemoryValueText.GetHexText(field, value) : $"{value}";
    }

    private static TraceSummaryNode CreateTarget(MemoryHistoryViewModel history,
                                                 ulong address,
                                                 string name,
                                                 TracePosition position,
                                                 string key,
                                                 TracePosition? openAt,
                                                 List<TraceSummaryNode>? children = null)
    {
        var block = GetTargetBlock(history, address, position);

        return new TraceSummaryNode(name, GetBlockText(history, block, address), $"{key}/{name}/{address:X}")
        {
            Block = block,
            Address = address,
            Position = openAt,
            Children = children,
            HasChildren = children is { Count: > 0 }
        };
    }

    private static TraceSummaryNode CreateOutputs(MemoryHistoryViewModel history,
                                                  int nodeId,
                                                  IReadOnlyList<PlanOutputColumn> outputs,
                                                  ulong target,
                                                  ulong planObject,
                                                  TracePosition position,
                                                  string key,
                                                  List<LiveValue> live)
    {
        var names = history.GetOutputColumnNames(target, outputs.Count);

        var planBlock = planObject == 0 ? -1 : GetTargetBlock(history, planObject, position);

        var columns = new List<TraceSummaryNode>(outputs.Count);

        for (var index = 0; index < outputs.Count; index++)
        {
            var column = outputs[index];

            var node = new TraceSummaryNode(names[index], string.Empty, $"{key}/output/{index}")
            {
                Block = planBlock,
                Address = planObject,
                Position = position,
                ColumnType = column.Type
            };

            if (history.GetOutputPath(nodeId, column).Stages is [var stage, ..])
            {
                live.Add(new LiveValue(node,
                                       m => PlanOutputValueReader.Read(m, stage) ?? string.Empty,
                                       m => history.GetOutputRecord(m, stage)));
            }

            columns.Add(node);
        }

        return new TraceSummaryNode(OutputsName, string.Empty, $"{key}/outputs")
        {
            Children = columns,
            HasChildren = columns.Count > 0
        };
    }

    private static string GetBlockText(MemoryHistoryViewModel history, int block, ulong address)
        => block >= 0 && history.Store.Blocks[block].Address == address && history.GetTypeName(block) is { Length: > 0 } type
            ? $"{type} · {GetAddressText(address)}"
            : GetAddressText(address);

    private static LiveValues ReadValues(MemoryHistoryStore store, List<LiveValue> live, TracePosition position)
    {
        var memory = new MemoryHistoryReader(store, position);

        return new LiveValues(live, [.. live.Select(l => l.Read(memory))], [.. live.Select(l => l.GetRecord(memory))]);
    }

    private void Apply(LoadedOperators? loaded)
    {
        if (loaded is not { Roots.Count: > 0 })
        {
            EmptyText = NotAvailable;

            return;
        }

        Live = loaded.Live;

        Roots = loaded.Roots;

        RequestValues();
    }

    private void RequestValues()
    {
        if (Position is not { } position || Live.Count == 0)
        {
            return;
        }

        var live = Live;

        var store = History.Store;

        ValueLoader.Request(() => ReadValues(store, live, position));
    }

    private void ApplyValues(LiveValues values)
    {
        if (!ReferenceEquals(values.Live, Live))
        {
            return;
        }

        var version = ++Version;

        for (var index = 0; index < values.Live.Count; index++)
        {
            if (values.Records[index] is { } record)
            {
                _ = ApplyRecordAsync(values.Live[index].Node, record, version);
            }
            else
            {
                values.Live[index].Node.Value = values.Values[index];
            }
        }
    }

    private async Task ApplyRecordAsync(TraceSummaryNode node, PlanOutputRecord record, int version)
    {
        var value = await History.ReadRecordAsync(record);

        if (version == Version)
        {
            node.Value = value ?? string.Empty;
        }
    }

    private readonly record struct LiveValue(TraceSummaryNode Node,
                                             Func<MemoryHistoryReader, string> Read,
                                             Func<MemoryHistoryReader, PlanOutputRecord?> GetRecord);

    private sealed record LiveValues(List<LiveValue> Live, string[] Values, PlanOutputRecord?[] Records);

    private sealed record LoadedOperators(List<TraceSummaryNode> Roots, List<LiveValue> Live);
}
