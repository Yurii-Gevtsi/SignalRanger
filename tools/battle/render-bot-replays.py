"""Render telemetry exported by the Unity bot scenario tests as review GIFs."""
import argparse
import json
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps

WIDTH, HEIGHT = 560, 315
SCALE = 30
COLORS = {"mine": "#ddac51", "charge": "#f38255", "cover": "#b8c9ce", "node": "#97bdcf",
          "grounder": "#86a9d5", "field": "#7ebbd4", "target": "#faad71"}
ROOT = Path(__file__).resolve().parents[2]

def sprite(path, size):
    with Image.open(path) as image:
        cut = image.convert("RGBA")
        cut = cut.crop(cut.getchannel("A").getbbox())
        cut.thumbnail(size, Image.Resampling.LANCZOS)
        return cut

def point(v):
    return round(WIDTH / 2 + v["x"] * SCALE), round(HEIGHT - 74 - v["y"] * SCALE)

def dot(d, pos, radius, color, fill=True):
    x, y = pos
    bounds = (x-radius,y-radius,x+radius,y+radius)
    d.ellipse(bounds, fill=color if fill else None, outline=color, width=2)

def render(path, folder):
    replay = json.loads(path.read_text(encoding="utf-8"))
    frames = replay["frames"]
    if not frames:
        raise ValueError(f"Empty recording {path}")
    terrain = Image.new("RGB", (WIDTH, HEIGHT), "#15212c")
    bg = ImageDraw.Draw(terrain)
    for v in replay["terrain"]:
        x,y = point(v)
        bg.rectangle((x-2,y-2,x+2,y+2), fill="#465962")
    markers, images, flashes = [], [], []
    art = ROOT / "Assets/_Game/Art/Characters"
    enemy = sprite(art / "RaidSigma/heavy/locomotion_01.png", (42,32))
    ally = sprite(art / "Droid/droid_no_platform.png", (36,29))
    icon = ROOT / "Assets/_Game/Content/Resources/UI/Weapons" / (replay["icon"]+".png")
    weapon = sprite(icon, (25,16)) if icon.exists() else None
    for frame in frames:
        t = frame["at"]
        for mark in frame["marks"]:
            kind = mark["kind"]
            p = point(mark["position"])
            if kind == "crater":
                dot(bg,p,max(2,round(SCALE*mark["radius"])), "#15212c")
                markers = [(k, pos) for k,pos in markers if k not in ("charge","target") or math.dist(pos,p)>SCALE*mark["radius"]]
            elif kind in COLORS:
                markers.append((kind,p))
            else:
                flashes.append((t,kind,p,point(mark["end"])))
        im = terrain.copy()
        d = ImageDraw.Draw(im)
        nodes = []
        for kind,p in markers:
            if kind == "cover": d.line((p[0],p[1]-23,p[0],p[1]+23),fill=COLORS[kind],width=5)
            elif kind == "field": dot(d,p,43,COLORS[kind],False)
            elif kind == "target":
                dot(d,p,12,COLORS[kind],False)
                d.line((p[0]-16,p[1],p[0]+16,p[1]),fill=COLORS[kind])
            else:
                dot(d,p,5,COLORS[kind])
                if kind == "node": nodes.append(p)
        for a,b in zip(nodes,nodes[1:]):
            if math.dist(a,b)<=5.4*SCALE: d.line((*a,*b),fill="#9fe6f3",width=2)
        for u in frame["units"]:
            if u["hp"] <= 0: continue
            x,y = point(u["p"])
            body = ally if u["team"] == frames[0]["units"][0]["team"] else enemy
            if u["facing"] < 0: body = ImageOps.mirror(body)
            im.paste(body,(x-body.width//2,y+13-body.height),body)
            d.text((x-10,y-body.height-2),str(u["hp"]), fill="#f0f3ec")
            if u["active"] and frame["phase"] in ("Aiming","Firing"):
                a=frame["aim"]
                if frame["tether"]: d.line((x,y,*point(frame["anchor"])),fill="#9cdadf",width=2)
                if weapon and (a["x"] or a["y"]):
                    angle=math.degrees(math.atan2(a["y"],abs(a["x"])))
                    held=weapon.rotate(angle,Image.Resampling.BICUBIC,expand=True)
                    if a["x"]<0: held=ImageOps.mirror(held)
                    im.paste(held,(round(x+8*a["x"]-held.width/2),round(y-6-8*a["y"]-held.height/2)),held)
        for p in frame["shots"]:
            pos=point(p)
            dot(d,pos,4,"#ffdd8e")
            if frame["cargo"]: d.rectangle((pos[0]-4,pos[1]+5,pos[0]+4,pos[1]+11),fill="#dfaa65")
        for p in frame.get("flames", []):
            x,y = point(p)
            d.ellipse((x-3,y-5,x+3,y), fill="#e66836")
            d.ellipse((x-1,y-3,x+1,y), fill="#ffd683")
        flashes = [m for m in flashes if t-m[0] < 0.4]
        for at,kind,p,end in flashes:
            if kind=="beam": d.line((*p,*end),fill="#ffa75b",width=3)
            else: dot(d,p,round(6+20*(t-at)),"#95dca8" if kind=="repair" else "#ffc06b",False)
        d.rectangle((0,0,WIDTH,34),fill="#101922")
        d.text((12,10),replay["id"],fill="#faf2db")
        d.text((WIDTH-158,10), f"{frame['phase']}    {t:.1f} s", fill="#c0d2d7")
        images.append(im.convert("P",palette=Image.Palette.ADAPTIVE,colors=96))
    dest=folder/(replay["id"]+".gif")
    images[0].save(dest,save_all=True,append_images=images[1:],duration=[85]*(len(images)-1)+[700],loop=0,disposal=2)
    with Image.open(dest) as saved:
        if saved.n_frames < 2: raise ValueError(f"Static replay {dest}")

if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("traces",type=Path)
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    args.output.mkdir(exist_ok=True,parents=True)
    for path in sorted(args.traces.glob("*.json")): render(path,args.output)
