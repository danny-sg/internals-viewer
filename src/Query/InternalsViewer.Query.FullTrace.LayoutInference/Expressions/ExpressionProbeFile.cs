using System.Globalization;
using System.Text;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionProbeFile
{
    private const string Extension = ".expression.psv";

    private const string ProbeExtension = ".ivtrace";

    private const string FilePattern = "*" + Extension;

    private const string NewLine = "\r\n";

    private const string Header = "# The expression probe this trace recorded, read by the expression derivation" + NewLine
                                  + "# Key|Value" + NewLine;

    private const string NameKey = "Name";

    private const string FamilyKey = "Family";

    private const string ValuesKey = "Values";

    private const string VariantKey = "Variant";

    private const string SqlKey = "Sql";

    private const string TraceKey = "Trace";

    private const string WindowKey = "Window";

    private const char PositionSeparator = ':';

    private const char LineEnd = '\n';

    private const char CarriageReturn = '\r';

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static string GetPath(string tracePath) => Path.ChangeExtension(tracePath, null) + Extension;

    public static List<string> GetProbePaths(string folder)
        => Directory.Exists(folder)
            ? [.. Directory.GetFiles(folder, FilePattern).Select(f => Path.GetFullPath(f[..^Extension.Length] + ProbeExtension)).Order()]
            : [];

    public static ExpressionProbe? Read(string tracePath)
    {
        if (ReadValues(tracePath) is not { } read)
        {
            return null;
        }

        var (path, values, sql) = read;

        return values.TryGetValue(NameKey, out var name)
               && values.TryGetValue(FamilyKey, out var family)
               && values.TryGetValue(VariantKey, out var variant)
            ? new ExpressionProbe(name, family, values.GetValueOrDefault(ValuesKey, string.Empty), variant, string.Join(LineEnd, sql))
            : throw new InvalidDataException($"{path} does not name the probe, its family and its variant");
    }

    public static ExpressionProbeSource ReadSource(string tracePath)
    {
        if (ReadValues(tracePath) is not ({ } path, { } values, _) || !values.TryGetValue(TraceKey, out var trace))
        {
            return new ExpressionProbeSource(tracePath, ProbeWindow.Whole);
        }

        var source = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, trace);

        if (!values.TryGetValue(WindowKey, out var window))
        {
            return new ExpressionProbeSource(source, ProbeWindow.Whole);
        }

        var positions = window.Split(DefinitionFile.Separator);

        return positions.Length == 2 && ReadPosition(positions[0]) is { } from && ReadPosition(positions[1]) is { } to
            ? new ExpressionProbeSource(source, new ProbeWindow(from, to))
            : throw new InvalidDataException($"Unreadable window in {path}: {window}");
    }

    public static void Write(string tracePath, ExpressionProbe probe, ExpressionProbeSource? source = null)
    {
        var text = new StringBuilder(Header);

        text.Append($"{NameKey}|{probe.Name}{NewLine}");

        text.Append($"{FamilyKey}|{probe.Family}{NewLine}");

        text.Append($"{ValuesKey}|{probe.Values}{NewLine}");

        text.Append($"{VariantKey}|{probe.Variant}{NewLine}");

        if (source is not null)
        {
            text.Append($"{TraceKey}|{Path.GetFileName(source.TracePath)}{NewLine}");

            text.Append($"{WindowKey}|{source.Window.From}|{source.Window.To}{NewLine}");
        }

        foreach (var line in GetLines(probe.SqlText))
        {
            text.Append($"{SqlKey}|{line}{NewLine}");
        }

        File.WriteAllText(GetPath(tracePath), text.ToString(), TextEncoding);
    }

    public static bool IsCaptured(string tracePath, ExpressionProbe probe)
        => File.Exists(GetPath(tracePath))
           && Read(tracePath) is { } captured
           && captured == probe with { SqlText = string.Join(LineEnd, GetLines(probe.SqlText)) }
           && File.Exists(ReadSource(tracePath).TracePath);

    private static (string Path, Dictionary<string, string> Values, List<string> Sql)? ReadValues(string tracePath)
    {
        var path = GetPath(tracePath);

        if (!File.Exists(path))
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        var sql = new List<string>();

        foreach (var line in File.ReadLines(path))
        {
            if (DefinitionFile.IsSkipped(line))
            {
                continue;
            }

            var separator = line.IndexOf(DefinitionFile.Separator);

            if (separator <= 0)
            {
                throw new InvalidDataException($"Unreadable line in {path}: {line}");
            }

            if (line[..separator] == SqlKey)
            {
                sql.Add(line[(separator + 1)..]);
            }
            else
            {
                values[line[..separator]] = line[(separator + 1)..];
            }
        }

        return (path, values, sql);
    }

    private static TracePosition? ReadPosition(string text)
    {
        var parts = text.Split(PositionSeparator);

        return parts.Length == 2
               && ulong.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sequence)
               && ulong.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var steps)
            ? new TracePosition(sequence, steps)
            : null;
    }

    private static IEnumerable<string> GetLines(string sql) => sql.Split(LineEnd).Select(l => l.TrimEnd(CarriageReturn));
}
