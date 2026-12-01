using System.Globalization;
using System.Text;
using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionProgramFile
{
    private const string Extension = ".programs.psv";

    private const string NewLine = "\r\n";

    private const string Header = "# The expression programs read from this trace. Delete the file to read the trace again" + NewLine;

    private const string FormatKey = "Format";

    private const string FormatVersion = "1";

    private const string LayoutKey = "Layout";

    private const string ClassKey = "Class";

    private const string ParameterKey = "Parameter";

    private const string ProgramKey = "Program";

    private const string InstructionKey = "Instruction";

    private const string OperandMark = "Operand";

    private const int InstructionColumnCount = 3;

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static ExpressionCapture? Read(string probePath, string tracePath)
    {
        var path = Path.ChangeExtension(probePath, null) + Extension;

        if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < File.GetLastWriteTimeUtc(tracePath))
        {
            return null;
        }

        string? format = null;

        string? layout = null;

        (string Class, string Handler)? code = null;

        var parameters = new List<ExpressionParameter>();

        var programs = new List<(string Owner, List<ExpressionInstruction> Instructions)>();

        foreach (var line in File.ReadLines(path))
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            switch (columns[0])
            {
                case FormatKey when columns.Length == 2:
                    format = columns[1];
                    break;

                case LayoutKey when columns.Length == 2:
                    layout = columns[1];
                    break;

                case ClassKey when columns.Length == 3:
                    code = (columns[1], columns[2]);
                    break;

                case ParameterKey when columns.Length == 4 && int.TryParse(columns[2], CultureInfo.InvariantCulture, out var length):
                    parameters.Add(new ExpressionParameter(columns[1], length, columns[3] == OperandMark));
                    break;

                case ProgramKey when columns.Length == 2:
                    programs.Add((columns[1], []));
                    break;

                case InstructionKey when programs.Count > 0 && ReadInstruction(columns, parameters.Count) is { } instruction:
                    programs[^1].Instructions.Add(instruction);
                    break;

                default:
                    return null;
            }
        }

        return format == FormatVersion && layout is not null && code is { } names
            ? new ExpressionCapture(layout,
                                    names.Class,
                                    names.Handler,
                                    parameters,
                                    [.. programs.Select(p => new ExpressionProgram(p.Owner, p.Instructions))])
            : null;
    }

    public static void Write(string tracePath, ExpressionCapture capture)
    {
        var text = new StringBuilder(Header);

        text.Append($"{FormatKey}|{FormatVersion}{NewLine}");

        text.Append($"{LayoutKey}|{capture.Layout}{NewLine}");

        text.Append($"{ClassKey}|{capture.InstructionClass}|{capture.HandlerField}{NewLine}");

        foreach (var parameter in capture.Parameters)
        {
            var mark = parameter.IsOperand ? OperandMark : string.Empty;

            text.Append($"{ParameterKey}|{parameter.Name}|{parameter.Length}|{mark}{NewLine}");
        }

        foreach (var program in capture.Programs)
        {
            text.Append($"{ProgramKey}|{program.Owner}{NewLine}");

            foreach (var instruction in program.Instructions)
            {
                var values = instruction.Values.Select((v, i) => $"{v.ToString(CultureInfo.InvariantCulture)}|{instruction.Functions[i]}");

                text.Append($"{InstructionKey}|{instruction.Handler}|{instruction.Count}|{string.Join('|', values)}{NewLine}");
            }
        }

        File.WriteAllText(Path.ChangeExtension(tracePath, null) + Extension, text.ToString(), TextEncoding);
    }

    private static ExpressionInstruction? ReadInstruction(string[] columns, int parameterCount)
    {
        if (columns.Length != InstructionColumnCount + parameterCount * 2
            || !int.TryParse(columns[2], CultureInfo.InvariantCulture, out var count))
        {
            return null;
        }

        var values = new List<long>();

        var functions = new List<string?>();

        for (var index = InstructionColumnCount; index < columns.Length; index += 2)
        {
            if (!long.TryParse(columns[index], CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            values.Add(value);

            functions.Add(columns[index + 1].Length == 0 ? null : columns[index + 1]);
        }

        return new ExpressionInstruction(columns[1].Length == 0 ? null : columns[1], count, values, functions);
    }
}
