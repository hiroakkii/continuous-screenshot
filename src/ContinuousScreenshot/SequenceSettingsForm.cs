namespace ContinuousScreenshot;

/// <summary>連番モード（ダイアログなしで自動保存）の設定画面。</summary>
internal sealed class SequenceSettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly TextBox _prefixBox = new() { Width = 260, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly NumericUpDown _digitsBox = new() { Minimum = 1, Maximum = 6, Width = 60 };
    private readonly ComboBox _formatBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
    private readonly TextBox _folderBox = new() { Width = 260, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly Label _previewLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText };

    public SequenceSettingsForm(AppSettings settings)
    {
        _settings = settings;
        SuspendLayout();

        _prefixBox.Text = settings.SequencePrefix;
        _digitsBox.Value = Math.Clamp(settings.SequenceDigits, 1, 6);
        _formatBox.Items.AddRange(new object[] { ".png", ".jpg" });
        _formatBox.SelectedIndex = settings.SequenceFormat == ImageFileFormat.Jpeg ? 1 : 0;
        _folderBox.Text = settings.SequenceFolder;

        _prefixBox.TextChanged += (_, _) => UpdatePreview();
        _digitsBox.ValueChanged += (_, _) => UpdatePreview();
        _formatBox.SelectedIndexChanged += (_, _) => UpdatePreview();
        _folderBox.TextChanged += (_, _) => UpdatePreview();

        var browseButton = new Button { Text = "参照...", AutoSize = true };
        browseButton.Click += (_, _) => BrowseFolder();

        var okButton = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(90, 0) };
        okButton.Click += (_, _) => Apply();
        var cancelButton = new Button { Text = "キャンセル", AutoSize = true, MinimumSize = new Size(90, 0), DialogResult = DialogResult.Cancel };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(okButton);

        var digitsRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        digitsRow.Controls.Add(_digitsBox);
        digitsRow.Controls.Add(new Label { Text = "桁　形式", AutoSize = true, Margin = new Padding(4, 6, 4, 0) });
        digitsRow.Controls.Add(_formatBox);

        var description = new Label
        {
            Text = "PrtSc で範囲を選ぶと、ダイアログを出さずに連番で自動保存します。\n番号はフォルダ内の既存ファイルの続きから振られます。",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8),
        };

        var layout = new TableLayoutPanel
        {
            ColumnCount = 3,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        layout.Controls.Add(description, 0, 0);
        layout.SetColumnSpan(description, 3);
        layout.Controls.Add(MakeLabel("ファイル名の先頭"), 0, 1);
        layout.Controls.Add(_prefixBox, 1, 1);
        layout.Controls.Add(MakeLabel("番号"), 0, 2);
        layout.Controls.Add(digitsRow, 1, 2);
        layout.Controls.Add(MakeLabel("保存先"), 0, 3);
        layout.Controls.Add(_folderBox, 1, 3);
        layout.Controls.Add(browseButton, 2, 3);
        layout.Controls.Add(_previewLabel, 1, 4);
        layout.SetColumnSpan(_previewLabel, 2);
        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 3);

        Text = "連番モードの設定";
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AcceptButton = okButton;
        CancelButton = cancelButton;
        Controls.Add(layout);

        ResumeLayout(false);
        PerformLayout();
        UpdatePreview();
    }

    private static Label MakeLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 8, 6),
    };

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        NativeMethods.ForceForeground(Handle);
        Activate();
    }

    private ImageFileFormat SelectedFormat => _formatBox.SelectedIndex == 1 ? ImageFileFormat.Jpeg : ImageFileFormat.Png;

    private void UpdatePreview()
    {
        try
        {
            var path = ImageSaver.NextSequentialPath(_folderBox.Text.Trim(), _prefixBox.Text, (int)_digitsBox.Value, SelectedFormat);
            _previewLabel.Text = "次に保存されるファイル: " + Path.GetFileName(path);
        }
        catch (Exception)
        {
            _previewLabel.Text = "次に保存されるファイル: （フォルダを確認してください）";
        }
    }

    private void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "連番で保存するフォルダを選択",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        if (Directory.Exists(_folderBox.Text)) dialog.SelectedPath = _folderBox.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _folderBox.Text = dialog.SelectedPath;
        }
    }

    private void Apply()
    {
        var prefix = _prefixBox.Text;
        if (prefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            Warn("ファイル名の先頭に次の文字は使えません:\n\\ / : * ? \" < > |");
            return;
        }

        string folder;
        try
        {
            folder = Path.GetFullPath(_folderBox.Text.Trim());
        }
        catch (Exception)
        {
            Warn("保存先フォルダを正しく指定してください。");
            return;
        }

        if (!Directory.Exists(folder))
        {
            var answer = MessageBox.Show(this, $"フォルダが存在しません。作成しますか？\n{folder}",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                Warn($"フォルダを作成できませんでした。\n{ex.Message}");
                return;
            }
        }

        _settings.SequencePrefix = prefix;
        _settings.SequenceDigits = (int)_digitsBox.Value;
        _settings.SequenceFormat = SelectedFormat;
        _settings.SequenceFolder = folder;
        _settings.Save();

        DialogResult = DialogResult.OK;
        Close();
    }

    private void Warn(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
