using InternalsViewer.Query.FullTrace.Recording;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal sealed record WinDbgSettings(string WinDbgPath) : IWinDbgSettings;
