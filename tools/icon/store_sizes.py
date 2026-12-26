"""Scales the AirSend icon to the sizes the Microsoft Store package needs. It never redraws it.

python tools/icon/store_sizes.py [original image, square and with a transparent background]

Without an argument it uses the 32 px icon of the app, so the large sizes look soft.
Pass the original artwork (512 px or more) to get sharp ones.
"""

import pathlib
import sys

from PIL import Image

ASSETS = pathlib.Path(__file__).resolve().parents[2] / "native" / "Assets"
STORE = ASSETS / "Store"
# Name: canvas width, canvas height and icon size, at 100 %.
TILES = {
    "StoreLogo": (50, 50, 50),
    "Square44x44Logo": (44, 44, 44),
    "SmallTile": (71, 71, 48),
    "Square150x150Logo": (150, 150, 88),
    "Wide310x150Logo": (310, 150, 88),
    "LargeTile": (310, 310, 150),
    "SplashScreen": (620, 300, 150),
}


def main() -> None:
    source = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ASSETS / "AirSend-title.png"
    # Premultiplied alpha keeps the soft edges free of a dark halo.
    icon = Image.open(source).convert("RGBA").convert("RGBa")

    def save(name: str, width: int, height: int, size: int) -> None:
        canvas = Image.new("RGBA", (width, height))
        scaled = icon.resize((size, size), Image.Resampling.LANCZOS).convert("RGBA")
        canvas.paste(scaled, ((width - size) // 2, (height - size) // 2))
        canvas.save(STORE / f"{name}.png", optimize=True)

    STORE.mkdir(exist_ok=True)
    for name, sizes in TILES.items():
        for scale in (100, 200):
            save(f"{name}.scale-{scale}", *(size * scale // 100 for size in sizes))
    for size in (16, 24, 32, 48, 256):
        for form in ("", "_altform-unplated", "_altform-lightunplated"):
            save(f"Square44x44Logo.targetsize-{size}{form}", size, size, size)


main()
