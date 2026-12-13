"""Audit exported face cells against the body and optional paired renders from the admin raid."""

import argparse
import csv
import json
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, binary_erosion, map_coordinates

from bake_combat_faces import BODIES, FEATURES, SIZE, mask_for


# Independently measured patches on the original body. These always remain visible
# through the expression layer, including between the two animated eyes.
LANDMARKS = {
    "raccoon": [(177,144,195,157), (199,87,213,100), (234,148,241,156), (74,142,91,157), (144,202,177,219)],
    "alien": [(177,138,193,150), (31,113,58,128), (51,56,70,73), (155,191,183,207)],
    "robot": [(47,136,69,158), (26,98,40,111), (145,144,163,159), (194,152,217,177), (97,26,118,39)],
    "dragon": [(146,130,171,140), (234,129,243,137), (43,100,66,109), (75,23,94,34), (128,211,159,220)],
    "golem": [(83,163,104,183), (44,136,65,153), (49,62,59,78), (128,129,140,142), (166,200,188,213)],
}
OPTICS = (198,107,231,148)


def expected_area(species, index):
    row = index // 4
    parts = ("eyes",) if row == 0 else ("gaze",) if row >= 4 else ("acting_eyes", "brows", "mouth")
    area = mask_for(species, *parts) > 0
    if species == "raccoon" and row in (0, 1):
        x, y, xx, yy = OPTICS
        area[y:yy, x:xx] = True
    return area


def check_alien_smirk_openings(body, face):
    interior = binary_erosion(mask_for("alien", "eyes") > .95)
    rest_dark = (np.asarray(body)[:, :, :3].max(axis=2) < 62) & interior
    settled_dark = (np.asarray(face)[:, :, :3].max(axis=2) < 62) & interior
    for left, right in ((64, 179), (189, 234)):
        # Ignore isolated fringe pixels by counting scanlines with a visible dark run.
        rest = rest_dark[:, left:right]
        settled = settled_dark[:, left:right]
        width = (settled.sum(axis=0) > 3).sum()
        height = (settled.sum(axis=1) > 3).sum()
        assert width < .4 * (rest.sum(axis=0) > 3).sum(), ("alien smirk must narrow sideways", left)
        assert height > .5 * (rest.sum(axis=1) > 3).sum(), ("alien smirk must leave a vertical slit", left)


def check_atlas(root, species):
    with Image.open(root / species / "body.png") as img:
        body = img.convert("RGBA").resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    with Image.open(root / species / "combat_faces.png") as atlas:
        assert atlas.mode == "RGBA" and atlas.size == (4 * SIZE, 6 * SIZE)
        original = np.asarray(body)
        silhouette = binary_erosion(original[:, :, 3] > 245, iterations=2)
        leaks, worst_delta, coverage = 0, 0, []
        for i in range(24):
            col, row = i % 4, i // 4
            active = i not in (0, 4, 8, 16, 20)
            face = atlas.crop((col*SIZE, row*SIZE, (col+1)*SIZE, (row+1)*SIZE))
            alpha = np.asarray(face.getchannel("A"))
            composed = Image.alpha_composite(body, face)
            changed = np.any(np.asarray(composed) != original, axis=2)
            allowed = expected_area(species, i) if active else np.zeros_like(changed)
            errors = int(np.count_nonzero(changed & ~allowed))
            leaks += errors
            worst_delta = max(worst_delta, errors)
            coverage.append(int(np.count_nonzero(changed)))
            if errors:
                continue
            assert not (alpha[~silhouette] > 0).any(), (species, i, "silhouette")
            for box in LANDMARKS[species]:
                x, y, xx, yy = box
                assert not alpha[y:yy, x:xx].any(), (species, i, "static landmark", box)
            assert not alpha[~allowed].any(), (species, i, "opaque paint outside the feature")
            if active:
                assert coverage[-1] >= 25, (species, i, "missing painted movement")
                for eye in FEATURES[species]["eyes"]:
                    # Each eye opens/closes or looks independently; the raccoon's
                    # mechanical lens has its own shutter and stays still for gaze.
                    xs, ys = zip(*eye)
                    assert changed[min(ys):max(ys)+1, min(xs):max(xs)+1].any(), (species, i, "missing eye")
            if i in (3, 7) and species == "raccoon":
                assert changed[116:138, 205:223].sum() >= 80, (species, i, "mechanical eye")
            if i == 15 and species == "alien":
                check_alien_smirk_openings(body, composed)
            if i == 7 and species in ("robot", "raccoon", "dragon"):
                rgb = np.array(Image.alpha_composite(body, face), dtype=int)[:, :, :3]
                red = (rgb[:, :, 0] > 150) & (rgb[:, :, 0] > 2 * rgb[:, :, 1])
                windows = [OPTICS] if species == "raccoon" else [
                    (min(x for x,y in eye), min(y for x,y in eye), max(x for x,y in eye), max(y for x,y in eye))
                    for eye in FEATURES[species]["eyes"]]
                for x, y, xx, yy in windows:
                    assert np.count_nonzero(red[y:yy, x:xx] & changed[y:yy, x:xx]) > 20, (species, "red eye")
    return leaks, worst_delta, coverage


def check_renders(folder, species):
    root = folder / species
    result = {}
    for entry in csv.reader((root / "projection.csv").read_text().splitlines()):
        frame, key = map(int, entry[:2])
        tl, tr, bl = np.array(entry[2:], dtype=float).reshape(3, 2)
        with Image.open(root / f"{frame:03}.png") as on, Image.open(root / "base" / f"{frame:03}-{key}.png") as off:
            diff = np.max(abs(np.asarray(on.convert("RGB"), dtype=int) - np.asarray(off.convert("RGB"), dtype=int)), axis=2)
        y, x = np.indices(diff.shape)
        inverse = np.linalg.inv(np.column_stack((tr - tl, bl - tl)))
        u, v = inverse @ np.stack(((x + .5 - tl[0]).ravel(), (y + .5 - tl[1]).ravel()))
        coords = np.array([v, u]).reshape(2, *diff.shape) * SIZE - .5
        active = key not in (0, 4, 8, 16, 20)
        support = expected_area(species, key) if active else np.zeros((SIZE, SIZE), bool)
        # Allow the source texel footprint and screen-space antialiasing at the seam.
        support = binary_dilation(support, iterations=4)
        allowed = map_coordinates(support.astype(np.uint8), coords, order=0) > 0
        inside_body = ((coords >= 0) & (coords < SIZE)).all(axis=0)
        protected = inside_body & ~allowed
        escapes = (diff > 8) & protected
        assert not escapes.any(), (species, key, "rendered pixels outside feature contours", escapes.sum())
        result[key] = {"frame": frame, "changedInsideBody": int(np.count_nonzero((diff > 8) & inside_body)),
                       "changedOutsideFeatures": int(escapes.sum()),
                       "maxChannelDeltaOutsideFeatures": int(np.max(diff[protected], initial=0)),
                       "outsidePixelsWithAnyDifference": int(np.count_nonzero(diff[protected]))}
        if active:
            assert (diff > 8).sum() >= 4, (species, key, "missing visible expression")
    assert set(result) == set(range(1, 16)), (species, "incomplete live cycle", result.keys())
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, default=BODIES)
    parser.add_argument("--live", type=Path)
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    total = 0
    report = {"assetComparison": "RGBA byte equality against the canonical body, all 24 cells.",
              "gameComparison": "Same-frame RGB on/off; maximum channel difference >8 with 4 source texels for filtering.",
              "fighters": {}}
    for name in FEATURES:
        outside, worst, areas = check_atlas(args.assets, name)
        print(f"{name}: 24 cells, {outside} changed pixels outside features, worst cell {worst}; per-cell changes {areas}")
        total += outside
        actor = {"changedPixelsByCell": areas, "outsideFeatureContours": outside, "worstCellOutside": worst}
        report["fighters"][name] = actor
        if args.live:
            actor["raidFramePairs"] = check_renders(args.live, name)
            print("  15 paired game frames passed")
    if args.report:
        args.report.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    if total:
        raise SystemExit(f"{total} protected pixels changed across the atlas cells")
