"""Builds skill-card UI art: five rarity frames (compact and expanded) and the 100 card illustrations.

Inputs:
  art_source/ui/skill_cards/frames_expanded_sheet.png  approved tall frames, five in a row
  (compact frames are the same tall frames shortened by 30% of their height, as requested for the
   catalogue; frames_compact_sheet.png is the earlier wider concept, kept for reference only)
  output/imagegen/portal_skills_raccoon/sheet-NNN.png  approved illustrations, five framed cards per sheet
Outputs (Assets/_Game/Content/Resources/PortalSkills/):
  Frames/{compact,expanded}_{0..4}.png       frame border with transparent outside and opening
  Frames/{compact,expanded}_opening_{0..4}.png  opening shape, used as a UI mask
  Frames/{compact,expanded}_glow_{0..4}.png     soft white halo around the card, tinted at runtime for selection
  Frames/layout.json                          frame sizes and opening boxes for the runtime card layout
  001.png .. 100.png                          illustration cropped to the compact opening proportions
"""
import json
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "art_source/ui/skill_cards"
ILLUSTRATIONS = ROOT / "output/imagegen/portal_skills_raccoon"
OUT = ROOT / "Assets/_Game/Content/Resources/PortalSkills"
COMPACT_ASPECT = None  # measured from the compact opening


def runs(flags, min_len):
    out, start = [], None
    for i, v in enumerate(list(flags) + [False]):
        if v and start is None:
            start = i
        elif not v and start is not None:
            if i - start >= min_len:
                out.append((start, i))
            start = None
    return out


def cut_frames(sheet, rows_limit=None):
    rgb = np.asarray(Image.open(sheet).convert("RGB")).astype(np.int32)
    bg = np.median(np.concatenate([rgb[:4].reshape(-1, 3), rgb[-4:].reshape(-1, 3)]), axis=0)
    diff = np.abs(rgb - bg).sum(2)
    body = diff > 60
    if rows_limit:
        body[rows_limit:] = False
    frames = []
    for x0, x1 in runs(body.any(0), 50):
        ys = np.where(body[:, x0:x1].any(1))[0]
        pad = 14
        box = (max(0, x0 - pad), max(0, ys.min() - pad), min(rgb.shape[1], x1 + pad), min(rgb.shape[0], ys.max() + pad + 1))
        frames.append(box)
    return rgb, bg, frames


def frame_layers(rgb, bg, box):
    x0, y0, x1, y1 = box
    crop = rgb[y0:y1, x0:x1]
    diff = np.abs(crop - bg).sum(2).astype(np.float32)
    calm = diff < 34
    labels, _ = ndimage.label(calm)
    h, w = calm.shape
    outside_ids = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))) - {0}
    centre = labels[h // 2, w // 2]
    outside = np.isin(labels, list(outside_ids))
    opening = labels == centre
    opening = ndimage.binary_fill_holes(opening)
    # Glow near the border stays as soft alpha; flat background becomes transparent.
    alpha = np.clip((diff - 12.0) / 90.0, 0.0, 1.0)
    border = ~(outside | opening)
    border = ndimage.binary_opening(border, iterations=1) | (border & (diff > 120))
    alpha = np.where(border, 1.0, alpha)
    safe = np.maximum(alpha, 1e-3)[..., None]
    colour = np.clip(bg + (crop - bg) / safe, 0, 255)
    rgba = np.dstack([colour, alpha * 255]).astype(np.uint8)
    # The opening slides a little under the border so no background seam shows.
    grown = ndimage.binary_dilation(opening, iterations=4) & ~outside
    mask = np.zeros((h, w, 4), np.uint8)
    mask[..., :3] = 255
    mask[..., 3] = np.where(grown, 255, 0)
    ys, xs = np.where(opening)
    return Image.fromarray(rgba, "RGBA"), Image.fromarray(mask, "RGBA"), (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)


COMPACT_CUT = .30  # share of the tall frame height removed for the compact card


def shorten(image, cut_from, cut_to):
    w, h = image.size
    top = image.crop((0, 0, w, cut_from))
    bottom = image.crop((0, cut_to, w, h))
    out = Image.new("RGBA", (w, h - (cut_to - cut_from)), (0, 0, 0, 0))
    out.paste(top, (0, 0))
    out.paste(bottom, (0, cut_from))
    return out


def opening_box(mask):
    alpha = np.asarray(mask)[..., 3] > 0
    ys, xs = np.where(alpha)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def build_frames():
    (OUT / "Frames").mkdir(parents=True, exist_ok=True)
    openings = {}
    rgb, bg, boxes = cut_frames(SRC / "frames_expanded_sheet.png")
    assert len(boxes) == 5, boxes
    for tier, box in enumerate(boxes):
        frame, mask, _ = frame_layers(rgb, bg, box)
        frame.save(OUT / "Frames" / f"expanded_{tier}.png")
        mask.save(OUT / "Frames" / f"expanded_opening_{tier}.png")
        save_glow(frame, mask, OUT / "Frames" / f"expanded_glow_{tier}.png")
        openings[("expanded", tier)] = (frame.size, opening_box(mask))
        # Remove a band from the plain middle of the side rails, so ornaments at both ends survive.
        h = frame.size[1]
        band = round(h * COMPACT_CUT)
        cut_from = round(h * .5 - band / 2)
        compact = shorten(frame, cut_from, cut_from + band)
        compact_mask = shorten(mask, cut_from, cut_from + band)
        compact.save(OUT / "Frames" / f"compact_{tier}.png")
        compact_mask.save(OUT / "Frames" / f"compact_opening_{tier}.png")
        save_glow(compact, compact_mask, OUT / "Frames" / f"compact_glow_{tier}.png")
        openings[("compact", tier)] = (compact.size, opening_box(compact_mask))
        print(tier, "expanded", frame.size, openings[("expanded", tier)][1], "compact", compact.size, openings[("compact", tier)][1])
    write_layout(openings)
    return openings


GLOW_PAD = 36


def save_glow(frame, mask, path):
    # White halo: the card silhouette grown and blurred, so the selected card glows in its rarity colour.
    silhouette = (np.asarray(frame)[..., 3] > 0) | (np.asarray(mask)[..., 3] > 0)
    silhouette = ndimage.binary_fill_holes(silhouette)
    w, h = frame.size
    canvas = np.zeros((h + GLOW_PAD * 2, w + GLOW_PAD * 2), dtype=np.float32)
    canvas[GLOW_PAD:GLOW_PAD + h, GLOW_PAD:GLOW_PAD + w] = silhouette
    canvas = ndimage.binary_dilation(canvas > 0, iterations=6).astype(np.float32)
    canvas = ndimage.gaussian_filter(canvas, 12)
    alpha = np.clip(canvas / max(canvas.max(), 1e-6) * 1.15, 0, 1)
    rgba = np.zeros((*alpha.shape, 4), dtype=np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = (alpha * 255).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(path)


def write_layout(openings):
    # Runtime reads frame sizes and opening boxes (top-left origin, exclusive max) from this manifest.
    layout = {}
    for kind in ("compact", "expanded"):
        layout[kind] = []
        for tier in range(5):
            (w, h), (x0, y0, x1, y1) = openings[(kind, tier)]
            layout[kind].append({"size": [int(w), int(h)], "opening": [int(x0), int(y0), int(x1), int(y1)]})
    layout["glowPad"] = GLOW_PAD
    (OUT / "Frames" / "layout.json").write_text(json.dumps(layout), encoding="utf-8")


def card_boxes(sheet):
    rgb = np.asarray(sheet.convert("RGB")).astype(np.int32)
    bg = np.median(rgb[:3].reshape(-1, 3), axis=0)
    body = np.abs(rgb - bg).sum(2) > 70
    boxes = []
    for x0, x1 in runs(body.mean(0) > .25, 120):
        ys = np.where(body[:, x0:x1].mean(1) > .25)[0]
        boxes.append((x0, ys.min(), x1, ys.max() + 1))
    return boxes


def build_illustrations(aspect, size):
    count = 0
    for start in range(1, 101, 5):
        sheet = Image.open(ILLUSTRATIONS / f"sheet-{start:03d}.png").convert("RGB")
        boxes = card_boxes(sheet)
        assert len(boxes) == 5, (start, boxes)
        for offset, (x0, y0, x1, y1) in enumerate(boxes):
            w, h = x1 - x0, y1 - y0
            # Inside the baked silver frame of the approved sheet.
            ix0, ix1 = x0 + w * .060, x1 - w * .060
            iy0, iy1 = y0 + h * .045, y1 - h * .045
            iw = ix1 - ix0
            ih = iw / aspect
            spare = (iy1 - iy0) - ih
            top = iy0 + spare / 3.0  # cut twice as much from the bottom as from the top
            art = sheet.crop((round(ix0), round(top), round(ix1), round(top + ih))).resize(size, Image.LANCZOS)
            art.save(OUT / f"{start + offset:03d}.png")
            count += 1
    print("illustrations", count, size)


if __name__ == "__main__":
    openings = build_frames()
    (_, (ox0, oy0, ox1, oy1)) = openings[("compact", 2)]
    aspect = (ox1 - ox0) / (oy1 - oy0)
    print("compact opening aspect", round(aspect, 3))
    if "--frames-only" not in sys.argv:
        build_illustrations(aspect, (420, round(420 / aspect)))
