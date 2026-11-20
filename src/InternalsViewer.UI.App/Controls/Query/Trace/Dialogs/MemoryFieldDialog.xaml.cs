using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using Microsoft.UI.Xaml.Controls;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;

public sealed partial class MemoryFieldDialog : ContentDialog
{
    private const string HexPrefix = "0x";

    private const string PointerKind = UserLayoutFile.PointerKind;

    private const string SavedPrefix = "Saved to ";

    private const char TargetPrefix = '*';

    private const int SuggestionLimit = 20;

    public MemoryFieldDialog(MemoryFieldRequest request, string path)
    {
        InitializeComponent();

        Request = request;

        Structures = request.Layout.GetStructureNames();

        foreach (var type in request.Types)
        {
            TypeBox.Items.Add(type);
        }

        TypeBox.Text = request.Type;

        OffsetBox.Text = $"{HexPrefix}{request.Offset:X2}";

        LengthBox.Value = request.Length;

        CountBox.Value = request.Count;

        NameBox.Text = request.Name;

        var isTarget = request.Kind.Length > 1 && request.Kind[0] == TargetPrefix;

        var kind = isTarget ? PointerKind : request.Kind;

        IReadOnlyList<string> kinds = UserLayoutFile.Kinds.Contains(kind) ? UserLayoutFile.Kinds : [.. UserLayoutFile.Kinds, kind];

        foreach (var item in kinds)
        {
            KindBox.Items.Add(item);
        }

        KindBox.SelectedItem = kind;

        TargetBox.Text = isTarget ? request.Kind[1..] : string.Empty;

        PathText.Text = SavedPrefix + path;
    }

    public UserLayoutField? Field { get; private set; }

    private MemoryFieldRequest Request { get; }

    private List<string> Structures { get; }

    private void OnKindChanged(object sender, SelectionChangedEventArgs e)
        => TargetBox.IsEnabled = KindBox.SelectedItem as string == PointerKind;

    private void OnTargetTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var text = sender.Text.Trim();

        sender.ItemsSource = text.Length == 0
            ? null
            : Structures.Where(s => s.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(SuggestionLimit).ToList();
    }

    private void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var field = GetField(out var error);

        error ??= field is null ? null : UserLayoutFile.GetError(Request.Layout, field);

        if (error is not null)
        {
            ErrorText.Text = error;

            ErrorText.Visibility = Visibility.Visible;

            args.Cancel = true;

            return;
        }

        Field = field;
    }

    private UserLayoutField? GetField(out string? error)
    {
        error = null;

        if (ReadOffset(OffsetBox.Text) is not { } offset)
        {
            error = "Enter the offset in decimal or 0x hex";

            return null;
        }

        var kind = KindBox.SelectedItem as string ?? PointerKind;

        var target = TargetBox.Text.Trim();

        if (kind == PointerKind && target.Length > 0)
        {
            kind = UserLayoutFile.GetTargetKind(target);
        }

        return new UserLayoutField((TypeBox.Text ?? string.Empty).Trim(),
                                   NameBox.Text.Trim(),
                                   offset,
                                   GetWholeNumber(LengthBox.Value),
                                   kind,
                                   GetWholeNumber(CountBox.Value));
    }

    private static int GetWholeNumber(double value) => double.IsNaN(value) ? 0 : (int)Math.Round(value);

    private static int? ReadOffset(string text)
    {
        var trimmed = text.Trim();

        var isHex = trimmed.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase);

        return int.TryParse(isHex ? trimmed[HexPrefix.Length..] : trimmed,
                            isHex ? NumberStyles.HexNumber : NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out var offset)
            ? offset
            : null;
    }
}
