using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Graph;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Expressions;

public static class TraceExecutorReader
{
    public const string ExecutorClass = "CEsExec";

    private const string RuntimeClass = "CEsRuntime";

    private const int PointerSize = sizeof(ulong);

    private const int MaximumArraySize = 0x1000;

    private const int MaximumOperandCount = 0x400;

    public static List<TraceExecutor> Read(MemoryHistoryStore store,
                                           Func<int, bool> isExecutor,
                                           Func<int, List<MemoryHistoryCallObject>> getPath,
                                           Func<int, string?> getClass,
                                           Func<ulong, string?> getSymbol)
    {
        var executors = new List<TraceExecutor>();

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            if (store.Blocks[block] is { IsStack: false, WriteCount: > 0 } && isExecutor(block))
            {
                executors.Add(Read(store, block, getPath(block), getClass, getSymbol));
            }
        }

        return executors;
    }

    private static TraceExecutor Read(MemoryHistoryStore store,
                                      int block,
                                      List<MemoryHistoryCallObject> path,
                                      Func<int, string?> getClass,
                                      Func<ulong, string?> getSymbol)
    {
        var address = store.Blocks[block].Address;

        var position = store.GetWrites(block)[^1].Position;

        var memory = new MemoryHistoryReader(store, position);

        List<MemoryHistoryCallObject> owners = [.. path.Where(p => p.ClassName != RuntimeClass)];

        MemoryHistoryCallObject? holder = owners.FindLast(p => p.Instance != 0) is { Instance: not 0 } found ? found : null;

        var field = holder is { } item ? GetField(store, item, block, position, getClass) : null;

        memory.TryRead(address + (ulong)store.Layout.Executor.ProgramField.Offset, out ulong program);

        var operands = ReadOperands(memory, store.Layout, program);

        var instructions = ReadInstructions(store, memory, program, position, operands, getSymbol);

        return new TraceExecutor(block, address, position, owners, holder, field, program, instructions, operands);
    }

    private static string? GetField(MemoryHistoryStore store,
                                    MemoryHistoryCallObject holder,
                                    int executorBlock,
                                    TracePosition executorPosition,
                                    Func<int, string?> getClass)
    {
        var block = store.GetBlock(holder.Instance, executorPosition);

        if (block < 0)
        {
            return null;
        }

        var item = store.Blocks[block];

        var executor = store.Blocks[executorBlock].Address;

        var position = GetFieldPosition(store, block, executorBlock, executorPosition);

        var memory = new MemoryHistoryReader(store, position);

        var classes = new[] { getClass(block), holder.ClassName };

        var end = item.Address + (ulong)item.Size;

        var pointers = new List<(int Offset, ulong Value)>();

        for (var address = holder.Instance; address + PointerSize <= end; address += PointerSize)
        {
            if (!memory.TryRead(address, out ulong value) || value == 0)
            {
                continue;
            }

            var offset = (int)(address - holder.Instance);

            if (value == executor)
            {
                return GetFieldName(store.Layout, classes, offset);
            }

            pointers.Add((offset, value));
        }

        foreach (var (offset, value) in pointers)
        {
            if (GetElementIndex(store, memory, value, executor, position, block) is { } index)
            {
                return $"{GetFieldName(store.Layout, classes, offset)} {index + 1}";
            }
        }

        return null;
    }

    private static int? GetElementIndex(MemoryHistoryStore store,
                                        MemoryHistoryReader memory,
                                        ulong array,
                                        ulong executor,
                                        TracePosition position,
                                        int holder)
    {
        var block = store.GetBlock(array, position);

        if (block < 0 || block == holder || store.Blocks[block] is not { Size: <= MaximumArraySize } item || item.Address != array)
        {
            return null;
        }

        for (var index = 0; (index + 1) * PointerSize <= item.Size; index++)
        {
            if (memory.TryRead(array + (ulong)(index * PointerSize), out ulong value) && value == executor)
            {
                return index;
            }
        }

        return null;
    }

    private static TracePosition GetFieldPosition(MemoryHistoryStore store,
                                                  int holder,
                                                  int executor,
                                                  TracePosition executorPosition)
        => store.GetWrites(holder) is { Count: > 0 } writes
           && writes[^1].Position > executorPosition
           && store.IsLive(executor, writes[^1].Position)
            ? writes[^1].Position
            : executorPosition;

    private static string GetFieldName(EngineLayout layout, string?[] classes, int offset)
        => classes.Select(c => layout.GetFieldPath(c, offset)).FirstOrDefault(n => n is not null) ?? $"+0x{offset:X}";

    private static List<ulong> ReadOperands(MemoryHistoryReader memory, EngineLayout layout, ulong program)
    {
        var expression = layout.Expression;

        if (program == 0
            || !memory.TryRead(program + (ulong)expression.OperandsField.Offset, out ulong operands)
            || !memory.TryRead(program + (ulong)expression.OperandCountField.Offset, out int count)
            || operands == 0
            || count is <= 0 or > MaximumOperandCount)
        {
            return [];
        }

        var values = new List<ulong>(count);

        for (var index = 0; index < count; index++)
        {
            values.Add(memory.TryRead(operands + (ulong)(index * expression.OperandField.Length), out ulong value) ? value : 0);
        }

        return values;
    }

    private static List<TraceExecutorInstruction> ReadInstructions(MemoryHistoryStore store,
                                                                  MemoryHistoryReader memory,
                                                                  ulong program,
                                                                  TracePosition position,
                                                                  List<ulong> operands,
                                                                  Func<ulong, string?> getSymbol)
    {
        var instructions = new List<TraceExecutorInstruction>();

        var layout = store.Layout;

        var code = layout.CodeInstruction;

        if (program == 0
            || code.Size <= 0
            || !memory.TryRead(program + (ulong)layout.Expression.InstructionsField.Offset, out ulong first))
        {
            return instructions;
        }

        var block = store.GetBlock(first, position);

        if (block < 0)
        {
            return instructions;
        }

        var end = store.Blocks[block].Address + (ulong)store.Blocks[block].Size;

        var entries = new List<(ulong Address, ulong Handler, int Count, int Operand, ulong Target)>();

        for (var address = first; address + (ulong)code.Size <= end; address += (ulong)code.Size)
        {
            if (!memory.TryRead(address + (ulong)code.HandlerField.Offset, out ulong handler))
            {
                continue;
            }

            memory.TryRead(address + (ulong)code.CountField.Offset, out int count);

            memory.TryRead(address + (ulong)code.OperandField.Offset, out int operand);

            memory.TryRead(address + (ulong)code.TargetField.Offset, out ulong target);

            entries.Add((address, handler, count, operand, target));
        }

        var indexes = ExpressionOperandMap.Map([.. entries.Select(e => (e.Count, e.Operand, e.Handler == 0 ? null : getSymbol(e.Handler)))],
                                               operands.Count);

        for (var index = 0; index < entries.Count; index++)
        {
            var (address, handler, count, operand, target) = entries[index];

            var operandIndex = indexes[index];

            instructions.Add(new TraceExecutorInstruction((int)((address - first) / (ulong)code.Size),
                                                          address,
                                                          handler,
                                                          count,
                                                          operand,
                                                          target,
                                                          operandIndex >= 0 ? operands[operandIndex] : null)
            {
                OperandIndex = operandIndex
            });
        }

        return instructions;
    }
}
