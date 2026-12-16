"""Build a repeating track cycle from the approved Tracker concept."""

from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "art_source/characters/hunter/concepts/parallax_v2/parallax_tracker.png"
ROUND_ART = SOURCE.parent.parent / "rounded_v1"
RESOURCES = ROOT / "Assets/_Game/Content/Resources"
SOURCE_ART = ROOT / "art_source/resources_review"
OUTPUT = SOURCE_ART / "Visuals/Characters/Hunter"
PORTRAIT = SOURCE_ART / "UI/Generated/Bosses/hunter_tracker.png"
FRAME_COUNT = 8

# Each row defines a plate seam on a visible tread face as
# (left x, left y, right x, right y) on the original Tracker canvas.
# The hubs, metal track rims and body are outside the two moving bands.
TRACKS = (
    ((484, 983, 606, 971), (513, 1030, 639, 1015),
     (526, 1079, 654, 1064), (519, 1126, 656, 1111),
     (500, 1166, 627, 1151)),
    ((919, 965, 1025, 948), (946, 1013, 1064, 997),
     (950, 1063, 1085, 1043), (940, 1111, 1080, 1094),
     (913, 1148, 1053, 1135)),
)


def interpolate(samples, row, col):
    left_x, left_y, right_x, right_y = (
        np.interp(row, np.arange(len(samples)), values) for values in zip(*samples)
    )
    return left_x + (right_x - left_x) * col, left_y + (right_y - left_y) * col


def animate_track(pixels, target, seams, phase):
    """Advect tread paint through its perspective on the exposed belt."""
    min_x = min(min(row[0], row[2]) for row in seams)
    max_x = max(max(row[0], row[2]) for row in seams)
    min_y = min(min(row[1], row[3]) for row in seams)
    max_y = max(max(row[1], row[3]) for row in seams)
    y, x = np.mgrid[min_y:max_y, min_x:max_x]
    length = len(seams) - 1
    row = np.zeros(x.shape, dtype=float)
    col = np.full(x.shape, 0.5)
    for _ in range(4):
        lines = [left_y + (right_y - left_y) * col for _, left_y, _, right_y in seams]
        row.fill(-1)
        for n in range(length):
            low, high = lines[n:n + 2]
            in_row = (y >= low) & (y < high)
            row[in_row] = n + ((y - low) / (high - low))[in_row]
        left_x, _ = interpolate(seams, row, 0)
        right_x, _ = interpolate(seams, row, 1)
        col = (x - left_x) / (right_x - left_x)

    # Fade at the obscured edges. A recirculating phase brings a plate from
    # the opposite end of the strip back into view.
    weight = (np.clip(np.minimum(col, 1 - col) * 14, 0, 1)
              * np.clip(np.minimum(row, length - row) * 4, 0, 1))
    sx, sy = interpolate(seams, (row + phase) % length, col.clip(0, 1))
    rgb = pixels[sy.round().astype(int), sx.round().astype(int), :3].astype(float)
    # Preserve each row's overall illumination around the curve.
    original = pixels[min_y:max_y, min_x:max_x, :3].astype(float)
    local_mean = (original.mean(axis=1) - rgb.mean(axis=1))[:, None, :]
    blended = original + (rgb + local_mean * 0.45 - original) * weight[:, :, None]
    target[min_y:max_y, min_x:max_x, :3] = np.clip(blended, 0, 255).astype(np.uint8)


def write_meta(target, template):
    meta = Path(str(target) + ".meta")
    if meta.exists():
        return
    lines = template.read_text(encoding="utf-8").splitlines()
    guid = uuid5(NAMESPACE_URL, target.relative_to(ROOT).as_posix()).hex
    lines[1] = "guid: " + guid
    meta.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main():
    source = Image.open(SOURCE).convert("RGBA")
    pixels = np.asarray(source)
    assert source.size == (1291, 1218) and source.getchannel("A").getextrema() == (0, 255)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    PORTRAIT.parent.mkdir(parents=True, exist_ok=True)
    template = ROOT / "Assets/_Game/Art/Characters/Droid04/locomotion_01.png.meta"
    cut = (134, 0, 1254, 1216)
    runtime_size = (420, 456)
    hull = Image.open(ROUND_ART / "hunter_master.png").convert("RGBA")
    blend = Image.open(ROUND_ART / "hull_blend.png").convert("L")
    assert hull.size == blend.size == runtime_size
    frames = []
    for index in range(FRAME_COUNT):
        frame_pixels = pixels.copy()
        if index:
            # One complete revolution over four repeating plate intervals.
            for seams in TRACKS:
                animate_track(pixels, frame_pixels, seams, 4 * index / FRAME_COUNT)
        assert np.array_equal(frame_pixels[:945], pixels[:945])
        frame = Image.fromarray(frame_pixels).crop(cut).resize(runtime_size, Image.Resampling.LANCZOS)
        composed = np.array(Image.composite(hull, frame, blend))
        composed[composed[:, :, 3] <= 2] = 0
        frame = Image.fromarray(composed)
        path = OUTPUT / f"hunter_track_{index:02}.png"
        frame.save(path)
        write_meta(path, template)
        if index == 0:
            frame.resize((560, 608), Image.Resampling.LANCZOS).save(PORTRAIT)
        preview = Image.new("RGB", runtime_size, "#263749")
        preview.paste(frame, mask=frame.getchannel("A"))
        frames.append(preview)

    write_meta(PORTRAIT, PORTRAIT.with_name("boss_platform.png.meta"))
    preview_path = ROUND_ART / "hunter_track_cycle.gif"
    frames[0].save(preview_path, save_all=True, append_images=frames[1:], duration=70, loop=0)


if __name__ == "__main__":
    main()
