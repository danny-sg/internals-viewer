using System;
using InternalsViewer.UI.App.Helpers;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;

public sealed partial class MemoryAddressDialog : ContentDialog
{
    private const string NotAnAddress = "Enter the address in hex, such as 0x19D0C309320";

    public MemoryAddressDialog(Func<ulong, string?> open)
    {
        InitializeComponent();

        Open = open;
    }

    private Func<ulong, string?> Open { get; }

    private void OnOpenClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var error = AddressText.Parse(AddressBox.Text) is { } address ? Open(address) : NotAnAddress;

        if (error is null)
        {
            return;
        }

        ErrorText.Text = error;

        ErrorText.Visibility = Visibility.Visible;

        args.Cancel = true;
    }
}
