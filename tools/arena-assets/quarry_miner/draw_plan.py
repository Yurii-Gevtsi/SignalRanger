"""Draw an equal-scale engineering section directly from the imported arena masks."""
import csv
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[3]
ARENA = ROOT / "Assets/_Game/Content/Resources/Visuals/Arenas/QuarryMiner"
OUT = ROOT / "Captures/quarry-miner/rope-junctions"
UNIT = 4.5 / 256
INK, AIR, STONE = "#e7efef", "#15242b", "#50616a"
GOLD, BLUE = "#ffc872", "#77dcd0"


def font(size, bold=False):
    for name in (("segoeuib.ttf" if bold else "segoeui.ttf"),
                 ("DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf")):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default(size=size)


def draw():
    m = Image.new("L",(2504,941))
    with Path(__file__).with_name("pieces.csv").open(encoding="utf-8") as source:
        for row in csv.DictReader(source):
            with Image.open(ARENA / (row["piece_id"] + "_mask.png")) as tile:
                m.paste(tile, (int(row["x_px"]),int(row["y_px"])),tile)
    base = Image.new("RGB", m.size, AIR)
    base.paste("#81939a", (0,0,*m.size),m)
    base.paste(STONE,(0,0,*m.size),m.filter(ImageFilter.MinFilter(5)))
    page = Image.new("RGB",(1680,1220),"#101b20")
    pen = ImageDraw.Draw(page)
    def label(pos,text,size=20,color=INK,bold=False):
        pen.text(pos,text,font=font(size,bold),fill=color,anchor="lm")
    def panel(box, at, scale):
        x0,y0,x1,y1=box
        view=base.crop((x0+416,y0,x1+416,y1))
        w,h=round(view.width*scale),round(view.height*scale)
        page.paste(view.resize((w,h),Image.Resampling.LANCZOS),at)
        pen.rectangle((at[0],at[1],at[0]+w,at[1]+h),outline="#43535b")
        def project(x,y):
            return round(at[0]+(x-x0)*scale), round(at[1]+(y-y0)*scale)
        return project
    def rope(project, origin, anchor, landing):
        a,h,b = [project(*pt) for pt in (origin, anchor, landing)]
        pen.line((a,h),fill=GOLD,width=3)
        x,y = h
        pen.rectangle((x-5,y-5,x+5,y+5),fill=GOLD)
        x,y = a
        pen.ellipse((x-6,y-6,x+6,y+6),fill=GOLD)
        x,y = b
        pen.line((x-8,y-4,x,y+1,x+8,y-4),fill=BLUE,width=4)

    label((45,42),"Малахітова шахта",38,bold=True)
    label((46,81),"Поперечний розріз за бойовою маскою   /   довжина й висота в одному масштабі",21)
    label((1200,81),"Розміри в од. гри  ·  боєць заввишки 0,95",19,BLUE)
    p=panel((-205,139,1895,855),(42,113),.753)
    for x,y,name in ((-75,549,"Західна розвилка"),(792,754,"Старт"),(1178,203,"Мінер"),(1500,676,"Вантажна печера")):
        xx,yy=p(x,y)
        pen.text((xx,yy),name,font=font(17,True),fill=INK,stroke_width=3,stroke_fill=AIR,anchor="mm")
    for x,y,letter in ((606,471,"А"),(1587,491,"Б"),(915,293,"В")):
        xx,yy=p(x,y)
        pen.ellipse((xx-13,yy-13,xx+13,yy+13),fill=BLUE)
        pen.text((xx,yy),letter,font=font(16,True),fill="#12252c",anchor="mm")
    # The ruler runs along the same projection as the collision grid.
    x,y=p(-165,818); width=round(2*.753/UNIT)
    pen.line((x,y,x+width,y),fill=INK,width=3)
    for xx in (x,x+width): pen.line((xx,y-5,xx,y+5),fill=INK,width=2)
    label((x+width+9,y),"2 од.",16)
    label((44,699),"А   З центральної камери",25,BLUE,True)
    label((590,699),"Б   На центральний острів",25,BLUE,True)
    label((1134,699),"Б   Через вантажну штольню",25,BLUE,True)
    pa=panel((483,337,753,575),(42,730),1.84)
    pb=panel((1363,280,1633,548),(588,730),1.61)
    pc=panel((1566,250,1866,513),(1134,730),1.64)
    rope(pa,(628,528),(628,368),(682,441))
    rope(pb,(1546,496),(1546,320),(1478,377))
    rope(pc,(1828,465),(1806,284),(1785,363))
    def rise(y0, y1):
        return f"+{(y0-y1)*UNIT:.2f} од.".replace(".", ",", 1)
    label((44,1187),f"{rise(555,441)}   З камери на праву полицю",17)
    label((590,1187),f"{rise(523,377)}   Під карниз і ліворуч на острів",17)
    label((1134,1187),f"{rise(492,363)}   З вибою на верхню галерею",17)
    label((44,665),"●  Старт зачепу     ■  Стеля для гака",17,GOLD)
    label((422,665),"⌄  Полиця приземлення",17,BLUE)
    return page


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    draw().save(OUT / "relief-plan.png")

