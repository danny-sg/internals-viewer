using InternalsViewer.Internals.Engine.Loading;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal sealed class ConsoleProgress : IProgress<ProgressDetail>
{
    private const string Indent = "  ";

    private Lock Gate { get; } = new();

    private string? Previous { get; set; }

    public void Report(ProgressDetail value)
    {
        if (!value.IsStep)
        {
            return;
        }

        lock (Gate)
        {
            if (value.Message == Previous)
            {
                return;
            }

            Previous = value.Message;

            Console.WriteLine(Indent + value.Message);
        }
    }
}
