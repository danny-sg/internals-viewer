using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Views.Query.Trace.SnapshotTree;

public sealed partial class SnapshotTreeConfigurationPanel : UserControl
{
    public SnapshotTreeConfigurationPanel()
    {
        InitializeComponent();

        DataContextChanged += (_, _) => Bindings.Update();
    }

    public SnapshotTreeConfigurationViewModel? ViewModel => DataContext as SnapshotTreeConfigurationViewModel;

    public static Visibility GetEmptyVisibility(bool hasTarget) => hasTarget ? Visibility.Collapsed : Visibility.Visible;

    private void OnRemoveLineClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string line })
        {
            ViewModel?.RemoveLineCommand.Execute(line);
        }
    }
}
