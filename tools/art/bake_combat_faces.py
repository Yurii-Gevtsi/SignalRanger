"""Register painted keys to the original body and pack transparent combat flipbooks."""

from pathlib import Path
import re
from uuid import NAMESPACE_URL, uuid5

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import (binary_erosion, distance_transform_edt, find_objects, gaussian_filter,
                           gaussian_filter1d, label, map_coordinates, maximum_filter)
from scipy.interpolate import LinearNDInterpolator
from skimage.feature import SIFT, match_descriptors
from skimage.measure import ransac
from skimage.registration import optical_flow_tvl1
from skimage.transform import SimilarityTransform


PROJECT = Path(__file__).resolve().parents[2]
BODIES = PROJECT / "Assets/_Game/Content/Resources/Visuals/Species"
SOURCES = Path(__file__).parent / "sources/combat_faces"
IMPORT_SETTINGS = PROJECT / "Assets/_Game/Content/Resources/UI/Generated/MainMenu/alien_blink_poses.png.meta"
SIZE = 256
# Contours in the canonical 256 px tile, clockwise from its upper left.
# Eye openings are separate islands: skin, rivets and the nose between them stay on the body.
FEATURES = {
    "raccoon": {
        "eyes": [[(118,108),(144,114),(171,121),(168,134),(160,143),(145,146),(133,140),(127,131)]],
        "gaze": [[(128,112),(145,117),(167,124),(165,131),(159,138),(151,141),(143,140),(135,134),(131,126)]],
        "brows": [[(101,100),(104,86),(116,80),(131,78),(154,89),(174,100),(182,102),(180,120),(171,128),(139,117)]],
        "mouth": [[(143,159),(152,153),(174,160),(185,162),(188,158),(193,159),(192,163),
                   (205,161),(212,163),(213,174),(203,185),(170,186),(152,180),(142,170)]],
    },
    "robot": {
        "eyes": [[(111,98),(177,106),(180,109),(176,121),(166,129),(150,134),(134,131),(121,122)],
                 [(182,107),(224,98),(224,111),(218,124),(207,131),(194,130),(184,121)]],
        "gaze": [[(116,101),(174,110),(173,117),(165,125),(153,130),(142,129),(127,121)],
                 [(187,110),(221,103),(218,115),(214,122),(205,127),(196,124)]],
        "brows": [[(64,72),(103,45),(119,47),(175,60),(187,67),(190,112),(174,124),(121,111),(77,100)],
                  [(174,70),(194,46),(216,38),(234,48),(245,78),(244,99),(190,124),(178,113)]],
    },
    "alien": {
        "eyes": [[(64,96),(76,91),(95,89),(113,90),(134,94),(150,101),(166,114),(178,133),
                  (164,137),(141,139),(119,135),(103,128),(89,116),(77,102)],
                 [(190,134),(194,120),(202,107),(213,98),(225,93),(232,94),(230,111),(221,127),(208,136),(195,137)]],
        "gaze": [[(75,97),(95,92),(113,93),(135,99),(153,107),(168,122),(174,131),(155,135),(133,133),(111,126),(92,113)],
                 [(194,132),(199,119),(206,108),(217,101),(226,97),(225,109),(217,124),(206,131)]],
        "brows": [[(59,98),(70,84),(91,73),(115,73),(141,80),(162,91),(177,108),(181,128),(176,135),(151,115),(111,99),(74,96)],
                  [(186,130),(190,106),(200,87),(212,76),(224,72),(235,80),(234,98),(219,101),(199,122),(195,135)]],
        "mouth": [[(137,156),(151,151),(176,153),(194,151),(198,146),(203,142),(210,141),(214,150),(211,168),(205,181),(186,185),(149,184),(137,174)]],
    },
    "dragon": {
        "eyes": [[(96,83),(120,89),(153,97),(161,102),(154,113),(141,118),(123,118),(107,110),(100,100)],
                 [(186,100),(218,86),(222,91),(221,103),(215,112),(204,116),(194,112)]],
        "gaze": [[(102,89),(117,93),(153,101),(151,108),(141,114),(127,115),(113,109),(106,101)],
                 [(191,101),(218,90),(217,101),(212,110),(206,112),(199,110)]],
        "brows": [[(50,80),(54,62),(73,50),(94,46),(120,51),(149,60),(169,74),(180,90),(181,106),(162,113),(114,95),(75,85)],
                  [(170,101),(175,74),(194,54),(211,49),(224,55),(229,76),(227,95),(189,110),(174,111)]],
        "mouth": [[(94,150),(100,141),(116,142),(139,151),(168,153),(186,151),(197,157),(213,150),(232,146),
                   (246,140),(249,156),(244,183),(229,197),(213,195),(198,188),(152,189),(136,201),(118,200),(99,190),(96,172)]],
    },
    "golem": {
        "eyes": [[(133,102),(184,108),(186,118),(177,126),(157,130),(147,125),(137,114)],
                 [(206,108),(237,102),(235,117),(227,125),(215,126),(209,121)]],
        "gaze": [[(138,105),(180,112),(181,118),(173,125),(158,127),(148,121)],
                 [(209,111),(236,105),(232,118),(225,124),(217,123)]],
        "brows": [[(87,94),(98,71),(124,56),(134,55),(188,69),(201,75),(213,104),(211,117),(186,118),(128,106)],
                  [(199,74),(218,60),(235,70),(248,91),(241,106),(212,117)]],
        "mouth": [[(120,169),(147,147),(163,147),(176,148),(191,141),(213,144),(229,134),(242,126),(246,134),(242,153),
                   (232,167),(216,177),(196,173),(177,186),(155,178),(129,186)]],
    },
}


def mask_for(species, *parts):
    # Rasterize on a subpixel grid. Antialiasing stays inside a one-pixel seam.
    mask = Image.new("L", (SIZE * 4, SIZE * 4))
    pen = ImageDraw.Draw(mask)
    for part in parts:
        if part == "acting_eyes":
            # Eyelid folds briefly extend beyond the open socket during a squint.
            for polygon in FEATURES[species]["eyes"]:
                contour = [(4*x, 4*y) for x, y in polygon]
                pen.polygon(contour, fill=255)
                # The alien's inner lids meet immediately beside its nostrils.
                pen.line(contour + [contour[0]], fill=255, width=11 if species == "alien" else 25, joint="curve")
            continue
        for polygon in FEATURES[species].get(part, []):
            pen.polygon([(4*x, 4*y) for x, y in polygon], fill=255)
    return np.asarray(mask.resize((SIZE, SIZE), Image.Resampling.BOX)) / 255.0


def iris_edges(rgb, box, species):
    # Clip the gaze painting to the original illuminated aperture. The black
    # pupil interrupts its upper edge, so infer that short gap from the lid.
    left, top, right, bottom = box
    pixels = rgb[top:bottom, left:right].astype(float)
    r, g, b = pixels.transpose(2, 0, 1)
    chroma = np.minimum(r, g) - b if species == "dragon" else np.minimum(g, b) - r
    lit = (chroma > 35) & (pixels.max(axis=2) > 100)
    xs = np.flatnonzero(lit.any(axis=0))
    if len(xs) < 6:
        raise ValueError(f"Cannot locate the lit aperture in {species} at {box}")
    upper = np.argmax(lit[:, xs], axis=0) + top
    lower = bottom - 1 - np.argmax(lit[::-1, xs], axis=0)
    use = (lower - upper) > 4
    for _ in range(3):
        curve = np.polyval(np.polyfit(xs[use], upper[use], 2), xs)
        use &= upper <= curve + 1.7
    return (xs + left, gaussian_filter1d(np.minimum(upper, curve + .6), 1.6),
            gaussian_filter1d(lower.astype(float), 1.6))


def fit_luminous_gaze(base, current, species):
    canvas = base.copy()
    x_grid, y_grid = np.meshgrid(np.arange(SIZE), np.arange(SIZE))
    for eye in FEATURES[species]["eyes"]:
        xs, ys = zip(*eye)
        box = (min(xs)-3, min(ys)-5, max(xs)+4, max(ys)+7)
        x, upper, lower = iris_edges(base, box, species)
        sx, stop, sbottom = iris_edges(current, box, species)
        source_x = np.interp(x_grid, [x[0], x[-1]], [sx[0], sx[-1]])
        dest_top, dest_bottom = np.interp(x_grid, x, upper), np.interp(x_grid, x, lower)
        depth = (y_grid - dest_top) / np.maximum(1, dest_bottom - dest_top)
        source_top = np.interp(source_x, sx, stop)
        source_y = source_top + depth * (np.interp(source_x, sx, sbottom) - source_top)
        inside = (x_grid >= x[0]) & (x_grid <= x[-1]) & (depth >= 0) & (depth <= 1)
        coords = np.stack([source_y[inside], source_x[inside]])
        for channel in range(3):
            canvas[:, :, channel][inside] = map_coordinates(current[:, :, channel], coords, order=1)
    return canvas


def features(image):
    detector = SIFT(upsampling=1, c_dog=0.007)
    detector.detect_and_extract(np.asarray(image.convert("L")) / 255.0)
    return detector.keypoints[:, ::-1], detector.descriptors


def normalize_cell(cell, box):
    components, _ = label(np.asarray(cell.getchannel("A")) > 100)
    largest = np.bincount(components.ravel())[1:].argmax() + 1
    ys, xs = find_objects(components)[largest - 1]
    piece = cell.crop((xs.start, ys.start, xs.stop, ys.stop))
    target_size = (box[2] - box[0], box[3] - box[1])
    normalized = Image.new("RGBA", (SIZE, SIZE))
    normalized.paste(piece.resize(target_size, Image.Resampling.LANCZOS), box[:2])
    return normalized


def register(image, reference, stationary):
    # Register the whole drawing against stationary landmarks. Eyelids and mouths move in the artwork.
    original, descriptors = reference
    moving, moving_descriptors = features(image)
    matches = match_descriptors(descriptors, moving_descriptors, max_ratio=0.85, cross_check=True)
    src, dst = original[matches[:, 0]], moving[matches[:, 1]]
    keep = stationary[src[:, 1].astype(int), src[:, 0].astype(int)]
    src, dst = src[keep], dst[keep]
    if len(src) < 4:
        raise ValueError("Too few fixed landmarks to place the painted key")
    fit, inliers = ransac((src, dst), SimilarityTransform, min_samples=2, residual_threshold=2,
                          max_trials=300, rng=np.random.default_rng(42))
    if fit is None or inliers.sum() < 4 or not 0.88 < fit.scale < 1.12:
        raise ValueError("Painted key does not fit the stationary body landmarks")
    return image.transform(image.size, Image.Transform.AFFINE, fit.params[:2].ravel(), Image.Resampling.BICUBIC)


def camera_iris(face, key):
    # Take only the optical aperture from the captain's approved six-frame bridge blink.
    with Image.open(PROJECT / "Assets/_Game/Content/Resources/UI/Generated/MainMenu/captain_blink_poses.png") as strip:
        x = (0, 2, 4, 5)[key] * (strip.width // 6)
        aperture = strip.crop((x + 250, 127, x + 285, 174)).resize((29, 36), Image.Resampling.LANCZOS)
    mask = Image.new("L", aperture.size)
    ImageDraw.Draw(mask).ellipse((1, 1, 27, 34), fill=255)
    aperture.putalpha(mask.filter(ImageFilter.GaussianBlur(.65)))
    face.alpha_composite(aperture, (200, 110))


def red_optics(species, base, face, strength):
    # Only the existing luminous pigment shifts hue. Preserve dark pupils, brow plates and the snarl.
    rgb = np.asarray(Image.alpha_composite(base, face).convert("RGB"), dtype=float) / 255
    red, green, blue = rgb.transpose(2, 0, 1)
    y, x = np.indices(red.shape) / SIZE
    if species == "dragon":
        region = (x > .33) & (x < .91) & (y > .29) & (y < .47)
        pigment = np.minimum(red, green) - blue
    elif species == "raccoon":
        region = ((x - 406/485)/.058)**2 + ((y - 216/433)/.073)**2 < 1
        pigment = np.minimum(green, blue) - red
    else:
        region = (x > .39) & (x < .94) & (y > .32) & (y < .56)
        pigment = np.minimum(green, blue) - red
    if species != "raccoon":
        region &= mask_for(species, "eyes", "brows") > 0
    alpha = np.clip((pigment - .025) / .15, 0, 1) * region * strength
    light = rgb.max(axis=2)
    warm = np.stack((np.minimum(1, 1.2 * light), .045 + .09 * light, .025 + .06 * light, alpha), axis=2)
    face.alpha_composite(Image.fromarray(np.uint8(255 * warm)))


def bake_vapor(bodies):
    # Each cell covers the same rectangle of the dragon painting, including the air outside its silhouette.
    # Both outlet positions are measured in that rectangle, from its top left.
    tile = (256, 160)
    atlas = Image.new("RGBA", (4 * tile[0], 2 * tile[1]))
    with Image.open(SOURCES / "nasal_vapor.png") as sheet:
        for key in range(8):
            row, col = divmod(key, 4)
            bounds = tuple(round(v) for v in (col*sheet.width/4, row*sheet.height/2,
                                              (col+1)*sheet.width/4, (row+1)*sheet.height/2))
            wisp = sheet.crop(bounds)
            cell = Image.new("RGBA", tile)
            for x, y, width, height, opacity in [(109, 145, 102, 111, .78), (13, 151, 111, 106, .93)]:
                puff = wisp.resize((width, height), Image.Resampling.LANCZOS)
                puff.putalpha(puff.getchannel("A").point(lambda a: round(a * opacity)))
                cell.alpha_composite(puff, (x, y-height))
            atlas.paste(cell, (col*tile[0], row*tile[1]))
    destination = bodies / "dragon/nasal_vapor.png"
    atlas.save(destination)
    write_import_settings(destination, "dragon/nasal_vapor")


def paint_clip(atlas, species, base, keys, clip, start, interior):
    # Only the neutral drawing is fitted locally to the base. Applying the same
    # correspondence to the entire clip preserves the animator's lid/brow motion.
    reference = np.asarray(base.convert("L"), dtype=np.float32) / 255
    neutral_gray = np.asarray(keys[0].convert("L"), dtype=np.float32) / 255
    flow = optical_flow_tvl1(reference, neutral_gray, attachment=22, num_warp=7)
    # Measure local offsets on fixed outlines only. Eyelid or tooth contours
    # from a slightly different neutral drawing must not bend later paintings.
    fixed = (mask_for(species, "eyes", "brows", "mouth") == 0) & interior
    weights = np.hypot(*np.gradient(reference)) * fixed
    total = np.maximum(gaussian_filter(weights, 12), .0001)
    displacement = [gaussian_filter(axis * weights, 12) / total for axis in flow]
    coordinates = np.indices((SIZE, SIZE), dtype=np.float32) + np.clip(displacement, -4, 4)

    def sample(image):
        pixels = np.asarray(image, dtype=np.float32)
        return np.stack([map_coordinates(channel, coordinates, order=1, mode="nearest")
                         for channel in pixels.transpose(2, 0, 1)], axis=-1)

    neutral = sample(keys[0])
    base_rgb = np.asarray(base.convert("RGB"), dtype=np.float32)
    parts = {"blink": ("eyes",), "gaze": ("gaze",)}.get(clip, ("acting_eyes", "brows", "mouth"))
    allowed = mask_for(species, *parts) * interior
    # Soften inward; the first protected pixel outside the contour is always clear.
    allowed *= np.clip(distance_transform_edt(allowed > 0) / 2.25, 0, 1)
    # Key zero of every strip is the actual in-game face (empty overlay).
    for i, key in enumerate(keys[1:], 1):
        current = sample(key)
        rgb = current[:, :, :3]
        if clip == "gaze" and species in ("robot", "dragon"):
            rgb = fit_luminous_gaze(base_rgb, rgb, species)
        # Include the canonical contour as well: e.g. all four drawings of a
        # smiling dragon can already have the fang in a different position.
        strength = np.maximum(np.max(abs(rgb - neutral[:, :, :3]), axis=2), np.max(abs(rgb - base_rgb), axis=2))
        # Cover both the outgoing contour and the incoming one with continuous
        # paint. Alpha based on individual color differences leaves double lines.
        brush = gaussian_filter(maximum_filter(strength, size=11), 1.4)
        ink = np.clip((brush - 7) / 14, 0, 1) * allowed * (current[:, :, 3] / 255)
        rgba = np.dstack((rgb, np.rint(255 * ink))).astype(np.uint8)
        face = Image.fromarray(rgba)
        if species == "raccoon" and clip == "blink":
            camera_iris(face, i)
        if species in ("raccoon", "robot", "dragon") and clip == "anger":
            red_optics(species, base, face, (.30, .75, 1)[i - 1])
        # No hidden second portrait in the RGB channels of transparent pixels.
        rgba = np.array(face)
        rgba[rgba[:, :, 3] == 0] = 0
        row, col = divmod(start + i, 4)
        atlas.paste(Image.fromarray(rgba), (col * SIZE, row * SIZE))


# Corresponding painted landmarks (rest x/y, smirk x/y) on lids, brows,
# pupils, mouth corners and lips. The two drawings share the same body canvas.
SMIRK_LANDMARKS = {
    "raccoon": [
        (110,97,113,105),(119,96,123,104),(144,105,148,112),(174,119,174,120),
        (119,108,123,128),(145,116,148,132),(169,123,170,130),(129,133,131,138),
        (147,144,149,144),(159,140,162,142),(150,122,155,133),(154,137,158,140),
        (157,164,148,157),(173,169,171,173),(189,169,188,171),(198,168,197,168),
        (189,156,189,156),(215,126,215,126),(95,148,95,148)],
    "robot": [
        (67,74,67,73),(108,56,105,69),(135,62,131,78),(179,74,163,89),
        (81,96,76,96),(111,81,109,94),(143,101,143,111),(182,108,159,113),
        (190,74,173,65),(221,60,216,39),(230,82,226,64),(242,91,239,88),
        (185,105,167,102),(205,102,203,84),(229,97,226,85),
        (114,100,118,122),(145,105,146,115),(176,109,168,130),(127,124,128,127),
        (150,131,146,124),(167,125,160,127),(162,110,152,118),(164,117,151,121),
        (184,110,184,125),(205,106,208,105),(222,101,224,117),(206,128,206,119),
        (194,124,192,122),(213,115,214,111),(95,141,95,141),(210,142,210,142)],
    "alien": [
        (100,136,100,136),(130,141,130,141),(168,137,168,137),(209,137,209,137),
        (157,161,145,155),(173,162,169,161),(185,161,188,157),(193,159,204,145),
        (180,144,180,144),(188,144,188,144),(61,122,61,122)],
    "dragon": [
        (59,78,59,83),(87,60,88,66),(123,66,121,71),(159,90,159,94),(175,98,171,95),
        (100,87,101,102),(121,94,124,106),(157,101,155,105),(111,109,112,113),
        (135,117,135,118),(149,113,149,115),(140,103,140,108),
        (184,87,186,66),(208,67,208,51),(225,77,222,67),
        (188,100,186,104),(204,97,204,102),(219,88,221,97),(202,112,203,114),(214,110,216,111),
        (114,152,101,144),(123,162,125,163),(136,187,142,190),(147,169,148,174),
        (184,168,183,177),(195,177,195,176),(206,168,205,173),(228,164,225,168),
        (225,184,222,187),(242,156,237,153),(155,137,155,137),(236,133,236,133)],
    "golem": [
        (89,95,89,95),(102,74,101,75),(132,59,132,59),(198,78,194,79),
        (205,104,185,117),(155,107,150,118),(201,78,191,85),(219,66,219,68),
        (245,91,246,91),(240,104,238,99),(214,111,195,116),
        (148,109,144,118),(161,111,159,120),(174,113,170,121),(161,125,160,125),
        (216,112,207,115),(224,110,218,113),(231,109,227,110),(223,123,217,120),
        (128,177,122,177),(154,159,149,157),(175,164,175,160),(191,155,198,149),
        (217,162,215,146),(231,154,231,133),(126,189,126,189),(102,170,102,170)]
}


def alien_smirk_membranes(blink, progress):
    # Use the painted partial blink. Two fronts travel horizontally across each
    # fixed eye opening and stop at the still-visible black slit in that drawing.
    yy, xx = np.indices((SIZE, SIZE), dtype=float)
    alpha = np.asarray(blink.getchannel("A"), dtype=float)
    coverage = np.zeros_like(alpha)
    for left, right, slit, mid, curve in ((64, 179, 128, 113, -.009), (189, 234, 210, 123, .016)):
        centre = slit + curve * (yy - mid)**2
        distance = np.where(xx < centre, (centre - xx) / (slit - left), (xx - centre) / (right - slit))
        front = 1.05 - 1.16 * progress
        weight = np.clip((distance - front) / .18 + .5, 0, 1)
        coverage = np.maximum(coverage, weight**2 * (3 - 2 * weight) * ((xx >= left) & (xx <= right)))
    membranes = blink.copy()
    membranes.putalpha(Image.fromarray(np.rint(alpha * coverage).astype(np.uint8)))
    return membranes


def settled_smirk_atlas(base, keys, species):
    """Eight registered phases from the resting face to one three-quarter smirk."""
    out = Image.new("RGBA", (4 * SIZE, 6 * SIZE))
    out.paste(keys.crop((0, 0, keys.width, 2 * SIZE)), (0, 0))
    out.paste(keys.crop((0, 3 * SIZE, keys.width, 5 * SIZE)), (0, 4 * SIZE))
    peak = keys.crop((3 * SIZE, 2 * SIZE, 4 * SIZE, 3 * SIZE))
    if species == "alien":
        mouth = mask_for(species, "mouth") > 0
        paint = np.array(peak)
        paint[~mouth] = 0
        peak = Image.fromarray(paint)
        partial_blink = keys.crop((2 * SIZE, 0, 3 * SIZE, SIZE))
    target = Image.alpha_composite(base, peak)
    start = np.asarray(base.convert("RGB"), dtype=np.float32)
    end = np.asarray(target.convert("RGB"), dtype=np.float32)
    fixed = [(x,y,x,y) for x,y in [(0,0),(128,0),(255,0),(255,128),(255,255),(128,255),(0,255),(0,128)]]
    pins = np.asarray(fixed + SMIRK_LANDMARKS[species], dtype=float)
    yy, xx = np.indices((SIZE, SIZE))
    matte = np.asarray(peak.getchannel("A"))
    for i in range(1, 7):
        t = i / 7
        t = t*t*(3-2*t)
        # Transport both painted contours toward the same intermediate location.
        # Keep the endpoint's exact feature footprint in every phase.
        middle = (1-t)*pins[:, :2] + t*pins[:, 2:]
        mapping = LinearNDInterpolator(middle, pins)(xx, yy)
        def warp(rgb, x, y):
            return np.stack([map_coordinates(channel, (y, x), order=1, mode="nearest")
                             for channel in rgb.transpose(2, 0, 1)], axis=-1)
        first = warp(start, mapping[:,:,0], mapping[:,:,1])
        last = warp(end, mapping[:,:,2], mapping[:,:,3])
        phase_matte = np.rint(matte * min(1, t * 4)).astype(np.uint8)
        alpha = np.maximum(phase_matte[:,:,None].astype(float) / 255, 1 / 255)
        color = start + ((1-t)*first + t*last - start) / alpha
        rgba = np.dstack((np.clip(np.rint(color), 0, 255), phase_matte)).astype(np.uint8)
        rgba[phase_matte == 0] = 0
        phase = Image.fromarray(rgba)
        if species == "alien":
            phase.alpha_composite(alien_smirk_membranes(partial_blink, t))
            pixels = np.array(phase)
            pixels[pixels[:, :, 3] == 0] = 0
            phase = Image.fromarray(pixels)
        out.paste(phase, ((i % 4) * SIZE, (2 + i // 4) * SIZE))
    if species == "alien":
        peak.alpha_composite(partial_blink)
    out.paste(peak, (3 * SIZE, 3 * SIZE))
    return out


def bake(species, bodies=BODIES):
    with Image.open(bodies / species / "body.png") as original:
        base = original.convert("RGBA").resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    box = base.getchannel("A").point(lambda a: 255 if a > 100 else 0).getbbox()
    reference = features(base)
    body_alpha = np.asarray(base.getchannel("A"))
    interior = binary_erosion(body_alpha > 245, iterations=2)
    atlas = Image.new("RGBA", (SIZE * 4, SIZE * 5))
    stationary = (mask_for(species, "eyes", "brows", "mouth") == 0) & (body_alpha > 220)
    clips = [("blink", "blink", 2, 2, 0) if species == "alien" else ("blink", "expressions", 4, 3, 0),
             ("anger", "expressions", 4, 3, 4), ("chuckle", "chuckle", 2, 2, 0),
             ("gaze", "gaze", 4, 2, 0), ("gaze", "gaze", 4, 2, 4)]
    for track, (clip, source, columns, rows, first) in enumerate(clips):
        keys = []
        with Image.open(SOURCES / f"{species}_{source}.png") as sheet:
            for index in range(first, first + 4):
                row, col = divmod(index, columns)
                width, height = sheet.width / columns, sheet.height / rows
                bounds = tuple(round(v) for v in (col * width, row * height, (col + 1) * width, (row + 1) * height))
                cell = normalize_cell(sheet.crop(bounds), box)
                keys.append(register(cell, reference, stationary))
        paint_clip(atlas, species, base, keys, clip, 4 * track, interior)
    destination = bodies / species / "combat_faces.png"
    settled_smirk_atlas(base, atlas, species).save(destination)
    write_import_settings(destination, species)
    if species == "dragon":
        bake_vapor(bodies)


def write_import_settings(destination, identity):
    meta = destination.with_suffix(".png.meta")
    if not meta.exists():
        guid = uuid5(NAMESPACE_URL, "game/combat_faces/" + identity).hex
        meta.write_text(re.sub(r"(?m)^guid: .+$", "guid: " + guid, IMPORT_SETTINGS.read_text()), encoding="utf-8")


if __name__ == "__main__":
    for character in FEATURES:
        bake(character)
