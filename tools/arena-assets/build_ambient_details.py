"""Extract movable details from the shipped sky plates. Coordinates use a 600px-wide proof."""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps
from scipy.ndimage import gaussian_filter
from skimage.restoration import inpaint_biharmonic

ROOT = Path(__file__).resolve().parents[2] / "Assets/_Game/Content/Resources/Visuals/Arenas"
SOURCE = Path(__file__).resolve().parents[2] / "art_source/resources_review/Visuals/Arenas"
DEST = ROOT / "Ambience"
tiles = []
plans = []


def layer(box, motion, *, anchor=(0, 0), travel=(0, 0), period=8, eclipse=0,
          contour=None, art=None, opacity=1, phase=0, depth=0):
    return box, motion, anchor, travel, period, eclipse, contour, art, opacity, phase, depth


def cut_shape(plate, box, contours):
    scale = plate.width / 600
    crop = plate.crop(tuple(round(v*scale) for v in box)).convert("RGBA")
    mask = Image.new("L", crop.size)
    for points in contours:
        ImageDraw.Draw(mask).polygon([((x-box[0])*scale,(y-box[1])*scale) for x,y in points],fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(.85))
    # Sample sky on all sides of the silhouette, including beyond the sprite crop.
    bounds = tuple(round(v*scale) for v in box)
    pad = 14
    sky = plate.crop((bounds[0]-pad,bounds[1]-pad,bounds[2]+pad,bounds[3]+pad))
    padded = Image.new("L",sky.size)
    padded.paste(mask,(pad,pad))
    erase = padded.filter(ImageFilter.MaxFilter(15))
    preview = sky.resize((sky.width//2,sky.height//2),Image.Resampling.BILINEAR)
    clean = inpaint_biharmonic(np.asarray(preview)/255., np.asarray(erase.resize(preview.size))>4,channel_axis=-1)
    patch = Image.fromarray((clean*255).round().astype("uint8")).resize(sky.size,Image.Resampling.BICUBIC)
    patch.putalpha(erase.filter(ImageFilter.GaussianBlur(1.5)))
    patch = patch.crop((pad,pad,pad+crop.width,pad+crop.height))
    crop.putalpha(mask)
    return patch, crop


def distant_fragment(path, preview_width, polygon, dark, light):
    image = Image.open(SOURCE/path).convert("RGBA")
    mask = Image.new("L", image.size)
    scale = image.width/preview_width
    ImageDraw.Draw(mask).polygon([(x*scale,y*scale) for x,y in polygon],fill=255)
    alpha = np.minimum(np.asarray(mask),np.asarray(image.getchannel("A")))
    toned = ImageOps.colorize(ImageOps.grayscale(image),dark,light).convert("RGBA")
    toned.putalpha(Image.fromarray(alpha))
    toned = toned.crop(toned.getbbox())
    toned.thumbnail((120,125),Image.Resampling.LANCZOS)
    return toned


def restore_quarry_cables(patch, box, scale):
    """Paint both cables across the area erased with the trolley."""
    y, x = np.mgrid[:patch.height, :patch.width] / scale
    pixels = np.asarray(patch).copy()
    for center, slope, color in [(43.8, .85, (92, 87, 148)), (48.1, .79, (97, 88, 148))]:
        distance = y + box[1] - center + (x + box[0] - 499) * slope
        coverage = np.exp(-.5 * (distance / .37)**2)[..., None]
        pixels[..., :3] = np.rint(pixels[..., :3] * (1 - coverage) + np.array(color) * coverage)
    return Image.fromarray(pixels)


def extract(plate, box, ellipse, island):
    """Interpolate the empty sky across a tight selection and unmatte its foreground."""
    scale = plate.width / 600
    left, top, right, bottom = [round(n * scale) for n in box]
    src = np.asarray(plate.crop((left, top, right, bottom)), dtype=float)
    h, w = src.shape[:2]
    y, x = np.mgrid[0:h, 0:w]
    u, v = x / (w-1), y / (h-1)
    # A transfinite interpolation preserves the original colour on all four edges.
    edge = gaussian_filter(src, sigma=(2, 2, 0))
    horizontal = edge[:, :1]*(1-u[..., None]) + edge[:, -1:]*u[..., None]
    vertical = edge[:1]*(1-v[..., None]) + edge[-1:]*v[..., None]
    corners = (src[0, 0]*(1-u[..., None])+src[0, -1]*u[..., None])*(1-v[..., None])
    corners += (src[-1, 0]*(1-u[..., None])+src[-1, -1]*u[..., None])*v[..., None]
    clean = np.clip(horizontal + vertical - corners, 0, 255)
    distance = np.hypot(2*u-1, 2*v-1) if ellipse else np.maximum(abs(2*u-1), abs(2*v-1))
    mask = np.clip((1-distance)*8, 0, 1)
    if island:
        silhouette = Image.new("L", (w,h))
        contour = [(23,76),(26,71),(30,71),(31,68),(39,64),(43,65),(48,68),(50,72),
                   (54,76),(52,84),(51,90),(48,87),(44,98),(41,101),(36,93),(34,89),
                   (33,91),(31,90),(30,95),(26,86)]
        ImageDraw.Draw(silhouette).polygon([((a-box[0])*scale,(b-box[1])*scale) for a,b in contour],fill=255)
        mask = np.array(silhouette.filter(ImageFilter.GaussianBlur(2.5)))/255
    delta = src-clean
    alpha = np.clip(np.max(abs(delta), axis=2)/18, 0, 1)*mask
    def rgba(rgb, alpha):
        return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), alpha*255]).round().astype('uint8'))
    return (rgba(clean, mask), rgba(clean + delta/np.maximum(alpha[..., None], .01), alpha))


def tile(image):
    index = len(tiles)
    tiles.append(image)
    return index


def arena(name, background, clouds, details=(), heights=None):
    plate = Image.open(ROOT / "Backgrounds" / (background+".png")).convert("RGB")
    height = 600 * plate.height / plate.width
    layers = []
    for box, motion, anchor, travel, period, eclipse, contour, art, opacity, phase, depth in details:
        x, y, r, b = box
        patch, sprite = -1, 0
        if art is not None:
            sprite = art
        elif motion == "cover":
            scale = plate.width/600
            crop = plate.crop(tuple(round(v*scale) for v in box)).convert("RGBA")
            yy, xx = np.mgrid[:crop.height,:crop.width]
            crop.putalpha(Image.fromarray(np.uint8(255*np.clip((xx+.5*yy-38*scale)/(5*scale),0,1))))
            sprite = tile(crop)
        elif motion != "light":
            if contour:
                sky,cutout = cut_shape(plate,box,contour)
                if motion == "lift":
                    sky = restore_quarry_cables(sky, box, plate.width / 600)
            else:
                sky,cutout = extract(plate, box, motion == "orbit", name == "forest")
            patch, sprite = tile(sky), tile(cutout)
        layers.append(dict(motion=motion, patch=patch, sprite=sprite, period=period, opacity=opacity, phase=phase, depth=depth,
                           center=dict(x=(x+r)/1200, y=1-(y+b)/(2*height)),
                           size=dict(x=(r-x)/600, y=(b-y)/height),
                           anchor=dict(x=anchor[0]/600, y=1-anchor[1]/height),
                           travel=dict(x=travel[0]/600, y=travel[1]/height),
                           eclipse=eclipse/600, orbitTilt=.50 if name == "laguna" and motion == "orbit" else 0))
    plans.append(dict(arena="arena."+name, clouds=clouds, heights=heights or [.81,.90,.73,.84], layers=layers))


if __name__ == "__main__":
    DEST.mkdir(exist_ok=True)
    yy, xx = np.mgrid[-1:1:31j, -1:1:31j]
    glow = np.exp(-6*np.hypot(xx, yy)) + .42*np.exp(-22*abs(xx)-6*abs(yy)) + .42*np.exp(-22*abs(yy)-6*abs(xx))
    tile(Image.fromarray(np.dstack([np.full_like(glow, 255)]*3+[np.clip(glow*210-2, 0, 255)]).astype('uint8')))
    turret = tile(distant_fragment("Laguna/laguna_section_02_visual.png",360,
        [(52,-1),(215,-1),(215,102),(199,125),(178,139),(169,158),(147,166),
         (128,200),(113,180),(101,168),(86,163),(79,144),(59,132)],"#648caa","#b2d2dc"))
    arm = tile(distant_fragment("Kraken/kraken_left_visual.png",282,
        [(15,0),(135,0),(135,116),(96,147),(77,173),(33,173),(12,144)],"#527f9c","#b8a8be"))
    _, little_island = extract(Image.open(ROOT/"Backgrounds/Forest/forest.png").convert("RGB"),
                               (20,62,56,102), False, True)
    islet = tile(little_island)
    wisp = Image.new("RGBA",(29,9))
    ImageDraw.Draw(wisp).ellipse((2,2,26,6),fill=(235,220,171,235))
    shot = tile(wisp.filter(ImageFilter.GaussianBlur(.6)))
    arena("laguna", "Laguna/laguna_new", 1, [
        layer((508, 38, 544, 73), "orbit", anchor=(412, 104), period=120, eclipse=94),
        layer((47,72,78,108),"still",art=turret,opacity=.81),
        layer((184,65,207,92),"still",art=turret,opacity=.69),
        layer((47,72,51,73.6),"shot",art=shot,travel=(-31,14),period=3.1,opacity=.82),
        layer((184,65,187,66.2),"shot",art=shot,travel=(-24,11),period=4.3,opacity=.72,phase=.52)])
    arena("kraken", "Kraken/kraken", .65, [
        layer((331, 43, 371, 84), "orbit", anchor=(212, 110), period=146, eclipse=87),
        layer((14,172,27,192),"surface",art=arm,period=8.5,opacity=.72,phase=.17),
        layer((31,177,40,192),"surface",art=arm,period=8.5,opacity=.59,phase=.04),
        layer((532,162,545,181),"surface",art=arm,period=11,opacity=.72,phase=.48)])
    arena("vines", "Vines/vines", .62, [
        layer((231, 23, 274, 64), "orbit", anchor=(451, 123), period=170, eclipse=99),
        layer((536,168,553,191),"island",travel=(3,4),depth=.045,period=10,
              contour=[[(538,177),(541,171),(545,170),(548,172),(550,178),(547,183),(544,190),(541,185)]]),
        layer((128,175,146,202),"island",travel=(-4,4),depth=.06,period=13,
              contour=[[(131,185),(134,181),(138,180),(142,182),(143,186),(141,190),(138,195),(137,201),(135,193),(132,191)]])], heights=[.81,.91,.72,.84,.24,.12])
    arena("monument", "Monument/monument", .52, [
        layer((150, 56, 200, 106), "orbit", anchor=(392, 109), period=174, eclipse=82)], heights=[.85,.94,.69,.76,.62])
    arena("robots", "Robots/robots", .43, [
        layer((202, 21, 250, 70), "orbit", anchor=(392, 106), period=156, eclipse=81),
        layer((94,52,134,115),"island",travel=(4,5),period=13,
              contour=[[(97,60),(103,58),(110,59),(110,56),(121,55),(125,60),(125,64),(130,62),(132,66),(130,82),(126,85),(122,98),(120,95),(118,105),(114,109),(112,113),(111,106),(108,97),(105,88),(100,86)]]),
        layer((144,83,168,116),"island",travel=(-3,3),period=9,
              contour=[[(147,88),(153,87),(156,86),(162,89),(161,99),(158,101),(156,109),(154,115),(151,107),(150,101),(147,100)]])], heights=[.9,.79,.86])
    arena("forest", "Forest/forest", .57, [
        layer((20, 62, 56, 102), "island", travel=(1, 5), period=9),
        layer((182,65,209,95),"island",art=islet,travel=(2,6),period=12,opacity=.78,phase=.27),
        layer((311,40,332,64),"island",art=islet,travel=(-2,4),period=15,opacity=.64,phase=.61)],
        heights=[.81,.94,.74,.85,.71,.80,.60,.65])
    arena("grib", "Grib/grib_new", .17, [
        layer((502, 25, 535, 57), "orbit", anchor=(413, 122), period=150, eclipse=102),
        layer((68, 56, 88, 75), "light", period=4.6),
        layer((288, 52, 303, 67), "light", period=6.1),
        layer((174,139,260,208),"island",travel=(3,4),depth=.035,period=15,
              contour=[[(175,164),(191,157),(203,159),(204,148),(215,142),(222,143),(230,150),(233,157),(239,154),(256,163),(252,168),(247,171),(243,181),(239,172),(232,183),(226,197),(222,188),(218,207),(216,187),(211,201),(206,196),(202,184),(198,178),(194,190),(191,177),(187,184),(183,173),(179,173)]])])
    arena("salvage", "Salvage/ship_graveyard", .25, [
        layer((137, 23, 177, 49), "bob", travel=(13, 2), period=18),
        layer((183,69,301,103),"tow",travel=(-436,4),period=34,phase=.20,anchor=(354,85),
              contour=[[(184,87),(210,79),(212,78),(216,78),(217,74),(220,74),(220,71),(222,71),(222,76),(226,78),(229,82),(234,84),(230,86),(212,85),(209,82)],
                       [(228,84),(269,82),(268,83),(230,85),(260,93),(259,94)],
                       [(259,94),(267,82),(285,80),(296,81),(292,86),(288,89),(286,94),(284,100)]]),
        layer((294,52,435,109),"cover")])
    arena("bones", "Bones/bones", .65)
    arena("hunter", "Hunter/cloud_fleet", .72, heights=[.83,.94,.71,.80,.19,.09])
    arena("quarry-miner", "QuarryMiner/malachite_mine", .36, [
        layer((63, 153, 81, 171), "light", period=4.7),
        layer((438, 180, 456, 198), "light", period=6.8),
        layer((490,34,509,73),"lift",travel=(24,19),period=18,
              contour=[[(497,45),(499,44),(502,46),(500,49),(500,55),(506,61),(507,71),(492,71),(492,61),(498,55),(498,49)]])],
        heights=[.95,.90,.96])
    arena("city", "City/city", .48, [
        layer((76, 40, 87, 51), "light", period=2.9),
        layer((300, 41, 311, 52), "light", period=4.2),
        layer((548, 61, 557, 70), "light", period=3.5)], heights=[.93,.85,.90])
    # Transparent gutters prevent filtering between unrelated detail rectangles.
    positions, x, y, row = [], 2, 2, 0
    for im in tiles:
        if x+im.width+2 > 512:
            x, y, row = 2, y+row+4, 0
        positions.append((x,y))
        x += im.width+4
        row = max(row, im.height)
    height = (y+row+5)//4*4
    atlas = Image.new("RGBA", (512, height))
    rects = []
    for im, (x,y) in zip(tiles, positions):
        atlas.paste(im, (x,y))
        rects.append(dict(x=x,y=height-y-im.height,width=im.width,height=im.height))
    atlas.save(DEST/"details.png", optimize=True)
    (DEST/"catalog.json").write_text(json.dumps(dict(rects=rects, plans=plans),indent=2)+"\n",encoding="utf-8")
