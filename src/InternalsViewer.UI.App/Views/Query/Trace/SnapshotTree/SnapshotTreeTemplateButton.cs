using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace InternalsViewer.UI.App.Views.Query.Trace.SnapshotTree;

public sealed partial class SnapshotTreeTemplateButton : DropDownButton
{
    private const string DefaultText = "Default";

    private const string SaveText = "Save Template";

    public SnapshotTreeTemplateButton()
    {
        Flyout = Menu;

        Menu.Opening += OnMenuOpening;
    }

    private MenuFlyout Menu { get; } = new() { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };

    private SnapshotTreeViewModel? ViewModel => DataContext as SnapshotTreeViewModel;

    private void OnMenuOpening(object? sender, object e)
    {
        Menu.Items.Clear();

        if (ViewModel is not { } viewModel)
        {
            return;
        }

        Menu.Items.Add(MenuItems.Create(DefaultText, viewModel.ApplyDefault));

        var templates = viewModel.GetTemplates();

        AddTemplates(viewModel, [.. templates.Where(t => !t.IsUser)]);

        AddTemplates(viewModel, [.. templates.Where(t => t.IsUser)]);

        if (viewModel.TemplatePath is { } path)
        {
            Menu.Items.Add(new MenuFlyoutSeparator());

            Menu.Items.Add(MenuItems.Create(SaveText, () => _ = SaveAsync(viewModel, path)));
        }
    }

    private void AddTemplates(SnapshotTreeViewModel viewModel, List<TraceTreeTemplate> templates)
    {
        if (templates.Count == 0)
        {
            return;
        }

        Menu.Items.Add(new MenuFlyoutSeparator());

        foreach (var template in templates)
        {
            Menu.Items.Add(MenuItems.Create(template.Name, () => viewModel.ApplyTemplate(template)));
        }
    }

    private async Task SaveAsync(SnapshotTreeViewModel viewModel, string path)
    {
        var dialog = new SaveTemplateDialog(path)
        {
            XamlRoot = XamlRoot,
            Style = AppResources.Get<Style>("DefaultContentDialogStyle")
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            viewModel.SaveTemplate(dialog.TemplateName);
        }
    }
}
