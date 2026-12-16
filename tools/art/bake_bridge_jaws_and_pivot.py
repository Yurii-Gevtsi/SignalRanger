"""Bake the bridge's painted face-on turn and moving jaw inserts."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter, label, map_coordinates

from bake_bridge_inbetweens import ART, SOURCE_ART, flow, premultiplied, sample, save_atlas


KEYS = Path(__file__).parent / "sources" / "bridge"
SPECIES = ART.parents[2] / "Visuals" / "Species"
TEMPLATE = SOURCE_ART / "dragon_turn_poses.png.meta"


def atlas(name, frames, columns):
    w, h = frames[0].size
    sheet = Image.new("RGBA", (columns*w, len(frames)//columns*h))
    for i, frame in enumerate(frames):
        sheet.paste(frame, (i % columns*w, i//columns*h))
    save_atlas(sheet, name + "_poses", TEMPLATE)


def face_turn():
    # Each horizontal band is a monotone correspondence. Horns can change
    # their lean without folding triangles over an ear or duplicating an eye.
    bands = [
        (0, [5,24,54,86], [8,27,73,92]),
        (5, [3,16,25,41,54,68,82,90], [4,15,27,39,61,73,85,96]),
        (10,[2,22,28,45,55,73,78,92], [2,20,27,43,57,73,80,98]),
        (17,[2.5,25,30,48,64,75,79,93], [.8,23,26,44,56,74,77,99]),
        (30,[9,16,39,68,83,89], [5,11,24,50,76,95]),
        (40,[5,40,54,61,68,75,81,85,91], [4,24,35,43,50,57,65,76,96]),
        (51,[1,57,66,79,92,95,99.8], [.5,32,40,50,60,68,99.5]),
        (64,[.5,45,48,56,72,76,81,88,94,98.5], [1,22,27,35,45,50,55,65,78,99]),
        (72,[3,52,76,89,95], [4,31,50,69,96]),
        (86,[13,49,86], [15,50,85]), (100,[50],[50])
    ]
    w,h = 256,260
    keys = [Image.open(path).convert("RGBA").resize((w,h),Image.Resampling.LANCZOS)
            for path in (SPECIES/"dragon/body.png", KEYS/"dragon_face.png")]
    half = keys[1].crop((0,0,w//2,h))
    keys[1].paste(half.transpose(Image.Transpose.FLIP_LEFT_RIGHT),(w//2,0))
    row = np.arange(w)
    guides = [np.interp(row,np.r_[0,b,100]*(w-1)/100,np.r_[0,a,100]*(w-1)/100) for _,a,b in bands]
    heights = [y*(h-1)/100 for y,_,_ in bands]
    neutral_x = np.column_stack([np.interp(np.arange(h),heights,c) for c in np.array(guides).T])
    rows,cols = np.indices((h,w),dtype=float)
    def remap(rgba, columns):
        return np.stack([map_coordinates(c,(rows,columns),order=1,mode="nearest")
                         for c in rgba.transpose(2,0,1)],axis=2)
    # Solve only the residual changes in light, lid height and silhouette in
    # a common coordinate system. Both final keys remain the actual paintings.
    a,b = remap(premultiplied(keys[0]),neutral_x),premultiplied(keys[1])
    forward,back = flow(a,b),flow(b,a)
    frames = []
    for t in np.linspace(0,1,32):
        current_x = neutral_x*(1-t)+cols*t
        lookup = np.array([np.interp(row,line,row) for line in current_x])
        surface = premultiplied(sample(a,b,forward,back,t))
        # The far cheek emerges from behind the raised snout. Its frontal
        # painting supplies this newly visible surface instead of stretching
        # the old outline and second fang across it.
        cheek = np.clip((cols/w-.51)/.12,0,1)*np.clip((rows/h-.40)/.08,0,1)*np.clip((.86-rows/h)/.08,0,1)
        reveal = min(1,t/.22)
        cheek = (cheek*reveal*reveal*(3-2*reveal))[:,:,None]
        pixels = remap(surface*(1-cheek) + b*cheek,lookup)
        pixels[:,:,:3] /= np.maximum(pixels[:,:,3:],1/255)
        frames.append(Image.fromarray(np.uint8(np.clip(pixels,0,1)*255+.5)))
    frames[0],frames[-1] = keys
    atlas("dragon_front",frames,8)


def dragon_jaw():
    rest = Image.open(SPECIES/"dragon/body.png").convert("RGBA")
    opened = np.asarray(Image.open(KEYS/"dragon_jaw.png").convert("RGBA"))
    box = (305,425,738,670)
    x0,y0,x1,y1 = box
    y,x = np.mgrid[y0:y1,x0:x1]
    # Upper lip is fixed. The throat and tongue unfold below it as the lower jaw drops.
    red,green,blue,alpha = opened.astype(float).transpose(2,0,1)
    pigment = (red>1.12*blue) & (red>1.22*green) & (alpha>235)
    pigment[:447] = pigment[670:] = False
    labels,_ = label(pigment)
    cavity = labels == labels[590,520]
    columns = np.flatnonzero(cavity.any(axis=0))
    top = np.array([np.flatnonzero(cavity[:,i])[0] for i in columns])
    bottom = np.array([np.flatnonzero(cavity[:,i])[-1] for i in columns])
    upper = np.interp(x,columns,gaussian_filter(top.astype(float),1))
    lower = np.interp(x,columns,gaussian_filter(bottom.astype(float),1))
    tattoo = Image.new("L",rest.size)
    draw = ImageDraw.Draw(tattoo)
    for tooth in [[(350,469),(424,496),(390,559),(377,548),(360,515)],
                  [(646,486),(697,462),(687,509),(657,548),(652,510)]]:
        draw.polygon(tooth,fill=255)
    teeth = np.asarray(tattoo.filter(ImageFilter.GaussianBlur(1)).crop(box))/255
    base = np.asarray(rest)
    frames = []
    for t in np.linspace(0,1,16):
        gap = np.maximum(0,lower-upper)*t
        inside = y < upper+gap
        throat_y = upper+(y-upper)/max(.001,t)
        chin_y = y+(lower-upper-gap)*np.exp(-np.maximum(0,y-upper-gap)/190)
        throat = np.stack([map_coordinates(c,(throat_y,x),order=1,mode="nearest") for c in opened.transpose(2,0,1)],axis=2)
        chin = np.stack([map_coordinates(c,(chin_y,x),order=1,mode="nearest") for c in opened.transpose(2,0,1)],axis=2)
        result = np.where(inside[:,:,None],throat,chin)
        influence = (1-teeth)*np.clip((y-upper+1)/3,0,1)*np.clip((x-326)/8,0,1)*np.clip((718-x)/8,0,1)
        fixed = base[y0:y1,x0:x1]
        influence *= np.clip((upper+gap+13-y)/10,0,1)
        influence *= np.clip((y1-y)/16,0,1)*np.clip((x-columns[0])/5,0,1)*np.clip((columns[-1]-x)/5,0,1)
        result = fixed + min(1,t*6)*influence[:,:,None]*(result.astype(float)-fixed)
        frames.append(Image.fromarray(result.round().astype(np.uint8)).resize((260,148),Image.Resampling.LANCZOS))
    atlas("dragon_jaw",frames,4)


def golem_sip():
    rest = Image.open(SPECIES/"golem/body.png").convert("RGBA")
    key = Image.open(SOURCE_ART/"golem_mouth_0.png").convert("RGBA").resize(rest.size,Image.Resampling.LANCZOS)
    box = (199,230,432,334)
    # Keep the existing stone cuts and move the edges of their actual seam apart.
    # The pre-painted key supplies the molten interior between those edges.
    y,x = np.mgrid[230:334,199:432]
    xs = [215,224,240,260,277,296,322,344,365,382,392,398]
    seam = np.interp(x,xs,[300,295,285,269,273,278,264,269,274,264,256,247])
    u = np.clip((x-215)/(398-215),0,1)
    aperture = np.maximum(0,np.sin(np.pi*u))**.72
    donor_x = 298+82*u
    donor_top = np.interp(donor_x,[298,312,320,341,362,380],[264,267,265,257,258,261])
    donor_bottom = np.interp(donor_x,[298,312,320,341,362,380],[268,273,273,270,272,271])
    original,paint = np.asarray(rest),np.asarray(key)
    frames = []
    for t in np.linspace(0,1,16):
        upper,lower = seam-3*t*aperture,seam+11*t*aperture
        phase = np.clip((y-upper)/np.maximum(.001,lower-upper),0,1)
        donor_y = donor_top+phase*(donor_bottom-donor_top)
        rock_y = np.where(y<upper,y+seam-upper,y-(lower-seam))
        rock_y = y+(rock_y-y)*np.clip((36-abs(y-seam))/16,0,1)
        stone = np.stack([map_coordinates(c,(rock_y,x),order=1,mode="nearest") for c in original.transpose(2,0,1)],axis=2)
        lava = np.stack([map_coordinates(c,(donor_y,donor_x),order=1,mode="nearest") for c in paint.transpose(2,0,1)],axis=2)
        edge = np.clip(np.minimum(y-upper,lower-y),0,1)
        shade = .38+.62*u
        lava[:,:,:3] = np.uint8(lava[:,:,:3]*shade[:,:,None])
        frame = stone*(1-edge[:,:,None])+lava*edge[:,:,None]
        frames.append(Image.fromarray(frame.round().astype(np.uint8)))
    atlas("golem_sip",frames,4)


if __name__ == "__main__":
    face_turn()
    dragon_jaw()
    golem_sip()
