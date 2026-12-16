"""Assemble the approved Hunter fragments into the Unity encounter resource."""
import csv
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
PRODUCTION = ROOT / "art_source/arenas/hunter/production"
RESOURCES = ROOT / "Assets/_Game/Content/Resources"
ART = RESOURCES / "Visuals/Arenas/Hunter"
PPU = 256
DENSITY = 2
MASTER_PIXELS_PER_UNIT = 128
WORLD_SCALE = 2.0

# Reposition the stepping stones and their adjacent ledges after enlarging
# the arena. Values are in Unity units and keep the ordinary jump route.
WORLD_OFFSETS = {
    "scanner": (-0.73, 0.15),
    "core_basin": (0.16, 0.80),
    "relay_lower": (0.33, 0.37),
    "relay_upper": (-0.53, -0.30),
    "satellite": (0.01, -0.57),
}

# Coordinates use the approved 2048 x 1152 canvas, measured from the top left.
# The polylines are the visible floor behind the equipment and tufts of lichen.
# Only the corresponding columns are trimmed; cave openings follow the RGBA silhouette.
FRAGMENTS = {
    "left_arch": ((8, 468), [(17,604),(43,596),(112,593),(150,604),(152,676),(565,678)]),
    "hideout": ((432,33), []),
    "core_basin": ((675,792), [(730,852),(778,837),(833,837),(863,850),(878,901),(960,940),(1055,951),(1140,940),(1174,918)]),
    "relay_stone": ((1120,649), [(1151,711),(1190,704),(1265,704),(1325,702)]),
    "satellite": ((1383,139), [(1607,440),(1658,429),(1702,421),(1780,420),(1850,422),(1953,436),(2015,452)]),
    "scanner": ((1451,756), [(1460,943),(1500,930),(1580,934),(1630,937),(1715,930),(1761,920),(1815,895),(1880,855),(1940,851)]),
}

# Each entry places an instance by its visual canvas centre. Native pieces retain
# the approved coordinates unless a centre is explicitly supplied.
PLACEMENTS = [
    ("left_arch", "left_arch", None, 1),
    ("hideout", "hideout", None, 1),
    ("core_basin", "core_basin", None, 1),
    ("scanner", "scanner", None, 1),
    ("relay_lower", "relay_stone", (1128, 735), 0.68),
    ("relay_upper", "relay_stone", (1370, 613), 0.55),
    ("satellite", "satellite", None, 1),
]


def registered_visual(name, source):
    """Keep the authored geometry and colour masses; register the HD paint by its opaque bounds."""
    size = (source.width * DENSITY, source.height * DENSITY)
    base = source.resize(size, Image.Resampling.LANCZOS)
    paint = Image.open(PRODUCTION / "enhanced" / (name + ".png")).convert("RGBA")
    def bounds(im):
        return im.getchannel("A").point(lambda x: 255 if x >= 128 else 0).getbbox()
    left, top, right, bottom = bounds(base)
    paint = paint.crop(bounds(paint)).resize((right-left, bottom-top), Image.Resampling.LANCZOS)
    registered = Image.new("RGBA", size)
    registered.paste(paint, (left, top))
    original = np.asarray(base, dtype=np.float32)
    aligned = np.asarray(registered, dtype=np.float32)
    # Trust local detail only where the render agrees with the source material.
    agreement = np.exp(-np.mean(np.abs(original[:,:,:3] - aligned[:,:,:3]), axis=2) / 23)
    weight = (agreement * aligned[:,:,3] / 255 * 0.8)[:,:,None]
    rgb = original[:,:,:3] + weight * (aligned[:,:,:3] - original[:,:,:3])
    result = np.asarray(base).copy()
    result[:,:,:3] = np.clip(rgb, 0, 255).astype(np.uint8)
    result[result[:,:,3] < 4] = 0
    return Image.fromarray(result)


def walk_mask(visual, origin, rim):
    mask = np.asarray(visual.getchannel("A")) >= 128
    # A hard structure supports units along its entire visible silhouette.
    if not rim:
        return Image.fromarray(mask.astype(np.uint8) * 255)
    x = origin[0] + (np.arange(visual.width) + 0.5) / DENSITY
    y = origin[1] + (np.arange(visual.height) + 0.5) / DENSITY
    xs, ys = zip(*rim)
    active = (x >= xs[0]) & (x <= xs[-1])
    mask[:,active] &= y[:,None] >= np.interp(x[active], xs, ys)
    return Image.fromarray(mask.astype(np.uint8) * 255)


def meta(path, template):
    target = Path(str(path) + ".meta")
    if target.exists():
        return
    lines = template.read_text(encoding="utf-8").splitlines()
    guid = uuid5(NAMESPACE_URL, path.relative_to(ROOT).as_posix()).hex
    lines[1] = "guid: " + guid
    target.write_text("\n".join(lines) + "\n", encoding="utf-8")


def build():
    arena_dir = RESOURCES / "BattleArenas"
    arena_dir.mkdir(exist_ok=True)
    ART.mkdir(exist_ok=True)
    template_dir = ART.parent / "City"
    meta(ART, template_dir.with_suffix(".meta"))
    meta(arena_dir, template_dir.with_suffix(".meta"))
    visuals = {}
    for name, (origin, rim) in FRAGMENTS.items():
        source = Image.open(PRODUCTION / "source_crops" / (name + ".png")).convert("RGBA")
        visual = registered_visual(name, source)
        for suffix, image in [("visual", visual), ("mask", walk_mask(visual, origin, rim))]:
            path = ART / f"hunter_{name}_{suffix}.png"
            image.save(path)
            meta(path, template_dir / f"city_section_01_{suffix}.png.meta")
        visuals[name] = visual

    scene = Image.new("RGBA", (2048, 1152))
    surfaces = []
    with (PRODUCTION / "pieces.csv").open("w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f)
        writer.writerow(("instance","resource","source_x","source_y","centre_x","centre_y","scale","sorting_order",
                         "world_x","world_y","world_scale"))
        for order,(instance,name,centre,scale) in enumerate(PLACEMENTS, -9):
            origin = FRAGMENTS[name][0]
            visual = visuals[name]
            w,h = visual.width / DENSITY, visual.height / DENSITY
            cx,cy = centre or (origin[0]+w/2, origin[1]+h/2)
            dx,dy = WORLD_OFFSETS.get(instance, (0, 0))
            cx += dx * MASTER_PIXELS_PER_UNIT / WORLD_SCALE
            cy -= dy * MASTER_PIXELS_PER_UNIT / WORLD_SCALE
            world_x = (cx - 1024) / MASTER_PIXELS_PER_UNIT * WORLD_SCALE
            world_y = (576 - cy) / MASTER_PIXELS_PER_UNIT * WORLD_SCALE
            world_scale = PPU * scale * WORLD_SCALE / DENSITY / MASTER_PIXELS_PER_UNIT
            w,h = round(w*scale), round(h*scale)
            scene.alpha_composite(visual.resize((w,h), Image.Resampling.LANCZOS), (round(cx-w/2),round(cy-h/2)))
            writer.writerow((instance,name,*origin,cx,cy,scale,order,world_x,world_y,world_scale))
            path = f"Visuals/Arenas/Hunter/hunter_{name}"
            surfaces.append(f"""  - _instanceId: {instance}
    _visualResourcePath: {path}_visual
    _maskResourcePath: {path}_mask
    _position: {{x: {world_x:.8f}, y: {world_y:.8f}}}
    _scale: {world_scale}
    _sortingOrder: {order}
    _horizontalMotionRange: 0
    _horizontalMotionSpeed: 0""")
    scene.save(PRODUCTION / "hunter_assembled.png")
    asset = arena_dir / "arena.hunter.asset"
    satellite_x, satellite_y = WORLD_OFFSETS["satellite"]
    camera_and_spawns = f"""  _cameraPosition: {{x: 0, y: {0.35 * WORLD_SCALE:g}, z: -10}}
  _cameraSize: {5 * WORLD_SCALE:g}
  _playerSpawn: {{x: {5.65 * WORLD_SCALE + satellite_x:g}, y: {1.68 * WORLD_SCALE + satellite_y:g}}}
  _opponentSpawn: {{x: {-2.30 * WORLD_SCALE:g}, y: {4.10 * WORLD_SCALE:g}}}
  _playerSpawnAlternatives:
  - {{x: -11.6, y: -0.6}}
  - {{x: -3.3, y: -2.3}}
  - {{x: 10.75, y: -4.15}}
  _opponentSpawnAlternatives:
  - {{x: -1.15, y: 6.5}}
"""
    asset.write_text("""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 248eee57d16cedf45979b74acbd707cf, type: 3}
  m_Name: arena.hunter
  m_EditorClassIdentifier:
  _arenaId: arena.hunter
  _displayName:
""" + camera_and_spawns + """  _terrainBlocks: []
  _spriteSurfaces:
""" + "\n".join(surfaces) + """
  _limitZoomOutToSpriteBounds: 0
  _spriteArenaVerticalAnchor: 0
  _spriteArenaVerticalScreenOffset: 0
  _lockCameraAtZoomOutLimit: 1
""", encoding="utf-8")


if __name__ == "__main__":
    build()
