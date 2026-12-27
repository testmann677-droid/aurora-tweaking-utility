"""Builds the Aurora Tweaking Utility icon set.

Style: a round graphite badge with a light ring and a bold rounded "A",
matching the badge look of the EXM utility icon.

Run from anywhere with Pillow installed:
    python tools/make_icon.py
"""

from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "assets"

GRAPHITE = (0x1A, 0x1A, 0x1E, 255)
RIM = (0x35, 0x35, 0x3F, 255)
LIGHT = (0xF5, 0xF5, 0xF7, 255)
WHITE = (0xFF, 0xFF, 0xFF, 255)

ICO_SIZES = [16, 24, 32, 48, 64, 128, 256]


def _draw(size: int, with_badge: bool) -> Image.Image:
    """Draws at 4x and downsamples so edges stay clean."""
    scale = 4
    w = size * scale
    img = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    cx = cy = w / 2.0

    if with_badge:
        margin = w * 0.035
        draw.ellipse([margin, margin, w - margin, w - margin], fill=GRAPHITE)
        draw.ellipse(
            [margin, margin, w - margin, w - margin],
            outline=RIM,
            width=max(1, int(w * 0.009)),
        )

    # Ring
    ring_r = w * 0.362
    ring_w = max(1, int(w * 0.038))
    draw.ellipse(
        [cx - ring_r, cy - ring_r, cx + ring_r, cy + ring_r],
        outline=LIGHT,
        width=ring_w,
    )

    # Bold rounded A
    ink = LIGHT if with_badge else WHITE
    stroke = w * 0.122
    radius = stroke / 2.0

    top = (cx, cy - w * 0.24)
    left = (cx - w * 0.176, cy + w * 0.232)
    right = (cx + w * 0.176, cy + w * 0.232)
    cross_y = cy + w * 0.082
    # Crossbar sits on the legs; walk the same slope as each leg.
    t = (cross_y - top[1]) / (left[1] - top[1])
    cross_left = (top[0] + (left[0] - top[0]) * t, cross_y)
    cross_right = (top[0] + (right[0] - top[0]) * t, cross_y)

    for a, b in ((left, top), (top, right), (cross_left, cross_right)):
        draw.line([a, b], fill=ink, width=int(stroke))
        for p in (a, b):
            draw.ellipse(
                [p[0] - radius, p[1] - radius, p[0] + radius, p[1] + radius],
                fill=ink,
            )

    return img.resize((size, size), Image.LANCZOS)


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    master = _draw(1024, with_badge=True)

    master.save(ASSETS / "icon-512.png")
    master.resize((512, 512), Image.LANCZOS).save(ASSETS / "icon-512.png")
    master.resize((256, 256), Image.LANCZOS).save(ASSETS / "icon.png")

    frames = [
        master.resize((s, s), Image.LANCZOS) for s in ICO_SIZES
    ]
    frames[-1].save(
        ASSETS / "aurora.ico",
        format="ICO",
        sizes=[(s, s) for s in ICO_SIZES],
        append_images=frames[:-1],
    )

    mark = _draw(512, with_badge=False)
    mark.save(ASSETS / "mark.png")

    print("Icon set written to", ASSETS)


if __name__ == "__main__":
    main()
