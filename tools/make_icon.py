"""アプリのアイコン (src/ContinuousScreenshot/app.ico) を生成する。

使い方: python tools/make_icon.py
トレイアイコン（TrayApplicationContext.CreateTrayIcon）と同じカメラの絵柄。
"""
from pathlib import Path

from PIL import Image, ImageDraw

BLUE = (0, 120, 215, 255)
WHITE = (255, 255, 255, 255)
S = 1024  # 大きく描いてから縮小し、きれいに仕上げる


def draw() -> Image.Image:
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    u = S / 32  # トレイアイコン（32px）と同じ座標系
    d.rounded_rectangle([2 * u, 8 * u, 30 * u, 28 * u], radius=5 * u, fill=BLUE)
    d.rectangle([10 * u, 4 * u, 22 * u, 10 * u], fill=BLUE)
    d.ellipse([9 * u, 11 * u, 23 * u, 25 * u], fill=WHITE)
    d.ellipse([12 * u, 14 * u, 20 * u, 22 * u], fill=BLUE)
    d.ellipse([24 * u, 11 * u, 27 * u, 14 * u], fill=WHITE)
    return img


def main() -> None:
    out = Path(__file__).resolve().parent.parent / "src" / "ContinuousScreenshot" / "app.ico"
    big = draw().resize((256, 256), Image.LANCZOS)
    big.save(out, sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)])
    print(f"wrote {out}")


if __name__ == "__main__":
    main()
