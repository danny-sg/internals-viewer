using InternalsViewer.Query.FullTrace.Definitions;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;

public sealed partial class SaveTemplateDialog : ContentDialog
{
    private const string SavedPrefix = "Saved to ";

    public SaveTemplateDialog(string path)
    {
        InitializeComponent();

        PathText.Text = SavedPrefix + path;
    }

    public string TemplateName => NameBox.Text.Trim();

    private void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var error = TemplateName.Length == 0
            ? "Enter a template name"
            : TemplateName.Contains(DefinitionFile.Separator)
                ? $"A template name cannot contain {DefinitionFile.Separator}"
                : null;

        if (error is null)
        {
            return;
        }

        ErrorText.Text = error;

        ErrorText.Visibility = Visibility.Visible;

        args.Cancel = true;
    }
}
