using InternalsViewer.UI.App.Models.Query.Trace.Calls.Signatures;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Calls.Signatures;

public interface IMemoryOpener
{
    void OpenMemory(CallSignaturePart part);
}
