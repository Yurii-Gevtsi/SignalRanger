"""Bake the sector-map selection light from each planet's original PNG alpha."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt


ART = Path(__file__).resolve().parents[2] / "Assets/_Game/Content/Resources/UI/Generated/Campaign"


def bake(path):
    rgba = np.asarray(Image.open(path).convert("RGBA"))
    solid = rgba[:, :, 3] >= 128
    size = max(solid.shape)
    # Match the centered 1.125x glow rect in BuildSectorPlanet.
    padding = [(round(n / 16), round(n / 16)) for n in solid.shape]
    distance = distance_transform_edt(~np.pad(solid, padding)) / size
    rim = np.exp(-0.5 * (distance / 0.008) ** 2)
    bloom = np.exp(-0.5 * (distance / 0.029) ** 2)
    opacity = np.clip((0.46 * rim + 0.54 * bloom - .008) / .992, 0, 1)

    # Choose a single palette per skin so illumination is even on every side.
    luma = rgba[solid, :3].mean(axis=0) @ [0.213, 0.715, 0.072]
    light = np.clip((luma - 80) / 78, 0, 1)
    outer = np.array([22, 197, 255]) * (1 - light) + np.array([0, 146, 179]) * light
    inner = np.array([188, 255, 255]) * (1 - light) + np.array([116, 253, 251]) * light
    rgb = outer + rim[:, :, None] * (inner - outer)
    glow = Image.fromarray(np.dstack((rgb, opacity * 255)).round().astype("uint8"))
    # The planet is drawn over the opaque core; the alpha falloff lives outside it.
    glow = glow.resize((glow.width // 2, glow.height // 2), Image.Resampling.LANCZOS)
    glow.save(path.with_name(path.name.replace("atlas_planet_", "selection_glow_")), optimize=True)


if __name__ == "__main__":
    for planet in sorted(ART.glob("atlas_planet_*.png")):
        bake(planet)
