namespace NetPulseMonitor;

internal static class Program
{
    private const string MutexName = @"Local\NetPulseMonitor_SingleInstance_Mutex";

    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogAndShowError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                LogAndShowError(ex);
        };

        try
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

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new UI.SystemTrayAppContext());
        }
        catch (Exception ex)
        {
            LogAndShowError(ex);
        }
    }

    private static void LogAndShowError(Exception ex)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "NetPulseMonitor");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch
        {
            // Ignore logging failures
        }

        MessageBox.Show(
            ex.Message + "\n\nDetails: %AppData%\\NetPulseMonitor\\error.log",
            "NetPulse Monitor Error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
