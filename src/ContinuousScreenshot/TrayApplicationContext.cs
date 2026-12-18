using System.Diagnostics;
using System.Drawing.Imaging;
using Microsoft.Win32;

namespace ContinuousScreenshot;

/// <summary>
/// タスクトレイに常駐し、PrtSc を受けて撮影から保存までを進める。
/// タスクバーにピン留めしたアイコンをクリックすると（= 2 つ目の起動）、メニューを表示する。
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "ContinuousScreenshot";
    private const string AppName = "Continuous Screenshot";

    private readonly AppSettings _settings;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _activeIcon;
    private readonly Icon _stoppedIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _startStopItem;
    private readonly ToolStripMenuItem _sequentialItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly NativeWindow _menuOwner = new();
    private readonly EventWaitHandle _showMenuEvent;
    private readonly RegisteredWaitHandle _showMenuWait;

    private KeyboardHook? _hook;
    private bool _busy;
    private string? _lastSavedPath;

    public TrayApplicationContext(bool autoStart)
    {
        _settings = AppSettings.Load();
        _activeIcon = LoadAppIcon();
        _stoppedIcon = CreateGrayIcon(_activeIcon);

        _statusItem = new ToolStripMenuItem { Enabled = false };
        _startStopItem = new ToolStripMenuItem("", null, (_, _) => ToggleMonitoring());
        _sequentialItem = new ToolStripMenuItem("連番モード（ダイアログなしで自動保存）", null, (_, _) => ToggleSequentialMode());
        _startupItem = new ToolStripMenuItem("Windows の起動時に開始", null, (_, _) => ToggleStartup());

        _menu = new ContextMenuStrip();
        _menu.Items.Add(_statusItem);
        _menu.Items.Add(_startStopItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(new ToolStripMenuItem("今すぐ撮影する", null, (_, _) => CaptureFromMenu()) { Font = new Font(_menu.Font, FontStyle.Bold) });
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_sequentialItem);
        _menu.Items.Add("連番モードの設定...", null, (_, _) => ShowSequenceSettings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("保存フォルダを開く", null, (_, _) => OpenCurrentFolder());
        _menu.Items.Add(_startupItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("終了", null, (_, _) => ExitThread());
        _menu.Opening += (_, _) => RefreshMenu();

        _trayIcon = new NotifyIcon
        {
            Icon = _activeIcon,
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _trayIcon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) CaptureFromMenu();
        };
        _trayIcon.BalloonTipClicked += (_, _) => RevealLastSaved();

        // メニューを前面に出すための見えないウィンドウ（NotifyIcon と同じ方法）
        _menuOwner.CreateHandle(new CreateParams());

        // タスクバーのピンが押されたら（2 つ目の起動から合図が来たら）メニューを出す
        _showMenuEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowMenuEventName);
        var ui = SynchronizationContext.Current!;
        _showMenuWait = ThreadPool.RegisterWaitForSingleObject(_showMenuEvent,
            (_, _) => ui.Post(_ => ShowMenuAtCursor(), null), null, Timeout.Infinite, false);

        StartMonitoring(showError: true);
        RefreshMenu();

        if (!autoStart)
        {
            _trayIcon.ShowBalloonTip(4000, $"{AppName} を起動しました",
                "PrtSc キーで撮影できます。タスクバーのアイコンをもう一度クリックするとメニューが開きます。", ToolTipIcon.Info);
        }
    }

    // ---------------- メニュー ----------------

    private void RefreshMenu()
    {
        bool running = _hook != null;
        _statusItem.Text = running ? "● 動作中（PrtSc で撮影できます）" : "○ 停止中（PrtSc は通常の動作）";
        _startStopItem.Text = running ? "停止する" : "開始する";
        _sequentialItem.Checked = _settings.SequentialMode;
        _startupItem.Checked = IsStartupEnabled();

        _trayIcon.Icon = running ? _activeIcon : _stoppedIcon;
        var mode = _settings.SequentialMode ? "連番モード" : "通常モード";
        _trayIcon.Text = running ? $"{AppName}（動作中・{mode}）" : $"{AppName}（停止中）";
    }

    /// <summary>マウスカーソルの位置（タスクバーのピンの上）にメニューを出す。</summary>
    private void ShowMenuAtCursor()
    {
        if (_busy) return; // 撮影中・ダイアログ表示中は出さない

        RefreshMenu();
        // 前面に出しておかないと、メニューの外をクリックしても閉じなくなる
        NativeMethods.ForceForeground(_menuOwner.Handle);
        _menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveRight);
        NativeMethods.PostMessage(_menuOwner.Handle, NativeMethods.WM_NULL, IntPtr.Zero, IntPtr.Zero);
    }

    // ---------------- 開始 / 停止 ----------------

    private void StartMonitoring(bool showError)
    {
        if (_hook != null) return;
        try
        {
            _hook = new KeyboardHook();
            _hook.PrintScreenPressed += (_, _) => StartCapture();
        }
        catch (Exception ex)
        {
            _hook = null;
            if (showError)
            {
                MessageBox.Show($"PrtSc キーの監視を開始できませんでした。\nメニューの「今すぐ撮影する」からは撮影できます。\n\n{ex.Message}",
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    private void StopMonitoring()
    {
        _hook?.Dispose();
        _hook = null;
    }

    private void ToggleMonitoring()
    {
        if (_hook != null)
        {
            StopMonitoring();
            _trayIcon.ShowBalloonTip(2000, "停止しました", "PrtSc キーは Windows 標準の動作に戻ります。", ToolTipIcon.Info);
        }
        else
        {
            StartMonitoring(showError: true);
            if (_hook != null)
                _trayIcon.ShowBalloonTip(2000, "開始しました", "PrtSc キーで撮影できます。", ToolTipIcon.Info);
        }
        RefreshMenu();
    }

    // ---------------- 撮影 ----------------

    private void CaptureFromMenu()
    {
        // メニューが閉じて画面から消えるのを待ってから撮影する
        var timer = new System.Windows.Forms.Timer { Interval = 300 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            StartCapture();
        };
        timer.Start();
    }

    private void StartCapture()
    {
        if (_busy) return; // ダイアログ表示中などは無視
        _busy = true;
        try
        {
            using var screen = ScreenCapture.CaptureVirtualScreen(out var bounds);

            Rectangle region;
            using (var overlay = new CaptureOverlayForm(screen, bounds))
            {
                if (overlay.ShowDialog() != DialogResult.OK || overlay.SelectedRegion is not { } selected) return;
                region = selected;
            }

            using var shot = ScreenCapture.Crop(screen, region);
            if (_settings.SequentialMode)
            {
                SaveSequential(shot);
            }
            else
            {
                using var dialog = new SaveDialogForm(shot, _settings);
                if (dialog.ShowDialog() == DialogResult.OK && dialog.SavedPath != null)
                {
                    _lastSavedPath = dialog.SavedPath;
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"撮影に失敗しました。\n{ex.Message}", AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _busy = false;
        }
    }

    private void SaveSequential(Bitmap shot)
    {
        try
        {
            Directory.CreateDirectory(_settings.SequenceFolder);
            var path = ImageSaver.NextSequentialPath(_settings.SequenceFolder, _settings.SequencePrefix,
                _settings.SequenceDigits, _settings.SequenceFormat);
            ImageSaver.Save(shot, path, _settings.SequenceFormat);
            _lastSavedPath = path;
            _trayIcon.ShowBalloonTip(1500, "保存しました", Path.GetFileName(path), ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _trayIcon.ShowBalloonTip(5000, "保存できませんでした", ex.Message, ToolTipIcon.Error);
        }
    }

    // ---------------- 連番モード ----------------

    private void ToggleSequentialMode()
    {
        if (_settings.SequentialMode)
        {
            _settings.SequentialMode = false;
        }
        else
        {
            // オンにするときは、保存先と名前を確認してもらう
            if (!ShowSequenceSettings()) return;
            _settings.SequentialMode = true;
        }
        _settings.Save();
        RefreshMenu();
    }

    private bool ShowSequenceSettings()
    {
        if (_busy) return false;
        _busy = true;
        try
        {
            using var form = new SequenceSettingsForm(_settings);
            return form.ShowDialog() == DialogResult.OK;
        }
        finally
        {
            _busy = false;
        }
    }

    // ---------------- その他 ----------------

    private void OpenCurrentFolder()
    {
        var folder = _settings.SequentialMode ? _settings.SequenceFolder : _settings.LastFolder;
        if (Directory.Exists(folder))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
    }

    private void RevealLastSaved()
    {
        if (_lastSavedPath != null && File.Exists(_lastSavedPath))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastSavedPath}\"") { UseShellExecute = true });
        }
    }

    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string;
    }

    private void ToggleStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (IsStartupEnabled())
            {
                key.DeleteValue(RunValueName, false);
            }
            else
            {
                key.SetValue(RunValueName, $"\"{Environment.ProcessPath}\" {Program.AutoStartArgument}");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"自動起動の設定を変更できませんでした。\n{ex.Message}", AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        RefreshMenu();
    }

    /// <summary>埋め込んだ app.ico から、トレイに合う大きさのアイコンを読み込む。</summary>
    private static Icon LoadAppIcon()
    {
        using var stream = typeof(TrayApplicationContext).Assembly.GetManifestResourceStream("app.ico")
                           ?? throw new InvalidOperationException("アイコンが見つかりません。");
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    /// <summary>停止中用に、アイコンを灰色にしたものを作る。</summary>
    private static Icon CreateGrayIcon(Icon source)
    {
        using var color = source.ToBitmap();
        using var gray = new Bitmap(color.Width, color.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(gray))
        using (var attributes = new ImageAttributes())
        {
            // 明るさだけを残してモノクロにし、少し薄くする
            attributes.SetColorMatrix(new ColorMatrix(new[]
            {
                new[] { 0.30f, 0.30f, 0.30f, 0f, 0f },
                new[] { 0.59f, 0.59f, 0.59f, 0f, 0f },
                new[] { 0.11f, 0.11f, 0.11f, 0f, 0f },
                new[] { 0f, 0f, 0f, 0.75f, 0f },
                new[] { 0.10f, 0.10f, 0.10f, 0f, 1f },
            }));
            g.DrawImage(color, new Rectangle(0, 0, gray.Width, gray.Height), 0, 0, color.Width, color.Height,
                GraphicsUnit.Pixel, attributes);
        }
        return Icon.FromHandle(gray.GetHicon()); // アプリ終了まで使うのでハンドルはそのままにする
    }

    protected override void ExitThreadCore()
    {
        _showMenuWait.Unregister(null);
        _showMenuEvent.Dispose();
        StopMonitoring();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menu.Dispose();
        _menuOwner.DestroyHandle();
        _activeIcon.Dispose();
        _stoppedIcon.Dispose();
        base.ExitThreadCore();
    }
}
