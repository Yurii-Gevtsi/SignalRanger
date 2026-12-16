"""Package the approved mine art, explicit collision masks, and modular Miner rig."""

import csv
import json
from shutil import copyfile

import numpy as np
from PIL import Image, ImageChops, ImageDraw
from scipy.ndimage import binary_opening, label

from build_salvage import ROOT, RES, import_like, output_folder
from quarry_miner.relief import apply_relief


ARENA_SOURCE = ROOT / "art_source/arenas/quarry_miner/concept_v4"
WIDE_ARENA_SOURCE = ARENA_SOURCE.with_name("concept_v5")
MINER_SOURCE = ROOT / "art_source/characters/quarry_miner/concept_v3"
ARENA_SCALE = 4.5
ARENA_PPU = 256
WORLD_PER_PIXEL = ARENA_SCALE / ARENA_PPU
FLANK_WIDTH = 416
MASTER_SIZE = (2504, 941)

# Artwork coordinates in the open area above the local floor.
INITIAL_SITES = [(-89, 605), (1208, 618), (685, 634)]
RESERVE_SITES = [(452, 537), (1260, 692)]

# The exposed tips of these crystals are removed from the visual and collision
# layers. The large veins painted inside the rock stay visible.
PIT_CRYSTAL_CUTS = [
    [(657, 749), (744, 749), (744, 809), (657, 810)],
    [(917, 749), (990, 749), (990, 808), (917, 810)],
]
# Keep the collision profile already proven for the left ascent. The image
# edit removes these old decoration pixels; these cuts also exclude them from
# the original reference mask used for the walking contour.
APPROVED_LEFT_DECOR_CUTS = [
    [(628, 478), (660, 478), (666, 545), (636, 556)],
    [(448, 690), (481, 696), (482, 776), (451, 775)],
    [(650, 740), (834, 740), (834, 812), (744, 812), (650, 810)],
]

ORE_CART_WIDTH = 64
ORE_CART_HEIGHT = 27
ORE_CART_X = 1572
ORE_CART_FLOOR_SEARCH_Y = 680

# The freight branch opens off the lower right climb. The shallow ledge on the
# near wall gives the player a route back out. Every point describes the same
# boundary in the painted image and in the destructible collision mask.
FREIGHT_APPROACH = [(1330, 677), (1359, 654), (1378, 635), (1397, 635)]
FREIGHT_NEAR_WALL = [(1397, 680), (1422, 680), (1422, 713)]
FREIGHT_FLOOR = [(1430, 710), (1464, 710), (1502, 708), (1573, 705),
                 (1612, 690), (1630, 667)]
FREIGHT_ROOF = [(1622, 636), (1594, 621), (1554, 620), (1510, 627),
                (1475, 628), (1454, 627)]
FREIGHT_ASCENT = [(1454, 611), (1474, 584), (1510, 528), (1560, 454),
                  (1606, 383), (1653, 311), (1695, 242)]
FREIGHT_AIR_LIMIT = [(1329, 632), (1360, 551), (1400, 528), (1450, 483),
                     (1510, 424), (1575, 349), (1630, 276), (1672, 228), (1694, 213)]


def world_point(x, y, width, height):
    return f"{{x: {(x-width/2)*WORLD_PER_PIXEL:g}, y: {(height/2-y)*WORLD_PER_PIXEL:g}}}"


def original_point(x, y, width, height):
    return world_point(x + FLANK_WIDTH, y, width, height)

def source_pixels(points):
    return [(x + FLANK_WIDTH, y) for x, y in points]


def preserve_left_gallery(master):
    core_width, core_height = 1672, MASTER_SIZE[1]
    with Image.open(WIDE_ARENA_SOURCE / "malachite_mine_core_clean.png") as source:
        core = source.convert("RGBA").resize((core_width, core_height), Image.Resampling.LANCZOS)
    blend_width = 900
    left = master.crop((FLANK_WIDTH, 0, FLANK_WIDTH + blend_width, core_height))
    columns = np.interp(np.arange(blend_width), [0, 100, 790, blend_width - 1], [0, 255, 255, 0])
    weight = Image.fromarray(np.broadcast_to(columns.astype(np.uint8), (core_height, blend_width)).copy())
    master.paste(Image.composite(core.crop((0, 0, blend_width, core_height)), left, weight), (FLANK_WIDTH, 0))


def terrain_mask(foreground):
    # Opening strips short decorative lights and their halos from the mask.
    dy, dx = np.ogrid[-9:10, -9:10]
    source = np.asarray(foreground.getchannel("A")) >= 160
    terrain = binary_opening(source, structure=dx*dx + dy*dy <= 9*9)
    rim = 9
    terrain[-rim:, :] = source[-rim:, :]
    terrain[:, :rim] = source[:, :rim]
    terrain[:, -rim:] = source[:, -rim:]
    # Isolated light bulbs and their soft glow do not support a droid.
    groups, _ = label(terrain)
    terrain &= np.bincount(groups.ravel())[groups] >= 500
    return Image.fromarray(terrain.astype(np.uint8) * 255)


def build_arena():
    with Image.open(WIDE_ARENA_SOURCE / "malachite_mine_foreground.png") as source:
        master = source.convert("RGBA").resize(MASTER_SIZE, Image.Resampling.LANCZOS)
    preserve_left_gallery(master)
    alpha = master.getchannel("A").point(lambda value: 0 if value < 18 else value)
    draw = ImageDraw.Draw(alpha)
    for polygon in PIT_CRYSTAL_CUTS:
        draw.polygon(source_pixels(polygon), fill=0)
    edge = (FREIGHT_APPROACH + FREIGHT_NEAR_WALL + FREIGHT_FLOOR + FREIGHT_ROOF + FREIGHT_ASCENT)
    draw.polygon(source_pixels(FREIGHT_AIR_LIMIT + edge[::-1]), fill=0)
    master.putalpha(alpha)
    # Put the light dirt rim inside the resulting stone instead of spanning air.
    rim = Image.new("RGBA", MASTER_SIZE)
    paint = ImageDraw.Draw(rim)
    for path in (FREIGHT_APPROACH, FREIGHT_FLOOR, FREIGHT_ASCENT):
        paint.line(source_pixels([(x, y+3) for x, y in path]), fill=(151, 115, 87, 175), width=3, joint="curve")
    rim.putalpha(ImageChops.multiply(rim.getchannel("A"), alpha))
    master.alpha_composite(rim)
    width, height = master.size
    arena_root = RES / "Visuals/Arenas"
    arena = output_folder(arena_root / "QuarryMiner", arena_root / "Hunter")
    mask = terrain_mask(master)
    with Image.open(ARENA_SOURCE / "malachite_mine_foreground.png") as approved:
        left_mask = terrain_mask(approved.convert("RGBA"))
    for polygon in APPROVED_LEFT_DECOR_CUTS:
        ImageDraw.Draw(left_mask).polygon(polygon, fill=0)
    mask.paste(left_mask.crop((100, 0, 834, height)), (FLANK_WIDTH + 100, 0))
    apply_relief(master, mask, FLANK_WIDTH)
    # The registered paint plate affects color only. Terrain alpha also sets
    # the sprite crop, so even antialiased boundary pixels must keep their alpha.
    with Image.open(ARENA_SOURCE.parent / "finishes/gallery_rock.png") as paint:
        if paint.size != master.size:
            raise ValueError("Gallery paint must match the quarry master canvas.")
        original_alpha = master.getchannel("A")
        master.paste(paint, mask=paint.getchannel("A"))
        master.putalpha(original_alpha)
    rows = []
    entries = []

    def record_surface(name, x, y, art, shape):
        for kind, layer in (("visual", art), ("mask", shape)):
            dest = arena / f"{name}_{kind}.png"
            layer.save(dest)
            import_like(dest, arena_root / f"City/city_section_01_{kind}.png")
        rows.append((name, x, y, art.width, art.height, ARENA_PPU, ARENA_SCALE))
        prefix = f"Visuals/Arenas/QuarryMiner/{name}"
        entries.append(f"""  - _instanceId: quarry_{name}
    _visualResourcePath: {prefix}_visual
    _maskResourcePath: {prefix}_mask
    _position: {world_point(x + art.width/2, y + art.height/2, width, height)}
    _scale: {ARENA_SCALE}
    _sortingOrder: {-4 if name == "ore_cart" else -5}
    _horizontalMotionRange: 0
    _horizontalMotionSpeed: 0""")

    for name, left, right in [
        ("west_flank", 0, 416), ("west", 416, 846), ("central_west", 846, 1251),
        ("central_east", 1251, 1651), ("east", 1651, 2088), ("east_flank", 2088, width),
    ]:
        limits = (left, 0, right, height)
        tile = master.crop(limits)
        bounds = tile.getchannel("A").getbbox()
        x, y, r, b = bounds
        record_surface(name, left+x, y, tile.crop((x, y, r, b)), mask.crop(limits).crop(bounds))

    with Image.open(WIDE_ARENA_SOURCE / "ore_cart.png") as source:
        cart = source.convert("RGBA")
    cart_alpha = cart.getchannel("A").point(lambda value: 0 if value < 25 else value)
    cart.putalpha(cart_alpha)
    cart = cart.crop(cart_alpha.getbbox()).resize((ORE_CART_WIDTH, ORE_CART_HEIGHT), Image.Resampling.LANCZOS)
    cart_mask = cart.getchannel("A").point(lambda value: 255 if value >= 128 else 0)
    x = ORE_CART_X + FLANK_WIDTH
    y = next(y for y in range(ORE_CART_FLOOR_SEARCH_Y, height) if mask.getpixel((x, y)))
    record_surface("ore_cart", x - cart.width//2, y + 1 - cart.height, cart, cart_mask)

    build_data = ROOT / "tools/arena-assets/quarry_miner"
    build_data.mkdir(exist_ok=True)
    with (build_data / "pieces.csv").open("w", newline="", encoding="utf-8") as manifest:
        writer = csv.writer(manifest)
        writer.writerow(("piece_id", "x_px", "y_px", "width_px", "height_px", "ppu", "scale"))
        writer.writerows(rows)

    bg_root = arena_root / "Backgrounds"
    bg_folder = output_folder(bg_root / "QuarryMiner", bg_root / "Salvage")
    background = bg_folder / "malachite_mine.png"
    copyfile(ARENA_SOURCE / "malachite_mine_background.png", background)
    import_like(background, bg_root / "Salvage/ship_graveyard.png")
    depth = bg_folder / "eastern_gallery_depth.png"
    copyfile(ARENA_SOURCE.parent / "finishes" / depth.name, depth)
    import_like(depth, arena_root / "City/city_section_01_visual.png")

    template = RES / "BattleArenas/arena.salvage.asset"
    header = template.read_text(encoding="utf-8").split("  _cameraPosition:")[0]
    target = template.with_name("arena.quarry-miner.asset")
    initial_sites = "\n".join("  - " + original_point(x, y, width, height) for x, y in INITIAL_SITES)
    reserve_sites = "\n".join("  - " + original_point(x, y, width, height) for x, y in RESERVE_SITES)
    target.write_text(header.replace("arena.salvage", "arena.quarry-miner") +
                      f"""  _cameraPosition: {{x: 0, y: 0, z: -10}}
  _cameraSize: {height*WORLD_PER_PIXEL/2:g}
  _playerSpawn: {original_point(824, 782, width, height)}
  _playerSpawnBelowAnchor: 1
  _opponentSpawn: {original_point(1190, 220, width, height)}
  _terrainBlocks: []
  _spriteSurfaces:
""" + "\n".join(entries) + f"""
  _initialMineSites:
{initial_sites}
  _reserveMineSites:
{reserve_sites}
  _limitZoomOutToSpriteBounds: 0
  _spriteArenaVerticalAnchor: 0
  _spriteArenaVerticalScreenOffset: 0
  _lockCameraAtZoomOutLimit: 0
""", encoding="utf-8")
    import_like(target, template)


def build_miner():
    species = RES / "Visuals/Species"
    reference = species / "hunter"
    folder = output_folder(species / "quarry_miner", reference)
    rig_path = folder / "rig.json"
    hunter = json.loads((reference / "rig.json").read_text(encoding="utf-8"))
    # Original crop top-left coordinates in the composite, including clear margins.
    pose = [
        ("foot_far", "foot_right", 672, 1037),
        ("foot_near", "foot_left", 333, 1037),
        ("idle_far", "hand_right", 963, 860),
        ("body_skin", "body", 57, 160),
        ("idle_near", "hand_left", 94, 860),
    ]
    parts = []
    scale = 385 / (1146 - 166)
    for part_id, name, x, y in pose:
        source = MINER_SOURCE / "parts" / (name + ".png")
        dest = folder / ("quarry_miner_" + name + ".png")
        copyfile(source, dest)
        import_like(dest, reference / "hunter_crimson.png")
        with Image.open(source) as image:
            width, height = image.size
        parts.append(dict(id=part_id, src=f"quarry_miner/{dest.name}",
                          x=250+(x+width/2-627)*scale, y=410+(y+height/2-1146)*scale,
                          width=width*scale, height=height*scale, angle=0, pivot=[0.5, 0.5], flipX=False))
    shared_grip = [part for part in hunter["two_handed"] if part["id"] in {"fire_near", "fire_far_tips", "weapon"}]
    rig_path.write_text(json.dumps({"idle_run": parts, "two_handed": parts[:3]+shared_grip+parts[3:4]},
                                   indent=2) + "\n", encoding="utf-8")
    import_like(rig_path, reference / "rig.json")
    portrait = RES / "UI/Generated/Bosses/quarry_miner_portrait.png"
    with Image.open(MINER_SOURCE / "quarry_miner_detached_limbs.png") as composite:
        bounds = composite.getchannel("A").point(lambda a: 255 if a >= 8 else 0).getbbox()
        composite.crop(bounds).save(portrait)
    import_like(portrait, ROOT / "art_source/resources_review/UI/Generated/Bosses/salvage_portrait.png")
    sphere = RES / "UI/Generated/Bosses/SteelTable/spheres/quarry_miner.png"
    with Image.open(ARENA_SOURCE / "malachite_mine_lobby.png") as globe:
        bounds = globe.getchannel("A").point(lambda a: 255 if a >= 8 else 0).getbbox()
        cropped = globe.crop(bounds)
        cropped.thumbnail((520, 520), Image.Resampling.LANCZOS)
        cropped.save(sphere)
    import_like(sphere, sphere.with_name("hunter.png"))


if __name__ == "__main__":
    build_arena()
    build_miner()
