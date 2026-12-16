"""Build the playable dock and Salvager sprites from the approved RGBA masters."""
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5
import re
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RES = ROOT / "Assets/_Game/Content/Resources"
SOURCE = ROOT / "art_source/characters/salvage"


def import_like(path, template, ppu=None):
    settings = Path(str(template) + ".meta").read_text(encoding="utf-8")
    guid = uuid5(NAMESPACE_URL, path.relative_to(ROOT).as_posix()).hex
    settings = re.sub(r"(?m)^guid: \w+", "guid: " + guid, settings)
    if ppu:
        settings = re.sub(r"spritePixelsToUnits: \d+", f"spritePixelsToUnits: {ppu}", settings)
    Path(str(path) + ".meta").write_text(settings, encoding="utf-8")


def output_folder(path, template):
    path.mkdir(exist_ok=True)
    import_like(path, template)
    return path


def build():
    master = Image.open(ROOT / "art_source/arenas/salvage/concept_v4/layout_master.png")
    arena = output_folder(RES / "Visuals/Arenas/Salvage", RES / "Visuals/Arenas/Hunter")
    city = arena.parent / "City"
    pieces = {
        "hinge": (0, 0, 290, 1152),
        "upper_deck": (290, 0, 1332, 760),
        "lower_deck": (290, 760, 1110, 1152),
        "scrap_steps": (1110, 760, 1332, 1152),
        "reclaimer": (1332, 0, 2048, 1152),
    }
    entries = []
    for name, box in pieces.items():
        tile = master.crop(box)
        l, t, r, b = tile.getchannel("A").getbbox()
        tile = tile.crop((l, t, r, b))
        cx, cy = box[0] + (l+r)/2, box[1] + (t+b)/2
        for kind, image in (("visual", tile), ("mask", tile.getchannel("A").point(lambda a: 255 if a >= 128 else 0))):
            path = arena / f"{name}_{kind}.png"
            image.save(path)
            import_like(path, city / f"city_section_01_{kind}.png")
        prefix = f"Visuals/Arenas/Salvage/{name}"
        entries.append(f"""  - _instanceId: {name}
    _visualResourcePath: {prefix}_visual
    _maskResourcePath: {prefix}_mask
    _position: {{x: {(cx-1024)/64:g}, y: {(576-cy)/64:g}}}
    _scale: 4
    _sortingOrder: -5
    _horizontalMotionRange: 0
    _horizontalMotionSpeed: 0""")
    hunter = RES / "BattleArenas/arena.hunter.asset"
    header, remainder = hunter.read_text(encoding="utf-8").split("  _cameraPosition:")
    tail = remainder[remainder.index("  _limitZoomOutToSpriteBounds:"):]
    target = hunter.with_name("arena.salvage.asset")
    target.write_text(header.replace("arena.hunter", "arena.salvage") +
                      "  _cameraPosition: {x: 0, y: 4.125, z: -10}\n  _cameraSize: 10\n"
                      "  _playerSpawn: {x: 8.53, y: -0.7}\n  _opponentSpawn: {x: 1.625, y: 0.9}\n"
                      "  _terrainBlocks: []\n  _spriteSurfaces:\n" + "\n".join(entries) + "\n" + tail, encoding="utf-8")
    import_like(target, hunter)

    characters = RES / "Visuals/Characters"
    folder = output_folder(characters / "Salvage", characters / "Hunter")
    walk = output_folder(folder / "Walk", characters / "Hunter")
    source_art = ROOT / "art_source/resources_review"
    sample = source_art / "Visuals/Characters/Hunter/hunter_track_00.png"
    strip = Image.open(SOURCE / "rounded_v1/rounded_walk_3x1.png")
    for i in range(3):
        frame = strip.crop((960*i, 0, 960*(i+1), 320))
        path = walk / f"salvage_walk_{i:02}.png"
        frame.save(path)
        import_like(path, sample, 280)
        if i == 0:
            portrait = source_art / "UI/Generated/Bosses/salvage_portrait.png"
            frame.crop(frame.getbbox()).save(portrait)
            import_like(portrait, portrait.with_name("hunter_tracker.png"))
    larva = Image.open(SOURCE / "larvae/colors/tangerine.png")
    larva = larva.crop(larva.getbbox())
    path = folder / "tangerine.png"
    larva.save(path)
    import_like(path, sample, round(larva.width / 0.93))


if __name__ == "__main__":
    build()
