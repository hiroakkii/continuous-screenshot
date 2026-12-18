namespace ContinuousScreenshot;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 二重起動するとフックが二重に動くため、1 つだけ起動させる
        using var mutex = new Mutex(true, @"Local\ContinuousScreenshot_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Continuous Screenshot は既に起動しています。\nタスクトレイのアイコンを確認してください。",
                "Continuous Screenshot", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // csproj の ApplicationHighDpiMode (PerMonitorV2) などを適用する
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext());
    }
}
