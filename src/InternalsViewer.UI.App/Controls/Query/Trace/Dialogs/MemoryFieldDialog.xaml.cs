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

    private const string PointerFieldType = UserLayoutFile.PointerFieldType;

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

        var isTarget = request.FieldType.Length > 1 && request.FieldType[0] == TargetPrefix;

        var fieldType = isTarget ? PointerFieldType : request.FieldType;

        IReadOnlyList<string> fieldTypes = UserLayoutFile.FieldTypes.Contains(fieldType)
            ? UserLayoutFile.FieldTypes
            : [.. UserLayoutFile.FieldTypes, fieldType];

        foreach (var item in fieldTypes)
        {
            FieldTypeBox.Items.Add(item);
        }

        FieldTypeBox.SelectedItem = fieldType;

        TargetBox.Text = isTarget ? request.FieldType[1..] : string.Empty;

        PathText.Text = SavedPrefix + path;
    }

    public UserLayoutField? Field { get; private set; }

    private MemoryFieldRequest Request { get; }

    private List<string> Structures { get; }

    private void OnFieldTypeChanged(object sender, SelectionChangedEventArgs e)
        => TargetBox.IsEnabled = FieldTypeBox.SelectedItem as string == PointerFieldType;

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

        var fieldType = FieldTypeBox.SelectedItem as string ?? PointerFieldType;

        var target = TargetBox.Text.Trim();

        if (fieldType == PointerFieldType && target.Length > 0)
        {
            fieldType = UserLayoutFile.GetTargetFieldType(target);
        }

        return new UserLayoutField((TypeBox.Text ?? string.Empty).Trim(),
                                   NameBox.Text.Trim(),
                                   offset,
                                   GetWholeNumber(LengthBox.Value),
                                   fieldType,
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
