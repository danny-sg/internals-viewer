using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Views.Query.Trace.ExecutionTrace;

public sealed partial class ExecutionTraceTabCommands : UserControl
{
    public ExecutionTraceTabCommands()
    {
        InitializeComponent();

        DataContextChanged += (_, _) => Bindings.Update();
    }

    public ExecutionTraceViewModel? ViewModel => DataContext as ExecutionTraceViewModel;
}
