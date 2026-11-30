using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Internals.Converters.Decoder;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Tracks;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Enums;
using InternalsViewer.UI.App.Controls.Query.Plan;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.Services.Query.Trace;
using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Dialogs;

public sealed partial class OperatorTrackDialog
{
    private const string ReturnLabel = "Return (RAX)";

    private const string RegisterType = "unsigned __int64";

    private const double OperatorWidth = 72;

    private const int MaximumSuggestions = 50;

    private const string ValuePlaceholder = "Value, such as 0, 0x1F or NULL";

    private const string FunctionPlaceholder = "Function, such as CQScanFilterNew::GetRow";

    private const string HexType = "Hex";

    private const string AnyModule = "*";

    private const int DefaultWatchLength = 4;

    private const string DefaultWatchTrack = "Watches";

    private static readonly (string Label, TraceConditionOperator Operator)[] Operators =
    [
        ("=", TraceConditionOperator.Equal),
        ("!=", TraceConditionOperator.NotEqual),
        ("<", TraceConditionOperator.LessThan),
        ("<=", TraceConditionOperator.LessThanOrEqual),
        (">", TraceConditionOperator.GreaterThan),
        (">=", TraceConditionOperator.GreaterThanOrEqual)
    ];

    private static readonly ConditionTarget[] PatternTargets =
    [
        new("Called By", TraceConditionTarget.CalledBy, null, string.Empty),
        new("Called Directly By", TraceConditionTarget.CalledDirectlyBy, null, string.Empty),
        new("Operator", TraceConditionTarget.Operator, null, string.Empty)
    ];

    public OperatorTrackDialog(OperatorTrackDialogSource source,
                               TraceTrackRule? existing,
                               TraceFunctionChoice? function,
                               Color colour,
                               bool isWatch = false)
    {
        Source = source;

        IsWatch = isWatch || existing?.Source == TraceTickSourceType.Watch;

        Existing = existing;

        Function = function;

        TrackName = existing?.Name ?? function?.Symbol ?? string.Empty;

        ValueLabel = existing?.Label ?? string.Empty;

        StepTitle = existing?.Title ?? string.Empty;

        Description = existing?.Description ?? string.Empty;

        Details = existing?.Details ?? string.Empty;

        ReturnDescription = existing?.ReturnDescription ?? string.Empty;

        PlanPart = existing?.PlanPart ?? string.Empty;

        HeightFactor = existing?.HeightFactor ?? 1;

        WidthFactor = existing?.WidthFactor ?? 1;

        InitializeComponent();

        Title = existing is null ? "Add to Operators" : "Edit Operator Track";

        PrimaryButtonText = existing is null ? "Add" : "Save";

        FunctionBox.Text = function?.Label ?? GetFunctionText(existing);

        FunctionBox.IsEnabled = existing is not { Source: not TraceTickSourceType.Call };

        ColourPicker.Color = colour;

        ColourSwatch.Background = new SolidColorBrush(colour);

        CategoryColourBox.IsChecked = existing?.Colour == TraceTrackRule.CategoryColour;

        ColourButton.IsEnabled = CategoryColourBox.IsChecked != true;

        CounterBox.IsChecked = existing?.IsCounter == true;

        PhaseBox.IsChecked = existing?.IsPhase == true;

        PlanDefaultBox.IsChecked = existing?.IsPlanDefault != false;

        DetailedBox.IsChecked = existing?.IsDetailed == true;

        var background = ColourHelpers.FromHex(existing?.Background);

        BackgroundPicker.Color = background ?? Colors.White;

        BackgroundSwatch.Background = new SolidColorBrush(BackgroundPicker.Color);

        BackgroundBox.IsChecked = background is not null;

        BackgroundButton.IsEnabled = background is not null;

        if (IsWatch)
        {
            ShowWatchFields(existing);
        }
    }

    public string TrackName { get; set; }

    public string ValueLabel { get; set; }

    public string StepTitle { get; set; }

    public string Description { get; set; }

    public string Details { get; set; }

    public string ReturnDescription { get; set; }

    public string PlanPart { get; set; }

    public double HeightFactor { get; set; }

    public double WidthFactor { get; set; }

    public TraceTrackRule? Definition { get; private set; }

    private OperatorTrackDialogSource Source { get; }

    private TraceTrackRule? Existing { get; }

    private bool IsWatch { get; }

    private TraceFunctionChoice? Function { get; set; }

    private ConditionTarget[] Targets { get; set; } = PatternTargets;

    private List<ConditionRow> Rows { get; } = [];

    public async Task LoadAsync()
    {
        await LoadTargetsAsync();

        foreach (var condition in Existing?.Conditions ?? [])
        {
            AddRow(condition);
        }
    }

    private static List<ConditionTarget> GetArgumentTargets(ArgumentLayout layout)
    {
        List<ConditionTarget> targets = [.. layout.Slots.Where(TraceArgumentCall.IsCaptured)
                                                      .Select(s => new ConditionTarget($"{s.Name} ({s.Source})",
                                                                                       TraceConditionTarget.Argument,
                                                                                       s,
                                                                                       s.Type))];

        if (layout.ReturnType is { } returnType and not "void" && TraceArgumentCall.IsReturnCaptured(returnType))
        {
            targets.Add(new ConditionTarget(ReturnLabel, TraceConditionTarget.Return, null, returnType));
        }

        return targets;
    }

    private static List<ConditionTarget> GetRegisterTargets()
        =>
        [
            .. ArgumentLayout.Registers.Select((r, i) => new ConditionTarget(r,
                                                              TraceConditionTarget.Argument,
                                                              new ArgumentSlot(r, RegisterType, ArgumentLocation.Register, i, r),
                                                              RegisterType)),
            new ConditionTarget(ReturnLabel, TraceConditionTarget.Return, null, RegisterType)
        ];

    private static List<ConditionTarget> GetSavedTargets(IReadOnlyList<TraceCallCondition> conditions)
        => [.. conditions.Where(c => c.IsCallCondition)
                         .Select(c => c.Target == TraceConditionTarget.Return
                                     ? new ConditionTarget(ReturnLabel, TraceConditionTarget.Return, null, c.Type)
                                     : new ConditionTarget($"{c.Argument?.Name} ({c.Argument?.Source})", c.Target, c.Argument, c.Type))
                         .DistinctBy(t => t.Label)];

    private static (string Label, TraceConditionOperator Operator)[] GetOperators(ConditionTarget target)
        => target.TargetType is TraceConditionTarget.Argument or TraceConditionTarget.Return ? Operators : Operators[..2];

    private static bool IsFactor(double value) => !double.IsNaN(value) && value > 0;

    private async Task LoadTargetsAsync()
    {
        var layout = Function is { } function ? await Source.GetLayout(function) : null;

        List<ConditionTarget> arguments = layout is not null ? GetArgumentTargets(layout)
                                          : Function is not null ? GetRegisterTargets()
                                          : GetSavedTargets(Existing?.Conditions ?? []);

        Targets = [.. arguments, .. PatternTargets];

        foreach (var row in Rows)
        {
            SetTargets(row, row.Target.SelectedItem as string);
        }
    }

    private void AddRow(TraceCallCondition? condition)
    {
        var target = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };

        var comparison = new ComboBox { Width = OperatorWidth };

        var value = new TextBox { Text = condition?.Value ?? string.Empty };

        var remove = new Button { Content = new SymbolIcon(Symbol.Delete) };

        var grid = new Grid { ColumnSpacing = 8 };

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(comparison, 1);
        Grid.SetColumn(value, 2);
        Grid.SetColumn(remove, 3);

        grid.Children.Add(target);
        grid.Children.Add(comparison);
        grid.Children.Add(value);
        grid.Children.Add(remove);

        var row = new ConditionRow(target, comparison, value);

        SetTargets(row, condition is null ? null : GetLabel(condition));

        SetOperators(row, condition is null ? null : Operators.FirstOrDefault(o => o.Operator == condition.Operator).Label);

        target.SelectionChanged += (_, _) => SetOperators(row, comparison.SelectedItem as string);

        remove.Click += (_, _) =>
        {
            Rows.Remove(row);

            ConditionsPanel.Children.Remove(grid);
        };

        Rows.Add(row);

        ConditionsPanel.Children.Add(grid);
    }

    private string GetLabel(TraceCallCondition condition) => condition.Target switch
    {
        TraceConditionTarget.Return => ReturnLabel,
        TraceConditionTarget.Argument => Targets.FirstOrDefault(t => t.Slot?.Name == condition.Argument?.Name)?.Label ?? string.Empty,
        _ => PatternTargets.First(t => t.TargetType == condition.Target).Label
    };

    private void SetTargets(ConditionRow row, string? selected)
    {
        row.Target.ItemsSource = Targets.Select(t => t.Label).ToList();

        row.Target.SelectedIndex = Math.Max(Targets.ToList().FindIndex(t => t.Label == selected), 0);
    }

    private void SetOperators(ConditionRow row, string? selected)
    {
        if (row.Target.SelectedIndex < 0)
        {
            return;
        }

        var target = Targets[row.Target.SelectedIndex];

        var operators = GetOperators(target);

        row.Comparison.ItemsSource = operators.Select(o => o.Label).ToList();

        row.Comparison.SelectedIndex = Math.Max(Array.FindIndex(operators, o => o.Label == selected), 0);

        row.Value.PlaceholderText = target.TargetType switch
        {
            TraceConditionTarget.CalledBy or TraceConditionTarget.CalledDirectlyBy 
                => FunctionPlaceholder,
            TraceConditionTarget.Operator 
                => $"Operator, such as {(Source.Operators.Count > 0 ? Source.Operators[0] : "Filter")}",
            _ => ValuePlaceholder
        };
    }

    private TraceCallCondition GetCondition(ConditionRow row)
    {
        var target = Targets[row.Target.SelectedIndex];

        return new TraceCallCondition(target.TargetType,
                                      target.Slot,
                                      target.Type,
                                      GetOperators(target)[row.Comparison.SelectedIndex].Operator,
                                      row.Value.Text.Trim());
    }

    private TraceFunctionChoice? FindFunction(string text)
        => Source.Functions.FirstOrDefault(f => string.Equals(f.Label, text.Trim(), StringComparison.OrdinalIgnoreCase))
           ?? Source.Functions.FirstOrDefault(f => string.Equals(f.Symbol, text.Trim(), StringComparison.OrdinalIgnoreCase));

    private async Task SetFunctionAsync(TraceFunctionChoice? function)
    {
        if (IsWatch || function is null || ReferenceEquals(function, Function))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(TrackName) || TrackName == Function?.Symbol)
        {
            TrackName = function.Symbol;

            NameBox.Text = TrackName;
        }

        Function = function;

        FunctionBox.Text = function.Label;

        await LoadTargetsAsync();
    }

    private static string GetFunctionText(TraceTrackRule? definition) => definition switch
    {
        null => string.Empty,
        { Source: TraceTickSourceType.Call } => $"{definition.Module}!{definition.Function}",
        _ => definition.Source.GetDescription()
    };

    private void OnTrackTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var text = sender.Text.Trim();

        sender.ItemsSource = Source.Tracks.Where(t => t.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void OnPlanPartTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var text = sender.Text.Trim();

        sender.ItemsSource = PlanIconParts.GetBindings()
                                          .Where(b => b.Contains(text, StringComparison.OrdinalIgnoreCase))
                                          .Take(MaximumSuggestions)
                                          .ToList();
    }

    private void OnFunctionTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var text = sender.Text.Trim();

        sender.ItemsSource = IsWatch
            ? Source.Classes.Where(c => c.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(MaximumSuggestions).ToList()
            : Source.Functions.Where(f => f.Label.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(MaximumSuggestions).ToList();
    }

#pragma warning disable VSTHRD100
    private async void OnFunctionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        => await SetFunctionAsync(args.SelectedItem as TraceFunctionChoice);

    private async void OnFunctionSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        => await SetFunctionAsync(args.ChosenSuggestion as TraceFunctionChoice ?? FindFunction(args.QueryText));

    private async void OnFunctionLostFocus(object sender, RoutedEventArgs e) => await SetFunctionAsync(FindFunction(FunctionBox.Text));
#pragma warning restore VSTHRD100

    private void OnAddConditionClick(object sender, RoutedEventArgs e) => AddRow(null);

    private void OnCategoryColourChanged(object sender, RoutedEventArgs e) => ColourButton.IsEnabled = CategoryColourBox.IsChecked != true;

    private void OnColourChanged(ColorPicker sender, ColorChangedEventArgs args)
        => ColourSwatch.Background = new SolidColorBrush(args.NewColor);

    private void OnBackgroundBoxChanged(object sender, RoutedEventArgs e) => BackgroundButton.IsEnabled = BackgroundBox.IsChecked == true;

    private void OnBackgroundChanged(ColorPicker sender, ColorChangedEventArgs args)
        => BackgroundSwatch.Background = new SolidColorBrush(args.NewColor);

    private void OnLengthChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => SetDataTypes(DataTypeBox.SelectedItem as string);

    private void ShowWatchFields(TraceTrackRule? existing)
    {
        Title = existing is null ? "Add Watch" : "Edit Watch";

        FunctionBox.Header = "Class";

        FunctionBox.PlaceholderText = "The operator's iterator class, such as CQScanTopNew";

        FunctionBox.Text = existing?.Function ?? string.Empty;

        FunctionBox.IsEnabled = true;

        LabelBox.PlaceholderText = "The name shown beside the value, such as Rows";

        if (string.IsNullOrWhiteSpace(TrackName))
        {
            TrackName = DefaultWatchTrack;

            NameBox.Text = TrackName;
        }

        WatchFields.Visibility = Visibility.Visible;

        OffsetBox.Text = existing is null ? string.Empty : $"0x{existing.Offset:X}";

        LengthBox.Value = existing is { Length: > 0 } ? existing.Length : DefaultWatchLength;

        SetDataTypes(existing?.DataType);

        UIElement[] hidden = [TitleBox, DescriptionBox, DetailsBox, ReturnDescriptionBox, PlanPartBox, CounterBox, PhaseBox, PlanDefaultBox];

        foreach (var element in hidden)
        {
            element.Visibility = Visibility.Collapsed;
        }
    }

    private void SetDataTypes(string? selected)
    {
        var length = double.IsNaN(LengthBox.Value) ? DefaultWatchLength : Math.Max(1, (int)LengthBox.Value);

        List<string> types = [HexType, .. DataDecoder.Decode(new byte[length]).Select(r => r.DataType).Distinct()];

        DataTypeBox.ItemsSource = types;

        DataTypeBox.SelectedItem = selected is not null && types.Contains(selected) ? selected : HexType;
    }

    private static int? ParseOffset(string text)
    {
        var trimmed = text.Trim();

        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return int.TryParse(trimmed[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) && hex >= 0 ? hex : null;
        }

        return int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private bool ShowError(string? error, ContentDialogButtonClickEventArgs args)
    {
        if (error is null)
        {
            return false;
        }

        ErrorText.Text = error;

        ErrorText.Visibility = Visibility.Visible;

        args.Cancel = true;

        return true;
    }

    private string GetColourText() => CategoryColourBox.IsChecked == true ? TraceTrackRule.CategoryColour : ToHex(ColourPicker.Color);

    private string? GetBackgroundText() => BackgroundBox.IsChecked == true ? ToHex(BackgroundPicker.Color) : null;

    private string? GetLabelText() => string.IsNullOrWhiteSpace(ValueLabel) ? null : ValueLabel.Trim();

    private void AddWatch(ContentDialogButtonClickEventArgs args)
    {
        var className = FunctionBox.Text.Trim();

        var offset = ParseOffset(OffsetBox.Text);

        var length = double.IsNaN(LengthBox.Value) ? 0 : (int)LengthBox.Value;

        var error = className.Length == 0 ? "Enter the operator's iterator class, such as CQScanTopNew"
                    : offset is null ? "Enter an offset, such as 0x40 or 64"
                    : length <= 0 ? "Enter a length of at least 1"
                    : string.IsNullOrWhiteSpace(TrackName) ? "Enter a name for the track"
                    : !IsFactor(HeightFactor) || !IsFactor(WidthFactor) ? "Enter a height and width greater than 0, such as 1 or 1.5"
                    : Rows.Any(r => string.IsNullOrWhiteSpace(r.Value.Text)) ? "Enter a value for every condition, or remove it"
                    : null;

        if (ShowError(error, args))
        {
            return;
        }

        Definition = new TraceTrackRule(TrackName.Trim(),
                                        AnyModule,
                                        className,
                                        GetColourText(),
                                        HeightFactor,
                                        WidthFactor,
                                        [.. Rows.Select(GetCondition)])
        {
            Label = GetLabelText(),
            Description = Existing?.Description,
            Details = Existing?.Details,
            Background = GetBackgroundText(),
            Source = TraceTickSourceType.Watch,
            Offset = offset!.Value,
            Length = length,
            DataType = DataTypeBox.SelectedItem is string type && type != HexType ? type : null,
            Value = Existing?.Value ?? 0
        };
    }

    private void OnAddClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (IsWatch)
        {
            AddWatch(args);

            return;
        }

        var function = FindFunction(FunctionBox.Text) ?? Function;

        var isSavedFunction = Existing is { Source: not TraceTickSourceType.Call }
                              || (function is null
                                  && Existing is not null
                                  && string.Equals(FunctionBox.Text.Trim(), GetFunctionText(Existing), StringComparison.OrdinalIgnoreCase));

        var error = function is null && !isSavedFunction ? "Choose a function from the list"
                    : string.IsNullOrWhiteSpace(TrackName) ? "Enter a name for the track"
                    : !IsFactor(HeightFactor) || !IsFactor(WidthFactor) ? "Enter a height and width greater than 0, such as 1 or 1.5"
                    : Rows.Any(r => string.IsNullOrWhiteSpace(r.Value.Text)) ? "Enter a value for every condition, or remove it"
                    : null;

        if (ShowError(error, args))
        {
            return;
        }

        Definition = new TraceTrackRule(TrackName.Trim(),
                                        function?.Module ?? Existing!.Module,
                                        function?.Symbol ?? Existing!.Function,
                                        GetColourText(),
                                        HeightFactor,
                                        WidthFactor,
                                        [.. Rows.Select(GetCondition)])
        {
            Label = GetLabelText(),
            Title = string.IsNullOrWhiteSpace(StepTitle) ? null : StepTitle.Trim(),
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            Details = string.IsNullOrWhiteSpace(Details) ? null : Details.Trim(),
            ReturnDescription = string.IsNullOrWhiteSpace(ReturnDescription) ? null : ReturnDescription.Trim(),
            PlanPart = string.IsNullOrWhiteSpace(PlanPart) ? null : PlanPart.Trim(),
            PlanPartColour = Existing?.PlanPartColour,
            IsCounter = CounterBox.IsChecked == true,
            IsPhase = PhaseBox.IsChecked == true,
            IsPlanDefault = PlanDefaultBox.IsChecked == true,
            IsDetailed = DetailedBox.IsChecked == true,
            Background = GetBackgroundText(),
            Source = Existing?.Source ?? TraceTickSourceType.Call,
            Value = Existing?.Value ?? 0
        };
    }

    private static string ToHex(Color colour)
        => colour.A == byte.MaxValue
            ? $"#{colour.R:X2}{colour.G:X2}{colour.B:X2}"
            : $"#{colour.A:X2}{colour.R:X2}{colour.G:X2}{colour.B:X2}";

    private sealed record ConditionTarget(string Label, TraceConditionTarget TargetType, ArgumentSlot? Slot, string Type);

    private sealed record ConditionRow(ComboBox Target, ComboBox Comparison, TextBox Value);
}

public sealed record OperatorTrackDialogSource(IReadOnlyList<TraceFunctionChoice> Functions,
                                               IReadOnlyList<string> Operators,
                                               IReadOnlyList<string> Tracks,
                                               IReadOnlyList<string> Classes,
                                               Func<TraceFunctionChoice, Task<ArgumentLayout?>> GetLayout);
