"""Builds the inventory background: the shared outfitting hall with its round pedestal moved left.

The equipment screens place worn-gear cards at x = .45 and x = .775, so the pedestal (and the raccoon
standing on it) belongs at their midpoint. The Portal equipment tab keeps the original background.

Input:  Assets/_Game/Content/Resources/UI/Generated/Portal/portal_outfitting_background.png
Output: Assets/_Game/Content/Resources/UI/Generated/Portal/portal_inventory_background.png
"""
from pathlib import Path
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
DIR = ROOT / "Assets/_Game/Content/Resources/UI/Generated/Portal"
SRC = DIR / "portal_outfitting_background.png"
OUT = DIR / "portal_inventory_background.png"

TARGET_X = (.45 + .775) / 2      # normalized centre between the side cards
PEDESTAL = (1280, 650, 172, 64)   # centre x, centre y, radius x, radius y in source pixels (includes floor glow)
FILL_OFFSET = -360                 # replacement floor comes from this far to the left (negative), matching the reflections


def ellipse_mask(size, cx, cy, rx, ry, feather):
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=255)
    return np.asarray(mask.filter(ImageFilter.GaussianBlur(feather)), dtype=np.float32)[..., None] / 255.0


def main():
    src = np.asarray(Image.open(SRC).convert("RGB"), dtype=np.float32)
    h, w, _ = src.shape
    cx, cy, rx, ry = PEDESTAL
    dx = round(TARGET_X * w) - cx

    out = src.copy()
    # 1. Cover the old pedestal with floor from the same rows further right.
    floor = np.roll(src, -FILL_OFFSET, axis=1)
    old = ellipse_mask((w, h), cx, cy, rx + 10, ry + 8, 9)
    out = out * (1 - old) + floor * old
    # 2. Place the pedestal, with its own reflections, at the new centre.
    moved = np.roll(src, dx, axis=1)
    new = ellipse_mask((w, h), cx + dx, cy, rx, ry, 7)
    out = out * (1 - new) + moved * new
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(OUT)
    print("pedestal centre", round((cx + dx) / w, 4), "shift", dx, "->", OUT.name)


if __name__ == "__main__":
    sys.exit(main())
