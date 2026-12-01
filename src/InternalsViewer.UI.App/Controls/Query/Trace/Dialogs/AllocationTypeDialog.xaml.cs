using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;

public sealed partial class AllocationTypeDialog : ContentDialog
{
    private const string FunctionPrefix = "Every object created by ";

    private const string FunctionSuffix = " takes this type name, ahead of the name worked out from the function";

    private const string SavedPrefix = "Saved to ";

    public AllocationTypeDialog(string function, string? type, string path)
    {
        InitializeComponent();

        Function = function;

        FunctionText.Text = FunctionPrefix + function + FunctionSuffix;

        TypeBox.Text = type ?? string.Empty;

        PathText.Text = SavedPrefix + path;
    }

    public string TypeName => TypeBox.Text.Trim();

    private string Function { get; }

    private void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var error = TypeName.Length == 0
            ? "Enter a type name, or use Clear to remove the mapping"
            : AllocationTypeTable.GetError(Function, TypeName);

        if (error is null)
        {
            return;
        }

        ErrorText.Text = error;

        ErrorText.Visibility = Visibility.Visible;

        args.Cancel = true;
    }
}
