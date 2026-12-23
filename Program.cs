namespace NetPulseMonitor;

internal static class Program
{
    private const string MutexName = @"Local\NetPulseMonitor_SingleInstance_Mutex";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, MutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            MessageBox.Show(
                "NetPulse Monitor is already running in the system tray.",
                "NetPulse Monitor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new UI.SystemTrayAppContext());
    }
}
