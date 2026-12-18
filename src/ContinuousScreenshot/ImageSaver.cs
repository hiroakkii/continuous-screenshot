using System.Drawing.Imaging;
using System.Text.RegularExpressions;

namespace ContinuousScreenshot;

internal static class ImageSaver
{
    private static readonly string[] ReservedNames =
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Extension(ImageFileFormat format) => format == ImageFileFormat.Jpeg ? ".jpg" : ".png";

    public static void Save(Bitmap image, string path, ImageFileFormat format)
    {
        if (format == ImageFileFormat.Jpeg)
        {
            var encoder = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, 92L);
            image.Save(path, encoder, parameters);
        }
        else
        {
            image.Save(path, ImageFormat.Png);
        }
    }

    /// <summary>入力されたファイル名を整え、使えない名前ならエラーメッセージを返す。</summary>
    public static string? ValidateFileName(string input, out string cleaned)
    {
        cleaned = input.Trim();

        // 拡張子まで入力された場合は取り除く（形式はコンボボックスで決める）
        cleaned = Regex.Replace(cleaned, @"\.(png|jpe?g)$", "", RegexOptions.IgnoreCase);
        cleaned = cleaned.TrimEnd('.', ' ');

        if (cleaned.Length == 0)
            return "ファイル名を入力してください。";

        if (cleaned.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return "ファイル名に次の文字は使えません:\n\\ / : * ? \" < > |";

        if (ReservedNames.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
            return $"「{cleaned}」は Windows で予約されているため使えません。";

        return null;
    }

    /// <summary>
    /// 連番モードの次の保存先を求める。フォルダ内の「接頭辞 + 数字」のファイルを調べ、
    /// 最大の番号 + 1 を使う（アプリを再起動しても番号が続き、上書きもしない）。
    /// </summary>
    public static string NextSequentialPath(string folder, string prefix, int digits, ImageFileFormat format)
    {
        var pattern = new Regex("^" + Regex.Escape(prefix) + @"(\d+)\.(png|jpe?g)$", RegexOptions.IgnoreCase);
        long max = 0;
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                var match = pattern.Match(Path.GetFileName(file));
                if (match.Success && long.TryParse(match.Groups[1].Value, out var n) && n > max)
                    max = n;
            }
        }

        var number = (max + 1).ToString().PadLeft(digits, '0');
        return Path.Combine(folder, prefix + number + Extension(format));
    }
}
