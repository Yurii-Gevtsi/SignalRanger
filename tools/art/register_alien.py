"""Register the full regenerated alien sprite in the raccoon's 500 × 450 portrait frame."""
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
LAYERS = ROOT / "output/imagegen/spaceport_species_study/modular_v2/layers"
SPECIES = ROOT / "Assets/_Game/Content/Resources/Visuals/Species"
FOLDER = SPECIES / "alien"
SEATS = SPECIES.parents[1] / "UI/Generated/Crew"
LANCZOS = Image.Resampling.LANCZOS

def registered_body():
    # One transform of the complete painting. Positions are in the same
    # 500 x 450 portrait space as the original raccoon.
    master = Image.open(ROOT / "art_source/characters/alien/alien_body_master.png").convert("RGBA")
    left, top, right, bottom = master.getchannel("A").point(lambda v: 255 if v >= 128 else 0).getbbox()
    # Preserve the approved painting's aspect ratio within the existing rig.
    pad = 4
    painted = master.crop((left-pad, top-pad, right+pad, bottom+pad))
    scale = min(680/(right-left), 660/(bottom-top))
    fitted = painted.resize((round(painted.width*scale), round(painted.height*scale)), LANCZOS)
    canvas = Image.new("RGBA", (696, 680))
    canvas.alpha_composite(fitted, ((canvas.width-fitted.width)//2, (canvas.height-fitted.height)//2))
    return canvas


def render(pose, seated=False):
    out = Image.new("RGBA", (500,450))
    order = ["idle_far","body_skin","foot_far","foot_near","idle_near"]
    parts = sorted(pose, key=lambda p: order.index(p["id"])) if seated else pose
    for p in parts:
        img = Image.open(SPECIES / p["src"]).convert("RGBA").resize(
            (round(p["width"]),round(p["height"])), LANCZOS)
        x,y=p["x"],p["y"]
        if seated and p["id"].startswith("foot"):
            far = p["id"]=="foot_far"
            x += 15 if far else -5
            y += 7
            img = img.rotate(18 if far else -15, Image.Resampling.BICUBIC, expand=True)
        out.alpha_composite(img,(round(x-img.width/2),round(y-img.height/2)))
    return out


def main():
    rig=json.loads((LAYERS/"poses.json").read_text(encoding="utf-8"))["profiles"]["alien"]
    registered_body().save(FOLDER/"body.png", optimize=True)
    # Keep the body, hands and feet together in idle, and both feet under the
    # same body when aiming. The gameplay weapon and aiming grips stay at their
    # existing independent anchors.
    for parts in rig.values():
        for p in parts:
            if p["id"]=="body_skin":
                p.update(x=295.0, y=233.0, width=348.0, height=340.0)
            elif p["id"] in ("foot_far","foot_near","idle_far","idle_near"):
                p["x"]=round(295+(p["x"]-250)*348/369,2)
                p["y"]=round(233+(p["y"]-213)*340/381,2)
    (FOLDER/"rig.json").write_text(json.dumps(rig)+"\n",encoding="utf-8")
    render(rig["idle_run"]).save(FOLDER/"portrait.png")
    render(rig["idle_run"],True).save(SEATS/"alien_seated.png", optimize=True)


if __name__=="__main__":
    main()
