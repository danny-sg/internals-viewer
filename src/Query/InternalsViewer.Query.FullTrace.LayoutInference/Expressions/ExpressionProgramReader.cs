using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.Interfaces;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionProgramReader
{
    private const string ParameterPrefix = "Parameter";

    private const string NoOwner = "No Owner";

    public static ExpressionCapture Read(TraceResult trace, ProbeWindow window)
    {
        var layout = trace.MemoryHistory.Layout;

        var code = layout.CodeInstruction;

        var fields = layout.GetFields(code.Name).Where(f => f.Name.StartsWith(ParameterPrefix, StringComparison.Ordinal)).ToList();

        var programs = new List<ExpressionProgram>();

        foreach (var executor in trace.Repository.GetExecutors().Where(e => e.Instructions.Count > 0 && window.Contains(e.Position)))
        {
            var memory = new MemoryHistoryReader(trace.MemoryHistory, executor.Position);

            programs.Add(new ExpressionProgram(GetOwner(executor), [.. executor.Instructions.Select(i => Read(trace, memory, fields, i))]));
        }

        List<ExpressionParameter> parameters = [.. fields.Select(f => new ExpressionParameter(f.Name,
                                                                                               f.Length,
                                                                                               f.Decoder == MemoryFieldDecoder.Operand))];

        return new ExpressionCapture(layout.Name, code.Name, code.HandlerField.Name, parameters, programs);
    }

    private static ExpressionInstruction Read(TraceResult trace,
                                              IMemoryReader memory,
                                              List<MemoryField> fields,
                                              TraceExecutorInstruction instruction)
    {
        List<long> values = [.. fields.Select(f => ReadValue(memory, instruction.Address + (ulong)f.Offset, f.Length))];

        return new ExpressionInstruction(GetSymbol(trace, instruction.Handler),
                                         instruction.Count,
                                         values,
                                         [.. values.Select(v => GetFunction(trace, v))]);
    }

    private static string GetOwner(TraceExecutor executor)
        => executor.Holder is { } holder
            ? executor.Field is { } field ? $"{holder.ClassName} {field}" : holder.ClassName
            : NoOwner;

    private static string? GetSymbol(TraceResult trace, ulong handler)
        => handler == 0
            ? null
            : trace.ModuleSymbols.Find(handler) is { Symbol: { } symbol, Offset: 0 }
                ? symbol
                : $"0x{handler:X}";

    private static string? GetFunction(TraceResult trace, long value)
        => value != 0 && trace.ModuleSymbols.Find((ulong)value) is { Symbol: { } symbol, Offset: 0 } ? symbol : null;

    private static long ReadValue(IMemoryReader memory, ulong address, int length) => length switch
    {
        sizeof(byte) => memory.TryRead(address, out byte value) ? value : 0,
        sizeof(short) => memory.TryRead(address, out short value) ? value : 0,
        sizeof(int) => memory.TryRead(address, out int value) ? value : 0,
        _ => memory.TryRead(address, out long value) ? value : 0
    };
}
