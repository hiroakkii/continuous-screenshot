using System.Diagnostics;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace ContinuousScreenshot;

/// <summary>タスクトレイに常駐し、PrtSc を受けて撮影から保存までを進める。</summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "ContinuousScreenshot";

    private readonly AppSettings _settings;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _icon;
    private readonly KeyboardHook? _hook;
    private readonly ToolStripMenuItem _sequentialItem;
    private readonly ToolStripMenuItem _startupItem;

    private bool _busy;
    private string? _lastSavedPath;

    public TrayApplicationContext()
    {
        _settings = AppSettings.Load();
        _icon = CreateTrayIcon();

        _sequentialItem = new ToolStripMenuItem("連番モード（ダイアログなしで自動保存）", null, (_, _) => ToggleSequentialMode());
        _startupItem = new ToolStripMenuItem("Windows の起動時に開始", null, (_, _) => ToggleStartup());

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("撮影する", null, (_, _) => CaptureFromMenu()) { Font = new Font(menu.Font, FontStyle.Bold) });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_sequentialItem);
        menu.Items.Add("連番モードの設定...", null, (_, _) => ShowSequenceSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("保存フォルダを開く", null, (_, _) => OpenCurrentFolder());
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => ExitThread());
        menu.Opening += (_, _) => RefreshMenu();

        _trayIcon = new NotifyIcon
        {
            Icon = _icon,
            ContextMenuStrip = menu,
            Visible = true,
        };
        _trayIcon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) CaptureFromMenu();
        };
        _trayIcon.BalloonTipClicked += (_, _) => RevealLastSaved();

        try
        {
            _hook = new KeyboardHook();
            _hook.PrintScreenPressed += (_, _) => StartCapture();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"PrtSc キーの監視を開始できませんでした。\nトレイアイコンのメニューから撮影できます。\n\n{ex.Message}",
                "Continuous Screenshot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        RefreshMenu();

        if (!_settings.WelcomeShown)
        {
            _settings.WelcomeShown = true;
            _settings.Save();
            _trayIcon.ShowBalloonTip(5000, "Continuous Screenshot を起動しました",
                "PrtSc キーで撮影できます。設定はトレイアイコンの右クリックメニューから変更できます。", ToolTipIcon.Info);
        }
    }

    private void RefreshMenu()
    {
        _sequentialItem.Checked = _settings.SequentialMode;
        _startupItem.Checked = IsStartupEnabled();
        var mode = _settings.SequentialMode ? "連番モード" : "通常モード";
        _trayIcon.Text = $"Continuous Screenshot（{mode}）";
    }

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
            MessageBox.Show($"撮影に失敗しました。\n{ex.Message}", "Continuous Screenshot", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                key.SetValue(RunValueName, $"\"{Environment.ProcessPath}\"");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"自動起動の設定を変更できませんでした。\n{ex.Message}", "Continuous Screenshot",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        RefreshMenu();
    }

    /// <summary>画像ファイルを同梱しなくて済むよう、トレイアイコン（カメラ）をコードで描く。</summary>
    private static Icon CreateTrayIcon()
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var body = new SolidBrush(Color.FromArgb(0, 120, 215));
            using var path = RoundedRect(new Rectangle(2, 8, 28, 20), 5);
            g.FillPath(body, path);
            g.FillRectangle(body, 10, 4, 12, 6);
            g.FillEllipse(Brushes.White, 9, 11, 14, 14);
            g.FillEllipse(body, 12, 14, 8, 8);
            g.FillEllipse(Brushes.White, 24, 11, 3, 3);
        }
        var handle = bmp.GetHicon();
        return Icon.FromHandle(handle); // アプリ終了まで使うのでハンドルはそのままにする
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void ExitThreadCore()
    {
        _hook?.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _icon.Dispose();
        base.ExitThreadCore();
    }
}
