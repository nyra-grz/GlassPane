namespace GlassPane;

internal static class Program
{
    private const string MutexName = "Local\\GlassPane_SingleInstance_Mutex_v1";
    private const string ShowMessageName = "GlassPane_RevealWindow_Message_v1";

    [STAThread]
    private static void Main()
    {
        uint showMessageId = NativeMethods.RegisterWindowMessage(ShowMessageName);

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // If GlassPane is already running (e.g. hidden via hotkey), reveal the existing window
            NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, showMessageId, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new MainOverlayForm(showMessageId));
    }
}
