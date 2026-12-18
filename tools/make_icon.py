"""アプリのアイコン (src/ContinuousScreenshot/app.ico) を生成する。

使い方: python tools/make_icon.py

デザイン: バイオレットの角丸タイルに、重なった写真フレーム 2 枚（白い写真に黄色の山と太陽）。
- 水色のタスクバーの上で目立つよう、他のアプリで使われていない紫を使う（背景 #DBEEF4 とのコントラスト 7.0:1）。
- 他のアイコンと同じ大きさに見えるよう、タイルは枠いっぱい（余白 1.5%）に描く。
トレイアイコンもこの app.ico から作られる（停止中はアプリ側で灰色に変換する）。
"""
from pathlib import Path

from PIL import Image, ImageDraw

S = 1024  # 大きく描いてから縮小し、きれいに仕上げる
VIOLET_TOP = (0x7B, 0x3F, 0xE4)
VIOLET_BOTTOM = (0x4A, 0x1D, 0xA6)
WHITE = (255, 255, 255, 255)
BACK_FRAME = (255, 255, 255, 190)
YELLOW = (0xFF, 0xB8, 0x1C, 255)

TILE_INSET = 0.015  # タイルの外側の余白（キャンバスに対する割合）
TILE_RADIUS = 0.18  # タイルの角の丸み
PICTURE_SCALE = 1.28  # 写真フレームの拡大率


def tile() -> Image.Image:
    gradient = Image.new("RGBA", (S, S))
    gd = ImageDraw.Draw(gradient)
    for y in range(S):
        t = y / (S - 1)
        color = tuple(int(VIOLET_TOP[i] + (VIOLET_BOTTOM[i] - VIOLET_TOP[i]) * t) for i in range(3))
        gd.line([(0, y), (S, y)], fill=color + (255,))

    mask = Image.new("L", (S, S), 0)
    m = int(S * TILE_INSET)
    ImageDraw.Draw(mask).rounded_rectangle([m, m, S - m, S - m], radius=int(S * TILE_RADIUS), fill=255)

    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    img.paste(gradient, (0, 0), mask)
    return img


def draw() -> Image.Image:
    img = tile()
    d = ImageDraw.Draw(img)
    u = S / 32  # 32 マスの方眼で設計
    k = PICTURE_SCALE
    cx, cy = 14.75, 17.25  # フレーム 2 枚の組の中心（これをタイル中央に置く）

    def p(x: float, y: float) -> tuple[float, float]:
        return (16 + (x - cx) * k) * u, (16 + (y - cy) * k) * u

    def rect(x0: float, y0: float, x1: float, y1: float) -> list[float]:
        return [*p(x0, y0), *p(x1, y1)]

    # 後ろのフレーム（白い枠線）
    d.rounded_rectangle(rect(8.5, 9.5, 23.5, 21.5), radius=u * 1.3 * k, outline=BACK_FRAME, width=int(u * 1.2 * k))
    # 手前の写真
    d.rounded_rectangle(rect(6, 12, 21, 25), radius=u * 1.3 * k, fill=WHITE)
    d.polygon([p(8, 23), p(12.5, 17), p(15, 20), p(16.5, 18.5), p(19, 23)], fill=YELLOW)
    d.ellipse(rect(16, 13.8, 18.6, 16.4), fill=YELLOW)
    return img


def main() -> None:
    out = Path(__file__).resolve().parent.parent / "src" / "ContinuousScreenshot" / "app.ico"
    big = draw().resize((256, 256), Image.LANCZOS)
    big.save(out, sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)])
    print(f"wrote {out}")


if __name__ == "__main__":
    main()
