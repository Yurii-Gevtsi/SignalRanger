"""Prepare registered bridge corrections from the existing body and face artwork."""

from pathlib import Path

import numpy as np
from PIL import Image
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import binary_erosion, distance_transform_edt, map_coordinates

from bake_combat_faces import BODIES, PROJECT, SIZE, mask_for, red_optics, write_import_settings


DESTINATION = PROJECT / "Assets/_Game/Content/Resources/UI/Generated/MainMenu"
Y, X = np.indices((SIZE, SIZE))


def sample(rgb, x, y):
    return np.stack([map_coordinates(c, (y, x), order=1, mode="nearest")
                     for c in rgb.transpose(2, 0, 1)], axis=-1)


def patch(rest, rgb, opacity):
    # At an antialiased edge the overlay must composite back to the sampled
    # color, without leaving any hidden ink in transparent texels.
    opacity = np.rint(np.clip(opacity, 0, 1) * 255)
    alpha = np.maximum(opacity[..., None], 1) / 255
    color = np.clip(np.rint(rest + (rgb - rest) / alpha), 0, 255)
    output = np.dstack((color, opacity)).astype(np.uint8)
    output[opacity == 0] = 0
    return Image.fromarray(output)


def tile(atlas, index):
    x, y = (index % 4) * SIZE, (index // 4) * SIZE
    return atlas.crop((x, y, x + SIZE, y + SIZE))


def place(atlas, index, tile_image):
    atlas.paste(tile_image, ((index % 4) * SIZE, (index // 4) * SIZE))


def raccoon_gaze(atlas, body, rest):
    # Scroll the original iris under the fixed lid and leave the helmet lens,
    # the sclera's outside edge, and the rest of the head on the base painting.
    area = mask_for("raccoon", "gaze")
    depth = np.clip(distance_transform_edt(area > 0) / 6, 0, 1)
    for index, travel in ((17, -2.4), (18, -4.8), (19, -7.0),
                          (21, 1.9), (22, 3.8), (23, 5.8)):
        color = sample(rest, X - travel * depth, Y)
        place(atlas, index, patch(rest, color, area))


def robot_brows(atlas, body, rest):
    # Lower the original metalwork as a single drawing. Position the fasteners
    # with their plates and pin the bottom edges of the eyes and the visor.
    points = [
        (65,79,65,81),(78,68,78,69),(103,55,103,59),(105,77,105,83),
        (153,70,153,81),(177,78,177,92),(181,106,181,118),(139,102,139,111),
        (104,95,104,100),(72,94,72,95),(187,78,187,90),(219,62,219,65),
        (230,74,230,75),(220,94,220,97),(186,108,186,119),
        (112,104,112,108),(132,111,132,118),(155,117,155,125),
        (149,132,149,132),(172,114,172,124),(193,115,193,123),
        (207,125,207,125),(218,106,218,108),(151,141,151,141),
        (98,145,98,145),(190,143,190,143),(237,130,237,130)
    ]
    perimeter = [(0,0),(128,0),(255,0),(255,128),(255,255),(128,255),(0,255),(0,128)]
    pins = np.asarray(points + [(x,y,x,y) for x,y in perimeter], dtype=float)
    alpha = mask_for("robot", "acting_eyes", "brows")
    alpha = alpha * binary_erosion(np.asarray(body)[:,:,3] > 245, iterations=2)
    alpha *= np.clip(distance_transform_edt(alpha > 0) / 2.25, 0, 1)
    for index, strength, light in ((5, 1 / 3, .30), (6, 2 / 3, .68), (7, 1, 1)):
        destination = (1 - strength) * pins[:, :2] + strength * pins[:, 2:]
        coords = LinearNDInterpolator(destination, pins[:, :2])(X, Y)
        eye = patch(rest, sample(rest, coords[:,:,0], coords[:,:,1]), alpha)
        red_optics("robot", body, eye, light)
        pixels = np.array(eye)
        pixels[pixels[:,:,3] == 0] = 0
        place(atlas, index, Image.fromarray(pixels))


if __name__ == "__main__":
    for name, correct in (("raccoon", raccoon_gaze), ("robot", robot_brows)):
        with Image.open(BODIES / name / "body.png") as original:
            body = original.convert("RGBA").resize((SIZE, SIZE), Image.Resampling.LANCZOS)
        with Image.open(BODIES / name / "combat_faces.png") as original:
            atlas = original.copy()
        correct(atlas, body, np.asarray(body.convert("RGB"), dtype=float))
        dest = DESTINATION / f"{name}_bridge_faces.png"
        atlas.save(dest)
        write_import_settings(dest, name + "/bridge_face_cleanup")
