using WinUIEx.Messaging;

namespace InternalsViewer.UI.App.Helpers;

public static class AltKeyBeep
{
    private const uint MenuCharMessage = 0x0120;

    private const int CloseMenuResult = 1 << 16;

    public static WindowMessageMonitor Silence(Window window)
    {
        var monitor = new WindowMessageMonitor(window);

        monitor.WindowMessageReceived += OnWindowMessageReceived;

        return monitor;
    }

    private static void OnWindowMessageReceived(object? sender, WindowMessageEventArgs e)
    {
        if (e.Message.MessageId != MenuCharMessage || !KeyboardState.IsAltDown())
        {
            return;
        }

        e.Result = CloseMenuResult;

        e.Handled = true;
    }
}
