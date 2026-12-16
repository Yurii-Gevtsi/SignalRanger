"""Splits the approved six-icon sheet into separate transparent sprites for inventory filters and stats.

Input:  art_source/resources_review/UI/Generated/Portal/portal_inventory_icons.png (helmet, sword, shield,
        glove, boot, heart on a transparent background)
Output: Assets/_Game/Content/Resources/UI/Generated/Portal/Icons/portal_icon_<name>.png, square, trimmed and padded
"""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage

DIR = Path(__file__).resolve().parents[2] / "Assets/_Game/Content/Resources/UI/Generated/Portal"
SOURCE = Path(__file__).resolve().parents[2] / "art_source/resources_review/UI/Generated/Portal/portal_inventory_icons.png"
NAMES = ["helmet", "sword", "shield", "glove", "boot", "heart"]
SIZE = 192


def main():
    sheet = Image.open(SOURCE).convert("RGBA")
    alpha = np.asarray(sheet)[..., 3] > 24
    labels, count = ndimage.label(ndimage.binary_dilation(alpha, iterations=6))
    boxes = sorted((s for s in ndimage.find_objects(labels) if (s[1].stop - s[1].start) > 60), key=lambda s: s[1].start)
    assert len(boxes) == len(NAMES), len(boxes)
    (DIR / "Icons").mkdir(exist_ok=True)
    for name, (ys, xs) in zip(NAMES, boxes):
        icon = sheet.crop((xs.start, ys.start, xs.stop, ys.stop))
        side = max(icon.size)
        pad = round(side * .06)
        square = Image.new("RGBA", (side + pad * 2, side + pad * 2), (0, 0, 0, 0))
        square.paste(icon, ((square.width - icon.width) // 2, (square.height - icon.height) // 2))
        square.resize((SIZE, SIZE), Image.LANCZOS).save(DIR / "Icons" / f"portal_icon_{name}.png")
        print(name, icon.size)


if __name__ == "__main__":
    main()
