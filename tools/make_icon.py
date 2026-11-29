"""Generates the AirPlayWin logo/icon (original mark inspired by "screen + triangle" casting icons).

Output:
  src/AirPlayWin/Assets/app.ico   multi-size Windows icon (16..256 px)
  src/AirPlayWin/Assets/logo.png  512 px PNG (README, web)
  src/AirPlayWin/FileShare/icon-180.png, icon-512.png  full-bleed home-screen icons for the iPhone web app

Geometry is defined on a 100x100 grid; the same shapes are used as XAML paths in the app.
Run:  python tools/make_icon.py
"""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "src" / "AirPlayWin" / "Assets"

BG = (12, 12, 12, 255)        # near-black tile
FG = (255, 255, 255, 255)     # white screen frame
RED = (229, 72, 77, 255)      # accent (#E5484D)
TILE_RADIUS = 22


def render(size: int, full_bleed: bool = False) -> Image.Image:
    ss = 8 if size <= 64 else 4                     # supersampling for clean edges
    s = size * ss
    k = s / 100.0
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    if full_bleed:   # iOS applies its own rounded mask: opaque square, mark slightly smaller
        d.rectangle([0, 0, s - 1, s - 1], fill=BG)
        mark = render(int(size * 0.82)).resize((int(s * 0.82), int(s * 0.82)), Image.LANCZOS)
        img.alpha_composite(mark, (int(s * 0.09), int(s * 0.09)))
        return img.resize((size, size), Image.LANCZOS).convert("RGB")
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=TILE_RADIUS * k, fill=BG)

    # screen frame: thicker strokes at tiny sizes so it survives 16/24 px
    stroke = (9 if size <= 24 else 7.5) * k
    d.rounded_rectangle([19 * k, 22 * k, 81 * k, 67 * k], radius=8 * k, outline=FG, width=round(stroke))

    # open the bottom edge where the triangle enters
    d.rectangle([35 * k, 58 * k, 65 * k, 72 * k], fill=BG)

    # triangle (accent)
    d.polygon([(50 * k, 50 * k), (67.5 * k, 79 * k), (32.5 * k, 79 * k)], fill=RED)

    return img.resize((size, size), Image.LANCZOS)


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = [render(sz) for sz in sizes]
    frames[-1].save(OUT / "app.ico", sizes=[(sz, sz) for sz in sizes], append_images=frames[:-1])
    render(512).save(OUT / "logo.png")
    share = ROOT / "src" / "AirPlayWin" / "FileShare"
    render(180, full_bleed=True).save(share / "icon-180.png")
    render(512, full_bleed=True).save(share / "icon-512.png")
    print("written:", OUT / "app.ico", OUT / "logo.png")


if __name__ == "__main__":
    main()
