namespace ContinuousScreenshot;

internal static class Program
{
    private const string MutexName = @"Local\ContinuousScreenshot_SingleInstance";

    /// <summary>2 つ目の起動（タスクバーのピンのクリックなど）を、起動中のアプリに知らせるイベント。</summary>
    public const string ShowMenuEventName = @"Local\ContinuousScreenshot_ShowMenu";

    /// <summary>Windows の自動起動から起動されたことを示す引数。</summary>
    public const string AutoStartArgument = "--autostart";

    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // 既に起動している → 起動中のアプリにメニューを出してもらって終わる。
            // こちらはユーザーのクリックで起動したので前面に出る権利を持っている。それを譲る。
            NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);
            if (EventWaitHandle.TryOpenExisting(ShowMenuEventName, out var showMenu))
            {
                using (showMenu) showMenu.Set();
            }
            else
            {
                MessageBox.Show("Continuous Screenshot は既に起動しています。\nタスクトレイのアイコンを確認してください。",
                    "Continuous Screenshot", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return;
        }

        // csproj の ApplicationHighDpiMode (PerMonitorV2) などを適用する
        ApplicationConfiguration.Initialize();
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        bool autoStart = args.Contains(AutoStartArgument, StringComparer.OrdinalIgnoreCase);
        Application.Run(new TrayApplicationContext(autoStart));
    }
}
