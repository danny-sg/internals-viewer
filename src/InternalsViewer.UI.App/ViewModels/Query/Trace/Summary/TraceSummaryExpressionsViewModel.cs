using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.Plans.Model;
using InternalsViewer.UI.App.Models.Query.Trace.Summary;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Summary;

public sealed class TraceSummaryExpressionsViewModel : TraceSummaryPaneViewModel
{
    private const string ExpressionsTitle = "Expressions";

    private const string NotAvailable = "No Expressions";

    private const string ExpressionNoun = "Expression";

    private const string InstructionNoun = "Instruction";

    private const string OperandNoun = "Operand";

    private const string EndName = "End";

    private const string InstructionsName = "Instructions";

    private const string OperandsName = "Operands";

    private const string StatementName = "Statement";

    private const string StatementClass = "CXStmtQuery";

    private const string NameSeparator = " › ";

    private const string KeyPrefix = "expressions";

    private const ulong MaximumJumpIndex = 0x1000;

    public TraceSummaryExpressionsViewModel(MemoryHistoryViewModel history, Func<ITraceNavigator> getNavigator)
        : base(ExpressionsTitle, history, getNavigator)
    {
        Loader = new PlayheadLoader<List<TraceSummaryNode>>(TimeSpan.Zero, Apply, b => IsLoading = b);
    }

    private PlayheadLoader<List<TraceSummaryNode>> Loader { get; }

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

    protected override void Clear() => Loader.Cancel();

    private void Apply(List<TraceSummaryNode> roots)
    {
        Roots = roots;

        EmptyText = roots.Count == 0 ? NotAvailable : string.Empty;
    }

    private static List<TraceSummaryNode> Read(MemoryHistoryViewModel history)
    {
        var statementName = GetStatementName(history);

        var groups = new Dictionary<string, Group>(StringComparer.Ordinal);

        foreach (var executor in history.GetExecutors())
        {
            var owner = GetOwner(history, executor, statementName);

            if (!groups.TryGetValue(owner.Key, out var group))
            {
                group = new Group(owner.Key, owner.Name, owner.Order, []);

                groups[owner.Key] = group;
            }

            group.Expressions.Add(CreateExpression(history, executor, owner.Instance, group.Key));
        }

        return [.. groups.Values.OrderBy(g => g.Order).ThenBy(g => g.Name, StringComparer.Ordinal).Select(CreateGroup)];
    }

    private static string GetStatementName(MemoryHistoryViewModel history)
        => history.IteratorTargets.Values
                  .Select(t => t.Operator?.PlanNodeIdentifier)
                  .OfType<PlanNodeIdentifier>()
                  .Select(history.GetStatementName)
                  .FirstOrDefault(n => n is not null)
           ?? StatementName;

    private static Owner GetOwner(MemoryHistoryViewModel history, TraceExecutor executor, string statementName)
    {
        for (var index = executor.Path.Count - 1; index >= 0; index--)
        {
            var item = executor.Path[index];

            if (history.IteratorTargets.TryGetValue(item.Instance, out var target)
                && target.Operator is { PlanNodeIdentifier: { } node } operatorEvent)
            {
                var nodeId = node.NodeId.ToString(CultureInfo.InvariantCulture);

                return new Owner($"{KeyPrefix}/operator/{nodeId}", operatorEvent.Label, node.NodeId, item.Instance);
            }
        }

        if (executor.Path.FirstOrDefault(p => p.ClassName == StatementClass) is { ClassName.Length: > 0 } statement)
        {
            return new Owner($"{KeyPrefix}/statement", statementName, int.MinValue, statement.Instance);
        }

        var className = executor.Path.Count > 0 ? executor.Path[^1].ClassName : ExpressionNoun;

        return new Owner($"{KeyPrefix}/other/{className}", TypeNameText.Shorten(className), int.MaxValue, 0);
    }

    private static TraceSummaryNode CreateGroup(Group group)
    {
        var expressions = new TraceSummaryNode(ExpressionsTitle,
                                               GetCountText(group.Expressions.Count, ExpressionNoun),
                                               $"{group.Key}/expressions")
        {
            HasChildren = true,
            Children = group.Expressions
        };

        return new TraceSummaryNode(group.Name, string.Empty, group.Key)
        {
            HasChildren = true,
            Children = [expressions]
        };
    }

    private static TraceSummaryNode CreateExpression(MemoryHistoryViewModel history, TraceExecutor executor, ulong owner, string key)
    {
        var expressionKey = $"{key}/{executor.Address:X}";

        var instructions = executor.Instructions.Select(i => CreateInstruction(history, executor, i, expressionKey)).ToList();

        var operands = executor.Operands.Select((o, i) => CreateOperand(history, executor, o, i, expressionKey)).ToList();

        var children = new List<TraceSummaryNode>
        {
            new(InstructionsName, GetCountText(instructions.Count, InstructionNoun), $"{expressionKey}/instructions")
            {
                HasChildren = instructions.Count > 0,
                Children = instructions
            },
            new(OperandsName, GetCountText(operands.Count, OperandNoun), $"{expressionKey}/operands")
            {
                HasChildren = operands.Count > 0,
                Children = operands
            }
        };

        return new TraceSummaryNode(GetName(executor, owner), GetAddressText(executor.Address), expressionKey)
        {
            Block = executor.Block,
            Address = executor.Address,
            Position = executor.Position,
            HasChildren = true,
            Children = children
        };
    }

    private static string GetName(TraceExecutor executor, ulong owner)
    {
        if (executor.Holder is not { } holder)
        {
            return ExpressionNoun;
        }

        if (holder.Instance == owner)
        {
            return executor.Field ?? ExpressionNoun;
        }

        var holderName = TraceSummaryMemoryViewModel.GetKnownName(holder.ClassName) ?? TypeNameText.Shorten(holder.ClassName);

        return executor.Field is { } field ? $"{holderName}{NameSeparator}{field}" : holderName;
    }

    private static TraceSummaryNode CreateInstruction(MemoryHistoryViewModel history,
                                                      TraceExecutor executor,
                                                      TraceExecutorInstruction instruction,
                                                      string key)
    {
        var handler = instruction.Handler == 0
            ? EndName
            : history.GetFunctionLabel(instruction.Handler) ?? GetAddressText(instruction.Handler);

        var address = instruction.OperandValue ?? instruction.Address;

        return new TraceSummaryNode($"{instruction.Index} · {handler}",
                                    GetInstructionDetail(history, executor, instruction),
                                    $"{key}/instructions/{instruction.Index}")
        {
            Block = history.Store.GetBlock(address, executor.Position),
            Address = address,
            Position = executor.Position
        };
    }

    private static string GetInstructionDetail(MemoryHistoryViewModel history, TraceExecutor executor, TraceExecutorInstruction instruction)
    {
        if (instruction.OperandValue is { } value)
        {
            return $"{OperandNoun} {instruction.OperandIndex} · {GetTargetText(history, value, executor.Position)}";
        }

        return instruction.Target switch
        {
            0 => string.Empty,
            < MaximumJumpIndex => $"Jump To {instruction.Target}",
            _ => $"Parameter 2 {history.GetFunctionLabel(instruction.Target) ?? GetAddressText(instruction.Target)}"
        };
    }

    private static TraceSummaryNode CreateOperand(MemoryHistoryViewModel history,
                                                  TraceExecutor executor,
                                                  ulong value,
                                                  int index,
                                                  string key)
        => new($"{OperandNoun} {index}", GetTargetText(history, value, executor.Position), $"{key}/operands/{index}")
        {
            Block = value == 0 ? -1 : history.Store.GetBlock(value, executor.Position),
            Address = value,
            Position = executor.Position
        };

    private static string GetTargetText(MemoryHistoryViewModel history, ulong value, TracePosition position)
        => history.GetPointerTarget(value, position) ?? GetAddressText(value);

    private sealed record Group(string Key, string Name, int Order, List<TraceSummaryNode> Expressions);

    private readonly record struct Owner(string Key, string Name, int Order, ulong Instance);
}
