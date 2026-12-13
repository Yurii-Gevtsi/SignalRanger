"""Encode a sequence of real Unity frames and check the resulting GIF."""

import argparse
from pathlib import Path
from PIL import Image, ImageChops, ImageStat


def encode(source, target, fps):
    paths = sorted(p for p in source.iterdir() if p.suffix.lower() in {".jpg", ".png"}
                   and p.stem.isdigit())
    if len(paths) < 3:
        raise ValueError(f"{source}: expected a captured action, found {len(paths)} frames")
    numbers = [int(p.stem) for p in paths]
    if numbers != list(range(numbers[0], numbers[0] + len(numbers))):
        raise ValueError(f"{source}: nonconsecutive frame numbers")
    # Leave a beat on the settled result. Long fuses need their whole wait before impact.
    # Only shorten the tail when the source screen has stopped changing byte for byte.
    captured = len(paths)
    final_image = paths[-1].read_bytes()
    first_static = captured - 1
    while first_static > 0 and paths[first_static - 1].read_bytes() == final_image:
        first_static -= 1
    paths = paths[:max(3, first_static + fps)]
    # One palette per shot keeps static terrain, labels and small projectiles stable.
    samples = min(42, len(paths))
    palette_sheet = Image.new("RGB", (256, 144 * samples))
    for i in range(samples):
        with Image.open(paths[round(i * (len(paths) - 1) / (samples - 1))]) as frame:
            palette_sheet.paste(frame.convert("RGB").resize((256, 144)), (0, i * 144))
    palette = palette_sheet.quantize(colors=256, method=Image.Quantize.MEDIANCUT)
    frames = []
    for path in paths:
        with Image.open(path) as frame:
            frames.append(frame.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE))
    # GIF timestamps have 10 ms resolution. Round endpoints to avoid cumulative drift.
    times = [round(i * 100 / fps) * 10 for i in range(len(frames) + 1)]
    durations = [b - a for a, b in zip(times, times[1:])]
    target.parent.mkdir(parents=True, exist_ok=True)
    temp = target.with_suffix(".part")
    try:
        frames[0].save(temp, format="GIF", save_all=True, append_images=frames[1:],
                       duration=durations, loop=0, optimize=False, disposal=1)
        with Image.open(temp) as clip:
            if clip.n_frames < 3:
                raise ValueError(f"{source}: encoded clip is static")
            elapsed = 0
            for i in range(clip.n_frames):
                clip.seek(i)
                elapsed += clip.info["duration"]
            if elapsed != times[-1]:
                raise ValueError(f"{source}: GIF duration changed during encoding")
            # Pillow can combine identical neighbours. Check decoded presentation by time.
            clip.seek(0)
            ix, end = 0, clip.info["duration"]
            for sample in range(samples):
                n = round(sample * (len(paths) - 1) / (samples - 1))
                while end <= times[n] and ix + 1 < clip.n_frames:
                    ix += 1
                    clip.seek(ix)
                    end += clip.info["duration"]
                with Image.open(paths[n]) as original:
                    delta = ImageChops.difference(clip.convert("RGB"), original.convert("RGB"))
                    if max(ImageStat.Stat(delta).mean) > 11:
                        raise ValueError(f"{source}: decoded GIF differs from source frame {n}")
        temp.replace(target)
    finally:
        temp.unlink(missing_ok=True)
    print(f"{target.name}: {len(paths)}/{captured} Unity frames, {times[-1]} ms")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("target", type=Path)
    parser.add_argument("--fps", type=int, required=True, choices=range(1, 51), metavar="1-50")
    args = parser.parse_args()
    encode(args.source, args.target, args.fps)
