using System;
using System.Text.RegularExpressions;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Controls;

public static partial class HexText
{
    public static readonly DependencyProperty TextProperty
        = DependencyProperty.RegisterAttached("Text", typeof(string), typeof(HexText), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    public static void Apply(TextBlock textBlock, string? text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("0x"))
        {
            textBlock.Text = text ?? string.Empty;

            return;
        }

        textBlock.Inlines.Clear();

        AddRuns(textBlock.Inlines, text);
    }

    public static void AddRuns(InlineCollection inlines, string text)
    {
        var start = 0;

        foreach (Match match in HexValue().Matches(text))
        {
            if (match.Index > start)
            {
                inlines.Add(new Run { Text = text[start..match.Index] });
            }

            inlines.Add(new Run { Text = match.Value, FontFamily = AppResources.Get<FontFamily>("MonospaceFontFamily") });

            start = match.Index + match.Length;
        }

        if (start < text.Length)
        {
            inlines.Add(new Run { Text = text[start..] });
        }
    }

    public static void AddRuns(InlineCollection inlines, string text, TextChange change, Brush? changeBrush)
    {
        var monospace = AppResources.Get<FontFamily>("MonospaceFontFamily");

        var start = 0;

        foreach (Match match in HexValue().Matches(text))
        {
            AddSplit(inlines, text, start, match.Index, null, change, changeBrush);

            AddSplit(inlines, text, match.Index, match.Index + match.Length, monospace, change, changeBrush);

            start = match.Index + match.Length;
        }

        AddSplit(inlines, text, start, text.Length, null, change, changeBrush);
    }

    private static void AddSplit(InlineCollection inlines,
                                 string text,
                                 int from,
                                 int to,
                                 FontFamily? font,
                                 TextChange change,
                                 Brush? changeBrush)
    {
        int[] cuts = [from, Math.Clamp(change.Start, from, to), Math.Clamp(change.End, from, to), to];

        for (var index = 0; index < cuts.Length - 1; index++)
        {
            if (cuts[index + 1] <= cuts[index])
            {
                continue;
            }

            var run = new Run { Text = text[cuts[index]..cuts[index + 1]] };

            if (font is not null)
            {
                run.FontFamily = font;
            }

            if (index == 1 && changeBrush is not null)
            {
                run.Foreground = changeBrush;
            }

            inlines.Add(run);
        }
    }

    [GeneratedRegex(@"\b0x[0-9A-Fa-f]+\b")]
    private static partial Regex HexValue();

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBlock textBlock)
        {
            Apply(textBlock, e.NewValue as string);
        }
    }
}
