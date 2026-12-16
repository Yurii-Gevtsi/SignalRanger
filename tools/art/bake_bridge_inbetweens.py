"""Bake the bridge's transparent turnaround and facial strips from their painted keys."""
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates, distance_transform_edt
from skimage.registration import optical_flow_tvl1
from skimage.transform import resize


ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/_Game/Content/Resources/UI/Generated/MainMenu"
SOURCE_ART = ROOT / "art_source/resources_review/UI/Generated/MainMenu"
SOURCE_ATLASES = {"robot_turn_poses", "captain_turn_poses", "dragon_turn_poses",
                  "captain_blink_poses", "alien_blink_poses", "golem_mouth_poses"}


def premultiplied(image):
    rgba = np.asarray(image.convert("RGBA"), dtype=np.float32) / 255
    rgba[:, :, :3] *= rgba[:, :, 3:]
    return rgba


def flow(source, target):
    # Registration uses both the painted detail and the transparent silhouette.
    def guide(image):
        return image[:, :, :3] @ [0.22, 0.53, 0.10] + 0.15 * image[:, :, 3]

    h, w = source.shape[:2]
    size = (min(172, h), round(w * min(172, h) / h))
    a, b = (resize(guide(im), size, anti_aliasing=True).astype(np.float32) for im in (source, target))
    field = optical_flow_tvl1(a, b, attachment=35, num_warp=8, num_iter=12, prefilter=True)
    return np.stack([resize(v, (h, w), order=1) * ratio
                     for v, ratio in zip(field, (h / size[0], w / size[1]))])


def sample(source, target, forward, backward, fraction):
    grid = np.indices(source.shape[:2], dtype=np.float32)
    def warp(image, vector, distance):
        # Invert the forward deformation at the interpolated pixel rather than
        # sampling a displacement at the old, moving edge.
        coords = grid.copy()
        for _ in range(3):
            coords = grid - distance * np.stack([map_coordinates(v, coords, order=1, mode="nearest") for v in vector])
        return np.stack([map_coordinates(v, coords, order=1) for v in image.transpose(2, 0, 1)], axis=2)

    rgba = warp(source, forward, fraction) * (1 - fraction) + warp(target, backward, 1 - fraction) * fraction
    rgba[:, :, :3] /= np.maximum(rgba[:, :, 3:], 1 / 255)
    rgba[rgba[:, :, 3] < 1 / 255] = 0
    return Image.fromarray(np.rint(np.clip(rgba, 0, 1) * 255).astype(np.uint8))


# An orthographic-style turn of a painted shell. Longitude is reparameterized
# on a bounded interval. The map is strictly monotone, fixes both contour
# extremes, and can neither duplicate nor discard a painted surface marking.
# (source view, neutral longitude offset, final longitude offset)
TURN_SURFACES = {"captain_turn": (0, 0, -.52), "robot_turn": (2, .43, -.46),
                 "golem_turn": (0, 0, .70), "dragon_turn": (0, 0, .68)}


def shell_projection(front, back, degrees, preserve_horns):
    """Build a fixed painted surface from its visible and hidden hemispheres."""
    reference = np.asarray(front, dtype=np.float32) / 255
    reverse = np.asarray(back.resize(front.size, Image.Resampling.LANCZOS), dtype=np.float32) / 255
    rows, columns = np.indices(reference.shape[:2], dtype=np.float32)

    def bounds(view):
        solid = view[:, :, 3] > .8
        left = solid.argmax(axis=1)[:, None]
        right = (view.shape[1] - 1 - solid[:, ::-1].argmax(axis=1))[:, None]
        return (left + right) * .5, np.maximum((right - left) * .5, 1)

    center, radius = bounds(reference)
    reverse_center, reverse_radius = bounds(reverse)
    angle = np.deg2rad(degrees)
    camera_longitude = np.arcsin(np.clip((columns - center) / radius, -1, 1))
    ink = distance_transform_edt(reference[:, :, 3] > .45)
    interior = np.clip((ink - 2) / 3, 0, 1)
    if preserve_horns:
        interior *= np.clip((rows / front.height - .15) / .14, 0, 1)
    interior = interior[:, :, None]

    def sample_view(view, mid, span, longitude):
        # Outline ink belongs to the silhouette. Sampling it onto the shell
        # would leave a dark vertical seam when that edge rotates into view.
        px = mid + np.maximum(span - 6, 0) * np.sin(np.clip(longitude, -np.pi/2, np.pi/2))
        return np.stack([map_coordinates(ch, (rows, px), order=1, mode="nearest")
                         for ch in view[:, :, :3].transpose(2, 0, 1)], axis=2)

    def render(progress):
        longitude = camera_longitude - angle * progress
        seam = np.clip((-np.rad2deg(longitude) - 45) / 30, 0, 1)
        seam = (seam * seam * (3 - 2*seam))[:, :, None]
        front_color = sample_view(reference, center, radius, longitude)
        back_color = sample_view(reverse, reverse_center, reverse_radius, longitude + angle)
        result = reference.copy()
        result[:, :, :3] += interior * (front_color*(1-seam) + back_color*seam - reference[:, :, :3])
        return Image.fromarray(np.rint(np.clip(result, 0, 1) * 255).astype(np.uint8))

    return render


def bake_turn(prefix):
    index, start, finish = TURN_SURFACES[prefix]
    path = SOURCE_ART / f"{prefix}_{index}.png"
    if prefix in ("golem_turn", "dragon_turn"):
        species = prefix.removesuffix("_turn")
        front = Image.open(ART.parents[2] / f"Visuals/Species/{species}/body.png").convert("RGBA")
        front.thumbnail((320, 320), Image.Resampling.LANCZOS)
        back = Image.open(SOURCE_ART / f"{prefix}_3.png").convert("RGBA")
        dragon = prefix == "dragon_turn"
        if not dragon:
            # The golem continues past the rear projection toward the left aisle.
            back = back.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if dragon:
            back = back.resize(front.size, Image.Resampling.LANCZOS)
            # The left hemisphere of the painted rear key contains the occiput;
            # its right edge still shows the snout. Pair the two rear hemispheres.
            half = back.width//2
            back.paste(back.crop((0, 0, half, back.height)).transpose(Image.Transpose.FLIP_LEFT_RIGHT),
                       (back.width-half, 0))
        render = shell_projection(front, back, 72 if dragon else 136, dragon)
        atlas = Image.new("RGBA", (8*front.width, 4*front.height))
        for i in range(32):
            frame = render(i/31)
            if i < 5:
                frame = Image.blend(front, frame, i/5)
            if dragon and i >= 18:
                mix = min(1, (i-18)/8)
                frame = Image.blend(frame, back, mix*mix*(3-2*mix))
            atlas.paste(frame, ((i%8)*front.width, (i//8)*front.height))
        save_atlas(atlas, prefix+"_poses", path.with_suffix(".png.meta"))
        return
    rgba = premultiplied(Image.open(path))
    h, w = rgba.shape[:2]
    rows, cols = np.indices((h, w), dtype=float)
    solid = rgba[:, :, 3] > .45
    # Treat separate horns/ears in a scanline as separate pieces of the outline.
    center = cols.copy()
    radius = np.ones_like(cols)
    for y, line in enumerate(solid):
        edges = np.flatnonzero(np.diff(np.r_[False, line, False]))
        for left, stop in edges.reshape(-1, 2):
            center[y,left:stop] = (left+stop-1)*.5
            radius[y,left:stop] = max((stop-1-left)*.5, 1)
    u = np.clip((cols-center)/radius, -1, 1)
    atlas = Image.new("RGBA", (8*w, 4*h))
    for i in range(32):
        k = start + (finish-start)*i/31
        # Advect longitude across the face. Velocity and its slope vanish at
        # the rim, keeping the original ink thickness at every angle.
        surface = u.copy()
        for _ in range(16):
            surface -= (k/16)*(1-surface*surface)**2
        mapped = center + radius*surface
        px = np.where(solid, mapped, cols)
        result = np.stack([map_coordinates(channel, (rows, px), order=1, mode="nearest")
                           for channel in rgba.transpose(2, 0, 1)], axis=2)
        result[:, :, :3] /= np.maximum(result[:, :, 3:], 1/255)
        result[result[:, :, 3] == 0] = 0
        atlas.paste(Image.fromarray(np.rint(255*np.clip(result, 0, 1)).astype(np.uint8)),
                    ((i%8)*w, (i//8)*h))
    save_atlas(atlas, prefix+"_poses", path.with_suffix(".png.meta"))


ALIEN_LANDMARKS = [
        (28,[(41,78,112)]*5),
        (67,[(48,92,127,141),(32,76,111,132),(12,45,78,116),(6,28,57,95),(3,13,27,62)]),
        (123,[(35,79,116),(23,64,106),(12,50,80),(10,40,62),(8,31,45)])]

def turn_pose(keys, key_index, t, bands):
    source_index = key_index if t < .5 else key_index + 1
    img = premultiplied(keys[source_index])
    h, w = img.shape[:2]
    x = np.linspace(0, 150, w)
    maps = []
    heights = []
    for y, points in bands:
        start, end = np.array(points[key_index]), np.array(points[key_index + 1])
        target = start * (1 - t) + end * t
        maps.append(np.interp(x, np.r_[0, target, 150], np.r_[0, points[source_index], 150]) * (w - 1) / 150)
        heights.append(y)
    rows = np.linspace(0, 150, h)
    columns = np.column_stack([np.interp(rows, heights, c) for c in np.array(maps).T])
    coords = np.stack([np.broadcast_to(np.arange(h)[:, None], (h, w)), columns])
    result = np.stack([map_coordinates(v, coords, order=1) for v in img.transpose(2,0,1)], axis=2)
    result[:, :, :3] /= np.maximum(result[:, :, 3:], 1 / 255)
    return Image.fromarray(np.rint(255 * np.clip(result, 0, 1)).astype(np.uint8))


def save_atlas(atlas, name, template):
    dest = (SOURCE_ART if name in SOURCE_ATLASES else ART) / (name + ".png")
    atlas.save(dest, optimize=True)
    meta = dest.with_suffix(".png.meta")
    if not meta.exists():
        contents = template.read_text(encoding="utf8")
        lines = [("guid: " + uuid5(NAMESPACE_URL, "game/bridge/" + name).hex) if l.startswith("guid: ") else l for l in contents.splitlines()]
        meta.write_text("\n".join(lines).replace("maxTextureSize: 2048", "maxTextureSize: 4096") + "\n", encoding="utf8")


def bake(prefix):
    if prefix in TURN_SURFACES:
        return bake_turn(prefix)
    paths = sorted(SOURCE_ART.glob(prefix + "_[0-9].png"))
    with Image.open(paths[0]) as first:
        w, h = first.size
    # The original UI presents all keys in this same body rectangle.
    keys = [Image.open(p).convert("RGBA").resize((w, h), Image.Resampling.LANCZOS) for p in paths]
    count = len(keys) * 2
    stops = np.rint(np.linspace(0, count - 1, len(keys))).astype(int)
    atlas = Image.new("RGBA", (w * count, h))
    for key_index, (left, right, start, end) in enumerate(zip(keys, keys[1:], stops, stops[1:])):
        atlas.paste(left, (w * int(start), 0))
        a, b = map(premultiplied, (left, right))
        if prefix != "alien_turn":
            ab, ba = flow(a, b), flow(b, a)
        for index in range(start + 1, end):
            t = (index - start) / (end - start)
            pose = (turn_pose(keys, key_index, t, ALIEN_LANDMARKS) if prefix == "alien_turn"
                    else sample(a, b, ab, ba, t))
            atlas.paste(pose, (w * int(index), 0))
    atlas.paste(keys[-1], (w * (count - 1), 0))
    if prefix == "golem_mouth":
        # Transfer just the change in expression onto the very same resting
        # shell used by the turn. Switching strips must not change the armour.
        turn = Image.open(ART / "golem_turn_poses.png")
        rest = turn.crop((0, 0, turn.width//8, turn.height//4)).resize((w, h), Image.Resampling.LANCZOS)
        base = np.asarray(rest, dtype=np.int16)
        reference = np.asarray(keys[0], dtype=np.int16)
        for i in range(count):
            bounds = (i*w, 0, (i+1)*w, h)
            delta = np.asarray(atlas.crop(bounds), dtype=np.int16) - reference
            atlas.paste(Image.fromarray(np.clip(base+delta, 0, 255).astype(np.uint8)), (i*w, 0))
    save_atlas(atlas, prefix + "_poses", paths[0].with_suffix(".png.meta"))


def bake_orbit():
    path = SOURCE_ART / "alien_orbit_atlas.png"
    with Image.open(path) as src:
        w, h = src.width // 8, src.height // 8
        frames = [src.crop((i % 8 * w, i // 8 * h, (i % 8 + 1) * w, (i // 8 + 1) * h)).convert("RGBA") for i in range(64)]
    atlas = Image.new("RGBA", (w * 16, h * 8))
    for i, first in enumerate(frames):
        second = frames[(i + 1) % len(frames)]
        a, b = map(premultiplied, (first, second))
        middle = sample(a, b, flow(a, b), flow(b, a), .5)
        x, y = (i % 8) * 2 * w, (i // 8) * h
        atlas.paste(first, (x, y))
        atlas.paste(middle, (x + w, y))
    save_atlas(atlas, "alien_orbit_24fps", path.with_suffix(".png.meta"))


if __name__ == "__main__":
    for group in ("captain_turn", "robot_turn", "dragon_turn", "alien_turn", "golem_turn",
                  "captain_blink", "alien_blink", "golem_mouth"):
        bake(group)
    bake_orbit()
