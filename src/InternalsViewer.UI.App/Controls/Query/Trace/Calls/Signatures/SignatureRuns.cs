using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.Calls.Signatures.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Calls.Signatures;
using InternalsViewer.UI.App.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.UI.App.Helpers.Trace;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Calls.Signatures;

public static class SignatureRuns
{
    private const string Gap = "  ";

    private const string OpenMemoryToolTip = "Open Memory";

    private const string OpenPageToolTip = "Open Page";

    public static readonly DependencyProperty PartProperty
        = DependencyProperty.RegisterAttached("Part",
                                              typeof(CallSignaturePart),
                                              typeof(SignatureRuns),
                                              new PropertyMetadata(null, OnPartChanged));

    public static CallSignaturePart? GetPart(DependencyObject element) => (CallSignaturePart?)element.GetValue(PartProperty);

    public static void SetPart(DependencyObject element, CallSignaturePart? value) => element.SetValue(PartProperty, value);

    private static SettingsViewModel Settings => App.GetService<SettingsViewModel>();

    public static void Refresh(TextBlock text) => Build(text, GetPart(text));

    public static void AddFunction(InlineCollection inlines, string function)
    {
        var separator = SymbolHelper.FindClassMethodSeparator(function);

        if (separator > 0)
        {
            inlines.Add(new Run { Text = function[..(separator + 2)], Foreground = AppResources.Get<Brush>("CppClassBrush") });
        }

        var method = separator > 0 ? function[(separator + 2)..] : function;

        inlines.Add(new Run { Text = method, Foreground = AppResources.Get<Brush>("CppFunctionBrush") });
    }

    public static void AddValue(InlineCollection inlines, CallSignaturePart part, bool decode)
    {
        if (!part.IsDecodedFor(decode))
        {
            HexText.AddRuns(inlines, part.Text);

            return;
        }

        if (part.DecodedString is { } decodedString)
        {
            StringText.AddRuns(inlines, decodedString);

            return;
        }

        if (part.DecodedClass is { } className)
        {
            var brush = part.IsLocal ? "CppLocalBrush" : "CppClassBrush";

            inlines.Add(new Run { Text = className, Foreground = AppResources.Get<Brush>(brush) });

            inlines.Add(new Run { Text = " " });
        }

        HexText.AddRuns(inlines, part.Decoded!);
    }

    public static void AddType(InlineCollection inlines, string type)
    {
        if (TextLabel.GetString(type) is { } value)
        {
            StringText.AddRuns(inlines, value);

            return;
        }

        foreach (var token in SignatureTokenizer.Tokenize(TypeNameText.Tidy(type)))
        {
            var brush = token.Type switch
            {
                SignatureTokenType.Keyword 
                    => "SqlKeywordBrush",
                SignatureTokenType.Punctuation
                    => "SqlPunctuationBrush",
                _ => "SqlIdentifierBrush"
            };

            inlines.Add(new Run { Text = token.Text, Foreground = AppResources.Get<Brush>(brush) });
        }
    }

    private static void Build(TextBlock text, CallSignaturePart? part)
    {
        var inlines = text.Inlines;

        inlines.Clear();

        if (part is null)
        {
            return;
        }

        var decode = Settings.DecodeValues;

        if (part.Location is { } location)
        {
            inlines.Add(new Run { Text = $"{location}{Gap}", Foreground = AppResources.Get<Brush>("TextFillColorSecondaryBrush") });
        }

        if (part.DeclaredType is { } type)
        {
            AddType(inlines, type);

            inlines.Add(new Run { Text = Gap });
        }

        if (part.MemoryTarget is not { } target)
        {
            AddValue(inlines, part, decode);

            return;
        }

        if (!decode)
        {
            inlines.Add(CreateLink(part, part.Text));

            return;
        }

        HexText.AddRuns(inlines, part.Text);

        inlines.Add(new LineBreak());

        inlines.Add(CreateLink(part, target));
    }

    private static Span CreateLink(CallSignaturePart part, string text)
    {
        var link = part.CanOpenTarget
            ? new Hyperlink()
            : new Span { Foreground = AppResources.Get<Brush>("TextFillColorDisabledBrush") };

        if (TextLabel.GetString(text) is { } value)
        {
            StringText.AddRuns(link.Inlines, value);
        }
        else
        {
            HexText.AddRuns(link.Inlines, text);
        }

        if (link is Hyperlink hyperlink)
        {
            ToolTipService.SetToolTip(hyperlink, part.IsBufferPage ? OpenPageToolTip : OpenMemoryToolTip);

            hyperlink.Click += (sender, _) => LayoutHelpers.FindParent<IMemoryOpener>(sender.ContentStart.VisualParent)?.OpenMemory(part);
        }

        return link;
    }

    private static void OnPartChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBlock text)
        {
            Build(text, e.NewValue as CallSignaturePart);
        }
    }
}
