from pathlib import Path
root=Path("Assets/_Game/Content/Resources/Visuals/Species")
for name in ("raccoon","alien","golem","robot","dragon","raccoon_dungeon"):
    for part in ("body","foot","idle_near","idle_far","fire_near","fire_far_tips"):
        asset=root/name/(part+".png")
        assert asset.is_file(), asset
