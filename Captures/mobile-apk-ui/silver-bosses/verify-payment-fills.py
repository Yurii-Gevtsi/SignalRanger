from pathlib import Path
from statistics import mean
import sys

from PIL import Image


path = Path(sys.argv[1])
with Image.open(path) as frame:
    assert frame.size == (1560, 720), frame.size
    frame = frame.convert("RGB")
    for name, (x, y) in (("gold", (1121, 548)), ("blue", (1406, 550))):
        pixels = [frame.getpixel((x + dx, y + dy)) for dx in range(-3, 4) for dy in range(-3, 4)]
        rgb = tuple(mean(channels) for channels in zip(*pixels))
        red, green, blue = rgb
        saturation = (max(rgb) - min(rgb)) / max(rgb)
        print(f"{name}: RGB {rgb}, saturation {saturation:.02f}")
        if saturation < 0.24:
            sys.exit(f"{name}: payment face is below the 0.24 saturation target")
        expected_order = red > green > blue if name == "gold" else blue > green > red
        if not expected_order:
            sys.exit(f"{name}: payment face is rendered with an unexpected hue")
