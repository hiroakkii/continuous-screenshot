using System.Drawing.Imaging;

namespace ContinuousScreenshot;

internal static class ScreenCapture
{
    /// <summary>
    /// すべてのモニターをまとめた仮想スクリーン全体を撮影する。
    /// アプリは Per-Monitor DPI 対応なので、座標・サイズは実ピクセルになる。
    /// </summary>
    public static Bitmap CaptureVirtualScreen(out Rectangle bounds)
    {
        bounds = SystemInformation.VirtualScreen;
        var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bitmap);
        g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
        return bitmap;
    }

    /// <summary>撮影画像から指定範囲を切り出す（範囲は画像の座標系）。</summary>
    public static Bitmap Crop(Bitmap source, Rectangle region)
    {
        region.Intersect(new Rectangle(Point.Empty, source.Size));
        if (region.Width < 1 || region.Height < 1)
            throw new ArgumentException("切り出す範囲が空です。", nameof(region));
        return source.Clone(region, source.PixelFormat);
    }
}
