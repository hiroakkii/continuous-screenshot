namespace ContinuousScreenshot;

/// <summary>撮影後に表示する「ファイル名・保存先」ダイアログ。</summary>
internal sealed class SaveDialogForm : Form
{
    private readonly Bitmap _image;
    private readonly AppSettings _settings;

    private readonly TextBox _nameBox = new() { Width = 300, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly ComboBox _formatBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
    private readonly TextBox _folderBox = new() { Width = 300, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly CheckBox _clipboardBox = new() { Text = "クリップボードにもコピーする", AutoSize = true };
    private readonly ZoomImageView _preview = new();
    private readonly Label _zoomLabel = new();
    private readonly ToolTip _toolTip = new();

    /// <summary>保存したファイルのパス。</summary>
    public string? SavedPath { get; private set; }

    public SaveDialogForm(Bitmap image, AppSettings settings)
    {
        _image = image;
        _settings = settings;

        SuspendLayout();

        _preview.Image = image;
        _preview.Dock = DockStyle.Fill;
        _preview.Margin = new Padding(0, 0, 0, 4);
        _preview.ZoomChanged += (_, _) => UpdateZoomLabel();

        var zoomBar = BuildZoomBar(image);

        _nameBox.Text = DefaultFileName(settings.FileNameTemplate);

        _formatBox.Items.AddRange(new object[] { ".png", ".jpg" });
        _formatBox.SelectedIndex = settings.Format == ImageFileFormat.Jpeg ? 1 : 0;

        _folderBox.Text = settings.LastFolder;
        _clipboardBox.Checked = settings.CopyToClipboard;

        var browseButton = new Button { Text = "参照...", AutoSize = true };
        browseButton.Click += (_, _) => BrowseFolder();

        var saveButton = new Button { Text = "保存", AutoSize = true, MinimumSize = new Size(90, 0) };
        saveButton.Click += (_, _) => SaveImage();
        var cancelButton = new Button { Text = "キャンセル", AutoSize = true, MinimumSize = new Size(90, 0), DialogResult = DialogResult.Cancel };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(saveButton);

        var layout = new TableLayoutPanel
        {
            ColumnCount = 3,
            RowCount = 6,
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // プレビューが残りの高さをすべて使う
        for (int i = 1; i < 6; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(_preview, 0, 0);
        layout.SetColumnSpan(_preview, 3);
        layout.Controls.Add(zoomBar, 0, 1);
        layout.SetColumnSpan(zoomBar, 3);

        layout.Controls.Add(MakeLabel("ファイル名"), 0, 2);
        layout.Controls.Add(_nameBox, 1, 2);
        layout.Controls.Add(_formatBox, 2, 2);

        layout.Controls.Add(MakeLabel("保存先"), 0, 3);
        layout.Controls.Add(_folderBox, 1, 3);
        layout.Controls.Add(browseButton, 2, 3);

        layout.Controls.Add(_clipboardBox, 1, 4);
        layout.SetColumnSpan(_clipboardBox, 2);

        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 3);

        Text = "スクリーンショットを保存";
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable; // ウィンドウを広げればプレビューも大きくなる
        MaximizeBox = true;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        ShowInTaskbar = true;
        KeyPreview = true;
        ClientSize = new Size(Math.Max(settings.SaveDialogWidth, 560), Math.Max(settings.SaveDialogHeight, 460));
        MinimumSize = new Size(520, 420);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
        Controls.Add(layout);

        ResumeLayout(false);
        PerformLayout();
    }

    private Control BuildZoomBar(Bitmap image)
    {
        Button MakeButton(string text, string tip, Action action)
        {
            var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(36, 0), Margin = new Padding(0, 0, 4, 0) };
            button.Click += (_, _) => action();
            _toolTip.SetToolTip(button, tip);
            return button;
        }

        var bar = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 8),
        };
        bar.Controls.Add(MakeButton("－", "縮小 (Ctrl + -)", _preview.ZoomOut));
        bar.Controls.Add(MakeButton("＋", "拡大 (Ctrl + +)", _preview.ZoomIn));
        bar.Controls.Add(MakeButton("全体", "ウィンドウに合わせる (Ctrl + 0)", _preview.ZoomToFit));
        bar.Controls.Add(MakeButton("100%", "実際の大きさ (Ctrl + 1)", _preview.ZoomActualSize));

        _zoomLabel.AutoSize = true;
        _zoomLabel.Margin = new Padding(8, 6, 12, 0);
        bar.Controls.Add(_zoomLabel);

        bar.Controls.Add(new Label
        {
            Text = $"{image.Width} × {image.Height}　｜　ホイール: 拡大縮小　ドラッグ: 移動　ダブルクリック: 全体 ⇔ 100%",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 6, 0, 0),
        });
        return bar;
    }

    private void UpdateZoomLabel() =>
        _zoomLabel.Text = $"{Math.Round(_preview.Zoom * 100)}%" + (_preview.IsFitMode ? "（全体）" : "");

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.Oemplus:
            case Keys.Control | Keys.Shift | Keys.Oemplus:
            case Keys.Control | Keys.Add:
                _preview.ZoomIn();
                return true;
            case Keys.Control | Keys.OemMinus:
            case Keys.Control | Keys.Subtract:
                _preview.ZoomOut();
                return true;
            case Keys.Control | Keys.D0:
            case Keys.Control | Keys.NumPad0:
                _preview.ZoomToFit();
                return true;
            case Keys.Control | Keys.D1:
            case Keys.Control | Keys.NumPad1:
                _preview.ZoomActualSize();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // 次回も同じ大きさで開けるよう、96 DPI 換算で覚えておく
        if (WindowState == FormWindowState.Normal)
        {
            float scale = DeviceDpi / 96f;
            _settings.SaveDialogWidth = (int)(ClientSize.Width / scale);
            _settings.SaveDialogHeight = (int)(ClientSize.Height / scale);
            _settings.Save();
        }
        _toolTip.Dispose();
        base.OnFormClosed(e);
    }

    private static Label MakeLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 8, 6),
    };

    private static string DefaultFileName(string template)
    {
        try
        {
            return string.Format(template, DateTime.Now);
        }
        catch (FormatException)
        {
            return DateTime.Now.ToString("'screenshot_'yyyyMMdd_HHmmss");
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        NativeMethods.ForceForeground(Handle);
        Activate();
        // すぐに名前を打ち込めるよう全選択しておく
        _nameBox.Focus();
        _nameBox.SelectAll();
    }

    private void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "保存先フォルダを選択",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        if (Directory.Exists(_folderBox.Text)) dialog.SelectedPath = _folderBox.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _folderBox.Text = dialog.SelectedPath;
        }
    }

    private void SaveImage()
    {
        var error = ImageSaver.ValidateFileName(_nameBox.Text, out var name);
        if (error != null)
        {
            ShowWarning(error);
            _nameBox.Focus();
            return;
        }

        var folder = _folderBox.Text.Trim();
        if (folder.Length == 0)
        {
            ShowWarning("保存先フォルダを指定してください。");
            _folderBox.Focus();
            return;
        }

        try
        {
            folder = Path.GetFullPath(folder);
        }
        catch (Exception)
        {
            ShowWarning("保存先フォルダのパスが正しくありません。");
            _folderBox.Focus();
            return;
        }

        if (!Directory.Exists(folder))
        {
            var answer = MessageBox.Show(this, $"フォルダが存在しません。作成しますか？\n{folder}",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        var format = _formatBox.SelectedIndex == 1 ? ImageFileFormat.Jpeg : ImageFileFormat.Png;
        var path = Path.Combine(folder, name + ImageSaver.Extension(format));

        if (File.Exists(path))
        {
            var answer = MessageBox.Show(this, $"「{Path.GetFileName(path)}」は既に存在します。上書きしますか？",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                _nameBox.Focus();
                _nameBox.SelectAll();
                return;
            }
        }

        try
        {
            Directory.CreateDirectory(folder);
            ImageSaver.Save(_image, path, format);
            if (_clipboardBox.Checked) Clipboard.SetImage(_image);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"保存できませんでした。\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _settings.LastFolder = folder;
        _settings.Format = format;
        _settings.CopyToClipboard = _clipboardBox.Checked;
        _settings.Save();

        SavedPath = path;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowWarning(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
