using System.Text.Json;
using System.Text.Json.Serialization;

namespace ContinuousScreenshot;

internal enum ImageFileFormat
{
    Png,
    Jpeg,
}

/// <summary>%APPDATA%\ContinuousScreenshot\settings.json に保存される設定。</summary>
internal sealed class AppSettings
{
    private static readonly string SettingsDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ContinuousScreenshot");

    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    // ---- 通常モード（毎回ダイアログ） ----

    /// <summary>前回保存したフォルダ。</summary>
    public string LastFolder { get; set; } = DefaultFolder();

    /// <summary>ファイル名の初期値。{0} に撮影日時が入る（.NET の書式指定）。</summary>
    public string FileNameTemplate { get; set; } = "screenshot_{0:yyyyMMdd_HHmmss}";

    public ImageFileFormat Format { get; set; } = ImageFileFormat.Png;

    public bool CopyToClipboard { get; set; }

    // ---- 連番モード（ダイアログなしで自動保存） ----

    public bool SequentialMode { get; set; }

    public string SequencePrefix { get; set; } = "screenshot_";

    public int SequenceDigits { get; set; } = 3;

    public string SequenceFolder { get; set; } = DefaultFolder();

    public ImageFileFormat SequenceFormat { get; set; } = ImageFileFormat.Png;

    // ---- その他 ----

    /// <summary>保存ダイアログの大きさ（96 DPI 換算）。</summary>
    public int SaveDialogWidth { get; set; } = 760;

    public int SaveDialogHeight { get; set; } = 600;

    public static string DefaultFolder() =>
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings != null)
                {
                    settings.Normalize();
                    return settings;
                }
            }
        }
        catch (Exception)
        {
            // 壊れた設定ファイルは無視して初期値で起動する
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception)
        {
            // 設定が保存できなくても撮影機能は止めない
        }
    }

    private void Normalize()
    {
        if (string.IsNullOrWhiteSpace(LastFolder)) LastFolder = DefaultFolder();
        if (string.IsNullOrWhiteSpace(SequenceFolder)) SequenceFolder = LastFolder;
        if (string.IsNullOrWhiteSpace(FileNameTemplate)) FileNameTemplate = "screenshot_{0:yyyyMMdd_HHmmss}";
        SequenceDigits = Math.Clamp(SequenceDigits, 1, 6);
    }
}
