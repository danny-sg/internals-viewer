using InternalsViewer.UI.App.ViewModels.Query.Trace.CompilationTree;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Views.Query.Trace.CompilationTree;

public sealed partial class CompilationTreeTabCommands : UserControl
{
    public CompilationTreeTabCommands()
    {
        InitializeComponent();

        DataContextChanged += (_, _) => Bindings.Update();
    }

    public CompilationTreeViewModel? ViewModel => DataContext as CompilationTreeViewModel;
}
