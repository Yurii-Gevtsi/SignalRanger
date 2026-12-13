"""Bake one tintable, looping strip. Coordinates are in source pixels, top down."""

from pathlib import Path

import numpy as np
from PIL import Image


OUTPUT = (Path(__file__).resolve().parents[2] / "Assets/_Game/Content/Resources"
          / "Visuals/Arenas/KillZones/tidal_water.png")
X = np.arange(640)[None, :] + 0.5
Y = np.arange(80)[:, None] + 0.5
TAU = 2 * np.pi


def frame(t):
    x = X / 320
    back = 19 + 3.2*np.sin(TAU*(2*x-t+.12)) + 1.25*np.sin(TAU*(4*x-2*t+.02))
    mid = 24 + 3.8*np.sin(TAU*(3*x+t+.21)) + 1.35*np.sin(TAU*(6*x+2*t+.44))
    front = 28 + 3.3*np.sin(TAU*(2*x-2*t-.18)) + 1.35*np.sin(TAU*(4*x-4*t+.13))
    rgba = np.zeros((80, 640, 4))

    def paint(rgb, opacity):
        alpha = opacity[..., None]
        rgba[..., :3] = np.asarray(rgb)*alpha + rgba[..., :3]*(1-alpha)
        rgba[..., 3:] = alpha + rgba[..., 3:]*(1-alpha)

    paint((159, 228, 249), .27*np.exp(-(np.maximum(back-Y, 0)/7)**2))
    for crest, brightness, opacity in [(back, 216, .54), (mid, 206, .65), (front, 186, .82)]:
        depth = Y - crest
        fade = np.exp(-np.maximum(depth, 0)[..., None]/19)
        deep = np.array([50, 119, 143])
        paint(deep + (np.array([brightness-40, brightness, brightness+14])-deep)*fade,
              opacity*np.clip(depth+.5, 0, 1))
    for crest, opacity, width in [(back, .64, 1.45), (mid, .89, 1.65), (front, .95, 1.85)]:
        paint((235, 252, 255), opacity*np.exp(-((Y-crest)/width)**2))

    # A broken foam fleck rides the front crest; a single bubble surfaces elsewhere.
    foam_x = 170 + 22*np.sin(TAU*t)
    flecks = np.exp(-((X-foam_x)/9)**2) + .6*np.exp(-((X-foam_x-17)/3)**2)
    paint((250, 255, 255), .83*flecks*np.sin(np.pi*t)**2*np.exp(-((Y-front-2)/1.6)**2))
    phase = (t+.38) % 1
    bubble_x = 475 + 5*np.sin(TAU*phase)
    if phase < .72:
        rise = phase/.72
        radius = 2.7 + 1.4*rise
        bubble_y = 49 - 20*rise
        ring = np.hypot(X-bubble_x, Y-bubble_y)
        paint((225, 251, 255), .84*np.sin(np.pi*rise)**.6*np.exp(-((ring-radius)/1.25)**2))
    else:
        pop = (phase-.72)/.28
        for direction in [-1, 1]:
            dx = (X-bubble_x-direction*(3+8*pop))/2.3
            dy = (Y-29+7*np.sin(np.pi*pop))/1.9
            paint((246, 254, 255), .9*np.sin(np.pi*pop)*np.exp(-dx**2-dy**2))

    rgba[..., :3] /= np.maximum(rgba[..., 3:], 1e-9)
    rgba[..., 3] *= 255
    image = Image.fromarray(np.clip(rgba, 0, 255).round().astype("uint8"))
    image = image.resize((256, 32), Image.Resampling.LANCZOS)
    # Guard bilinear sampling between atlas rows. The bottom guard is below the camera.
    image.paste((0, 0, 0, 0), (0, 0, 256, 1))
    image.paste((0, 0, 0, 0), (0, 31, 256, 32))
    return image


if __name__ == "__main__":
    atlas = Image.new("RGBA", (1536, 128))
    for index in range(24):
        atlas.paste(frame(index/24), (index%6 * 256, index//6 * 32))
    atlas.save(OUTPUT, optimize=True)
