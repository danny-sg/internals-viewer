namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal sealed class CommandArguments
{
    private const string OptionPrefix = "--";

    private CommandArguments(List<string> positional, Dictionary<string, string> options, HashSet<string> flags)
    {
        Positional = positional;

        Options = options;

        Flags = flags;
    }

    public IReadOnlyList<string> Positional { get; }

    private Dictionary<string, string> Options { get; }

    private HashSet<string> Flags { get; }

    public static CommandArguments Read(IEnumerable<string> args, params IReadOnlyList<string> flagNames)
    {
        var positional = new List<string>();

        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var enumerator = args.GetEnumerator();

        while (enumerator.MoveNext())
        {
            var argument = enumerator.Current;

            if (!argument.StartsWith(OptionPrefix, StringComparison.Ordinal))
            {
                positional.Add(argument);
            }
            else if (flagNames.Contains(argument, StringComparer.OrdinalIgnoreCase))
            {
                flags.Add(argument);
            }
            else if (enumerator.MoveNext())
            {
                options[argument] = enumerator.Current;
            }
            else
            {
                throw new ArgumentException($"{argument} needs a value");
            }
        }

        return new CommandArguments(positional, options, flags);
    }

    public string? Get(string option) => Options.GetValueOrDefault(option);

    public bool Has(string flag) => Flags.Contains(flag);
}
