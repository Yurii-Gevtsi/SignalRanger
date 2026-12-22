from PIL import Image, ImageChops
from itertools import groupby

with Image.open("Captures/pve-fire/fire-gun.gif") as gif:
    before = gif.convert("RGB")
    elapsed = 0
    for i in range(gif.n_frames):
        gif.seek(i)
        if elapsed + gif.info["duration"] > 2200:
            break
        elapsed += gif.info["duration"]
    diff = ImageChops.difference(gif.convert("RGB"), before)
    covered = [any(max(diff.getpixel((x, y))) >= 52 for y in range(113, 183)) for x in range(196, 313)]
    gap = max((len(list(group)) for visible, group in groupby(covered) if not visible), default=0)
    print(f"Jet covered {sum(covered)}/{len(covered)} columns; widest empty gap {gap}px")
    assert sum(covered) >= 114 and gap <= 2
