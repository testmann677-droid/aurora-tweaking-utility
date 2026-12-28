"""Builds the Aurora Tweaking Utility icon set from the design artwork.

The icon is a rounded graphite tile with two diagonal bands, a thin inner rim
and a bold slanted "A". Every colour is neutral grey, so the tile sits cleanly
on dark and light surfaces. The same artwork is drawn in vector form inside the
app and the setup window by src/Shared/AuroraMark.cs.

Run from anywhere with Pillow installed:
    python tools/make_icon.py
"""

from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "assets"

ICO_SIZES = [16, 24, 32, 48, 64, 128, 256]

# Artwork palette (SVG units, 256 x 256).
BADGE = (0x17, 0x17, 0x17, 255)
BAND_TOP = (0x1D, 0x1D, 0x1D, 255)
BAND_BOTTOM = (0x14, 0x14, 0x14, 255)
BAND_LINE = (0x29, 0x29, 0x29, 255)
INNER_RIM = (0x38, 0x38, 0x38, 255)
LETTER = (0xF4, 0xF4, 0xF4, 255)

# The "A" is drawn 8 units lower than its raw coordinates (translate(0 8)).
LETTER_OUTLINE = [
    (112, 35), (144, 35), (207, 194), (160, 194),
    (145, 158), (111, 158), (96, 194), (49, 194),
]
LETTER_COUNTER = [(128, 91), (143, 135), (113, 135)]
LETTER_NOTCH = (108, 145, 148, 158)
LETTER_SHIFT = 8


def _draw_master(size: int = 2048) -> Image.Image:
    """Draws the icon at high resolution, then the caller downsamples it."""
    scale = size / 256.0
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    def p(x: float, y: float) -> tuple[float, float]:
        return (x * scale, y * scale)

    # Badge fill and the two diagonal bands.
    draw.rectangle([0, 0, size, size], fill=BADGE)
    draw.polygon([p(0, 0), p(256, 0), p(256, 82), p(0, 174)], fill=BAND_TOP)
    draw.polygon([p(256, 128), p(256, 256), p(0, 256)], fill=BAND_BOTTOM)

    # Thin line on the band edge.
    draw.line([p(0, 174), p(256, 82)], fill=BAND_LINE, width=max(1, int(round(2 * scale))))

    # Inner rim, inset 7 units with a 2 unit stroke.
    draw.rounded_rectangle(
        [7 * scale, 7 * scale, 249 * scale, 249 * scale],
        radius=51 * scale,
        outline=INNER_RIM,
        width=max(1, int(round(2 * scale))),
    )

    # Bold "A".
    draw.polygon(
        [p(x, y + LETTER_SHIFT) for x, y in LETTER_OUTLINE],
        fill=LETTER,
    )
    draw.polygon(
        [p(x, y + LETTER_SHIFT) for x, y in LETTER_COUNTER],
        fill=BADGE,
    )
    x0, y0, x1, y1 = LETTER_NOTCH
    draw.rectangle(
        [x0 * scale, (y0 + LETTER_SHIFT) * scale, x1 * scale, (y1 + LETTER_SHIFT) * scale],
        fill=LETTER,
    )

    # Rounded tile mask (radius 56) so the corners stay transparent.
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        [0, 0, size - 1, size - 1],
        radius=56 * scale,
        fill=255,
    )
    img.putalpha(mask)
    return img


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    master = _draw_master()

    def at(size: int) -> Image.Image:
        return master.resize((size, size), Image.LANCZOS)

    at(1024).save(ASSETS / "icon-512.png")
    at(256).save(ASSETS / "icon.png")

    frames = [at(s) for s in ICO_SIZES]
    frames[-1].save(
        ASSETS / "aurora.ico",
        format="ICO",
        sizes=[(s, s) for s in ICO_SIZES],
        append_images=frames[:-1],
    )

    print("Icon set written to", ASSETS)


if __name__ == "__main__":
    main()
