using System.Collections.Generic;
using System.Windows.Input;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace InternalsViewer.UI.App.Views.Query.Trace.ExecutionTrace;

public sealed partial class ExecutionTraceView : UserControl, IDisposable
{
    private const string RunText = "Run";

    private const string PauseText = "Pause";

    private const string RunShortcut = "F5";

    private const string PauseShortcut = "Ctrl+Alt+Break";

    private const string RunGlyph = "\uE768";

    private const string PauseGlyph = "\uE769";

    private const string PreviousRowText = "Previous Row";

    private const string NextRowText = "Next Row";

    private const string PreviousBreakpointText = "Previous Breakpoint";

    private const string NextBreakpointText = "Next Breakpoint";

    public ExecutionTraceView()
    {
        InitializeComponent();

        foreach (var accelerator in KeyboardAccelerators)
        {
            accelerator.ScopeOwner = this;
        }

        DataContextChanged += OnDataContextChanged;

        TreeControl.RouteChanged += OnRouteChanged;

        TreeControl.FieldsReset += OnFieldsReset;

        TreeControl.NodeWidthsChanged += OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged += OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged += OnOffsetVisibleChanged;
    }

    public ExecutionTraceViewModel? ViewModel => DataContext as ExecutionTraceViewModel;

    public static string GetPlayLabel(bool isPlaying) => isPlaying ? PauseText : RunText;

    public static string GetPlayShortcut(bool isPlaying) => isPlaying ? PauseShortcut : RunShortcut;

    public static string GetPlayToolTip(bool isPlaying) => $"{GetPlayLabel(isPlaying)} ({GetPlayShortcut(isPlaying)})";

    public static string GetPlayGlyph(bool isPlaying) => isPlaying ? PauseGlyph : RunGlyph;

    public static string GetPreviousLabel(bool hasBreakpoints) => hasBreakpoints ? PreviousBreakpointText : PreviousRowText;

    public static string GetNextLabel(bool hasBreakpoints) => hasBreakpoints ? NextBreakpointText : NextRowText;

    public void Dispose()
    {
        DataContextChanged -= OnDataContextChanged;

        TreeControl.RouteChanged -= OnRouteChanged;

        TreeControl.FieldsReset -= OnFieldsReset;

        TreeControl.NodeWidthsChanged -= OnNodeWidthsChanged;

        TreeControl.ActivityVisibleChanged -= OnActivityVisibleChanged;

        TreeControl.OffsetVisibleChanged -= OnOffsetVisibleChanged;

        TreeControl.Dispose();
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        TreeControl.SetIndicator(ViewModel?.Indicator);

        Bindings.Update();
    }

    private void OnRouteChanged(object? sender, long? node) => ViewModel?.SelectPath(node);

    private void OnNodeWidthsChanged(object? sender, IReadOnlyDictionary<long, double?> widths) => ViewModel?.SetNodeWidths(widths);

    private void OnFieldsReset(object? sender, EventArgs e) => ViewModel?.ResetAllFields();

    private void OnActivityVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetActivityVisible(isVisible);

    private void OnOffsetVisibleChanged(object? sender, bool isVisible) => ViewModel?.SetOffsetVisible(isVisible);

    private void OnRunInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        => Invoke(ViewModel?.RunCommand, args);

    private void OnPauseInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        => Invoke(ViewModel?.PauseCommand, args);

    private void OnNextBreakpointInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        => Invoke(ViewModel?.NextBreakpointCommand, args);

    private void OnPreviousBreakpointInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        => Invoke(ViewModel?.PreviousBreakpointCommand, args);

    private void OnClearBreakpointsInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        => Invoke(ViewModel?.ClearBreakpointsCommand, args);

    private static void Invoke(ICommand? command, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (command?.CanExecute(null) != true)
        {
            return;
        }

        command.Execute(null);

        args.Handled = true;
    }
}
