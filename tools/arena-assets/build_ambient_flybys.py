"""Draw the original flyby silhouettes into one RGBA atlas."""
from pathlib import Path
from PIL import Image, ImageDraw

CELL_W, CELL_H, SS = 64, 32, 3
atlas = Image.new("RGBA", (CELL_W * 4, CELL_H * 3))

def frame(col, row, paint):
    art = Image.new("RGBA", (CELL_W * SS, CELL_H * SS))
    draw = ImageDraw.Draw(art)
    def polygon(points, color):
        draw.polygon([(x * SS, y * SS) for x, y in points], fill=color)
    def oval(box, color):
        draw.ellipse(tuple(v * SS for v in box), fill=color)
    paint(polygon, oval)
    reduced = art.resize((CELL_W, CELL_H), Image.Resampling.LANCZOS)
    # Keep a transparent gutter against bilinear sampling of neighboring poses.
    atlas.paste(reduced.crop((2, 2, CELL_W - 2, CELL_H - 2)), (col * CELL_W + 2, row * CELL_H + 2))

def bird(poly, oval, wing):
    poly([(24,16),(10,13),(13,19),(7,22),(23,22),(28,20)], "#264975")
    poly([(24,16),(12,14),(16,18),(24,19)], "#51a4c9")
    poly([(27,10),(23,5),(29,6),(32,9),(35,7),(38,10)], "#51c9d2")
    oval((19,7,53,27), "#233b60")
    oval((21,8,52,25), "#39b9c9")
    oval((28,13,52,25), "#ffe0a0")
    poly([(42,12),(47,10),(52,13),(56,14),(58,16),(52,18),(47,18)], "#f0a05a")
    oval((44,11,50,17), "#133755")
    oval((47,12,49,14), "#f7fff0")
    poly([(37,17),(32,21),(27,21),(19,wing+2),(14,wing-1),(17,wing-3),
          (24,wing-2),(32,13)], "#25577e")
    poly([(34,16),(29,19),(25,18),(16,wing-1),(20,wing-2),
          (26,wing),(31,14)], "#55dfd9")
    poly([(36,25),(42,24),(44,26),(40,28),(35,27)], "#5384a2")

def ray(poly, oval, wing):
    poly([(3,25),(14,23),(25,18),(34,14),(42,11),(53,11),(59,14),(61,17),
          (55,21),(46,22),(36,26),(22,24),(9,27)], "#291b52")
    poly([(5,25),(17,22),(25,19),(32,19),(22,23),(13,24)], "#8962dd")
    poly([(58,16),(55,20),(48,20),(38,25),(29,23),(27,21),(35,18)], "#d989e9")
    poly([(53,16),(45,22),(30,26),(21,wing+5),(29,wing+3),(42,15)], "#714acb")
    poly([(54,15),(50,20),(44,21),(34,20),(26,wing+3),(16,wing+1),(10,wing),
          (18,wing-3),(30,wing-2),(41,11),(49,12)], "#45267d")
    poly([(53,14),(49,18),(43,19),(35,18),(25,wing+1),(13,wing),(20,wing-2),
          (31,wing-1),(41,12),(49,13)], "#a467ee")
    poly([(13,wing),(20,wing-2),(29,wing-1),(34,wing+1),(27,wing+1),(20,wing)], "#71f6f2")
    poly([(34,15),(40,13),(52,12),(58,14),(56,16),(48,15),(42,17)], "#ebb4ff")
    oval((51,14,55,17), "#492e6b")
    oval((52,14,55,16), "#ffde7a")
    oval((45,17,47,18), "#70ffff")

def drone(poly, oval, glow):
    poly([(8,17),(17,10),(42,8),(55,12),(60,17),(50,23),(19,23)], "#485569")
    poly([(17,10),(30,6),(42,8),(55,12),(41,15),(18,15)], "#a8b6bb")
    poly([(19,16),(50,16),(56,18),(49,21),(23,21)], "#668494")
    poly([(26,15),(37,15),(39,18),(28,19)], "#e3bf80" if glow else "#a79068")
    poly([(10,16),(4,18),(11,20),(15,18)], "#93b5b9")
    oval((46,13,51,16), "#adcec8")

def meteor(poly, oval):
    poly([(3,16),(22,14),(57,12),(61,16),(57,20),(23,18)], (207,169,108,77))
    poly([(13,16),(38,14),(57,14),(61,16),(57,18),(34,17)], (226,194,125,155))
    oval((53,13,61,19), "#f3dab1")
    oval((57,15,61,17), "#ffebca")

for i, wing in enumerate((8,16,24,16)):
    frame(i, 0, lambda p,o: bird(p,o,wing))
for i, wing in enumerate((7,12,21,12)):
    frame(i, 1, lambda p,o: ray(p,o,wing))
for i in range(2):
    frame(i, 2, lambda p,o: drone(p,o,i==0))
frame(2, 2, meteor)
root=Path(__file__).resolve().parents[2]
atlas.save(root / "Assets/_Game/Content/Resources/Visuals/Arenas/Ambience/flybys.png", optimize=True)
