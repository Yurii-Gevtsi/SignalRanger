"""Package the approved D4 master without regenerating its stationary artwork.

Run without --install to inspect the package before touching Unity assets.
The four authored cut lines are source-art geometry; all poses share those layers.
"""
from pathlib import Path
import argparse
import hashlib
import json
import math
import re
import shutil

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation, label, map_coordinates

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'output/imagegen/droid4/droid4_thrusters_04_small_nozzles.png'
OUT = ROOT / 'output/imagegen/droid4/production'
ART = ROOT / 'Assets/_Game/Art/Characters/Droid04'
UI = ROOT / 'Assets/_Game/Content/Resources/UI/Generated/Droids'
PREFAB = ROOT / 'Assets/_Game/Content/Resources/Visuals/Characters/DroidRig04.prefab'
SIZE = (768, 655)
SCALE, OX, OY = .5, 22, 92

# Clockwise cut lines follow the joint silhouettes, retaining the hull sockets.
NEAR_LEFT = [(0,430),(335,430),(335,492),(370,510),(384,539),
             (406,555),(432,565),(450,586),(454,615),(446,649),
             (427,672),(407,685),(410,780),(410,1086),(0,1086)]
FAR_LEFT = [(414,690),(460,690),(481,710),(509,725),(543,730),
            (565,744),(590,752),(640,752),(640,1086),(410,1086)]
POLYGONS = [NEAR_LEFT, [(1448-x,y) for x,y in NEAR_LEFT],
            FAR_LEFT, [(1448-x,y) for x,y in FAR_LEFT]]
ANCHORS = [(414,632),(1034,632),(541,766),(907,766)]
EMITTERS = [(371,751),(1077,751),(536,837),(912,837)]
CRADLE = (493,446)


def point(p):
    return (p[0]*SCALE+OX, p[1]*SCALE+OY)


def mask(poly, size=SIZE, registered=True):
    result = Image.new('L', size)
    ImageDraw.Draw(result).polygon([point(p) for p in poly] if registered else poly, fill=255)
    return np.asarray(result) > 0


def png(a, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(a.astype(np.uint8), 'RGBA').save(path, optimize=True)


def icon(a, name, cap):
    components,_ = label(a[:,:,3] > 12)
    areas=np.bincount(components.ravel())
    keep=areas >= 24;keep[0]=False
    a=a.copy();a[~binary_dilation(keep[components],iterations=1)]=0
    im = Image.fromarray(a.astype(np.uint8), 'RGBA')
    bounds = im.getchannel('A').point(lambda v: 255 if v > 12 else 0).getbbox()
    assert bounds, name
    im = im.crop(bounds)
    im.thumbnail((cap-12, cap-12), Image.Resampling.LANCZOS)
    result = Image.new('RGBA', (im.width+12, im.height+12))
    result.paste(im, (6,6))
    result.save(OUT / f'droid_04_{name}.png', optimize=True)


def weight(leg, x, y):
    ax, ay = point(ANCHORS[leg])
    radius = np.hypot(x-ax, y-ay)
    start, end = (31, 137) if leg < 2 else (12, 71)
    t = np.clip((radius-start)/(end-start), 0, 1)
    return t*t*(3-2*t)


def movement(leg, pose):
    phase = pose*math.pi/3 + (0 if leg in (0,3) else math.pi)
    return ((12 if leg < 2 else 9)*math.cos(phase),
            -(22 if leg < 2 else 17)*max(0,math.sin(phase)))


def warp(layer, leg, pose):
    yy, xx = np.indices(layer.shape[:2], dtype=np.float32)
    dx, dy = movement(leg, pose)
    sx, sy = xx.copy(), yy.copy()
    for _ in range(8):
        w = weight(leg,sx,sy)
        sx, sy = xx-dx*w, yy-dy*w
    src = layer.astype(np.float32)/255
    src[:,:,:3] *= src[:,:,3,None]
    out = np.stack([map_coordinates(src[:,:,k], [sy,sx], order=1,
                                   mode='constant', prefilter=False) for k in range(4)], axis=-1)
    out[:,:,:3] /= np.maximum(out[:,:,3,None], 1e-7)
    out[out[:,:,3] < 1/255] = 0
    return np.rint(np.clip(out,0,1)*255).astype(np.uint8)


def merge(layers):
    result = Image.new('RGBA', SIZE)
    for layer in layers:
        result = Image.alpha_composite(result, Image.fromarray(layer, 'RGBA'))
    return np.asarray(result).copy()


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def package():
    for d in ('layers','battle','frames','qa','backup','masters'):
        (OUT/d).mkdir(parents=True, exist_ok=True)
    source = Image.open(SOURCE).convert('RGBA')
    assert source.size == (1448,1086)
    native = Image.new('RGBA', SIZE)
    native.paste(source.resize((724,543), Image.Resampling.LANCZOS), (OX,OY))
    master = np.asarray(native).copy()
    # Remove only near-invisible background residue, not opaque subject details.
    master[master[:,:,3] <= 4] = 0
    png(master, OUT/'master_registered.png')
    labels = np.full(master.shape[:2], -1, dtype=np.int8)
    for i, poly in enumerate(POLYGONS):
        labels[(labels < 0) & mask(poly)] = i
    upper = master.copy()
    upper[labels >= 0] = 0
    parts = []
    for i in range(4):
        layer = master.copy()
        layer[labels != i] = 0
        parts.append(layer)
        png(layer, OUT/f'layers/leg_{i:02d}.png')
    png(upper, OUT/'upper_assembly.png')
    upper_mask = upper[:,:,3] > 0
    idle = merge(parts)
    reconstructed = merge([idle,upper])
    assert np.array_equal(reconstructed,master), 'Idle must reconstruct the registered master exactly'
    png(idle, OUT/'battle/idle.png')
    png(master, OUT/'frames/idle.png')
    records = []
    frames = []
    for pose in range(6):
        moved = [warp(part,i,pose) for i,part in enumerate(parts)]
        legs = merge([moved[i] for i in (2,3,0,1)])
        # The fixed upper is the occlusion authority, preventing changes even at alpha edges.
        legs[upper_mask] = 0
        frame = merge([legs,upper])
        assert np.array_equal(frame[upper_mask],master[upper_mask])
        name = f'locomotion_{pose+1:02d}'
        png(legs, OUT/f'battle/{name}.png')
        png(frame, OUT/f'frames/{name}.png')
        positions=[]
        for leg,p in enumerate(EMITTERS):
            x,y=point(p); dx,dy=movement(leg,pose); w=float(weight(leg,x,y))
            positions.append([x+dx*w,y+dy*w])
        records.append({'name':name,'emitters':positions})
        frames.append(frame)
    assert len({hashlib.sha256(f.tobytes()).hexdigest() for f in frames}) == 6
    icon(master,'preview',768)
    icon(idle,'chassis',320)
    head_mask = mask([(555,0),(1030,0),(1030,383),(950,388),
                      (890,400),(800,402),(710,395),(645,383),(580,359)])
    head = upper.copy(); head[~head_mask] = 0
    body = upper.copy(); body[head_mask] = 0
    icon(head,'head',320); icon(body,'body',360)
    # Present the four small physical nozzles together, without the empty hull gap.
    boosters = Image.new('RGBA',(204,184))
    for i,(x,y) in enumerate(EMITTERS):
        piece = source.crop((x-34,y-39,x+34,y+21))
        boosters.paste(piece,((i%2)*102+17,(i//2)*92+16))
    boosters.save(OUT/'droid_04_booster.png')
    # Deliver source-resolution part cutouts in addition to the smaller workshop icons.
    source_pixels=np.asarray(source).copy()
    source_labels=np.full(source_pixels.shape[:2],-1,dtype=np.int8)
    for i,poly in enumerate(POLYGONS):
        source_labels[(source_labels<0) & mask(poly,source.size,False)]=i
    source_head=mask([(555,0),(1030,0),(1030,383),(950,388),(890,400),
                      (800,402),(710,395),(645,383),(580,359)],source.size,False)
    for name,selection in [('head',(source_labels<0)&source_head),
                           ('body',(source_labels<0)&~source_head),
                           ('legs',source_labels>=0)]:
        cut=source_pixels.copy();cut[~selection]=0
        components,_=label(cut[:,:,3]>12);areas=np.bincount(components.ravel())
        keep=areas>=48;keep[0]=False
        cut[~binary_dilation(keep[components],iterations=2)]=0
        image=Image.fromarray(cut,'RGBA')
        box=image.getchannel('A').point(lambda v:255 if v>12 else 0).getbbox()
        image=image.crop(box)
        padded=Image.new('RGBA',(image.width+24,image.height+24));padded.paste(image,(12,12))
        padded.save(OUT/f'masters/droid_04_{name}.png')
    boosters.save(OUT/'masters/droid_04_boosters.png')
    # Retain the native-resolution approved assembled image as a separate deliverable.
    shutil.copy2(SOURCE, OUT/'droid_04_full_master.png')
    previews=[]
    for frame in frames:
        bg=Image.new('RGBA',SIZE,'#203448')
        bg.alpha_composite(Image.fromarray(frame,'RGBA'))
        previews.append(bg.convert('RGB'))
    previews[0].save(OUT/'droid_04_run.gif',save_all=True,append_images=previews[1:],
                     duration=[83,84,83,83,84,83],loop=0)
    sheet=Image.new('RGBA',(SIZE[0]*3,SIZE[1]*2))
    for i,frame in enumerate(frames):sheet.paste(Image.fromarray(frame,'RGBA'),((i%3)*SIZE[0],(i//3)*SIZE[1]))
    sheet.save(OUT/'droid_04_run_atlas.png')
    for color in ('#203448','#eee8da','#387c92'):
        board=Image.new('RGBA',(1024,615),color)
        for i,f in enumerate([master,*frames]):
            pic=Image.fromarray(f,'RGBA');pic.thumbnail((256,218),Image.Resampling.LANCZOS)
            board.alpha_composite(pic,((i%4)*256,(i//4)*285))
        for i,name in enumerate(('head','body','chassis','booster')):
            pic=Image.open(OUT/f'droid_04_{name}.png');pic.thumbnail((215,125),Image.Resampling.LANCZOS)
            board.alpha_composite(pic,(i*256+20,480))
        board.convert('RGB').save(OUT/f'qa/poses_{color[1:]}.png')
    # Preserve the previous battle height and floor registration, without distorting the new art.
    original_art=OUT/'backup'/ART.relative_to(ROOT)
    baseline_art=original_art if (original_art/'upper_assembly.png').exists() else ART
    old_upper=Image.open(baseline_art/'upper_assembly.png').getchannel('A').getbbox()
    old_idle=Image.open(baseline_art/'idle.png').getchannel('A').getbbox()
    new_box=Image.fromarray(master,'RGBA').getchannel('A').getbbox()
    old_scale=1.2095491; old_position=.22502105
    new_scale=old_scale*(max(old_upper[3],old_idle[3])-min(old_upper[1],old_idle[1]))/(new_box[3]-new_box[1])
    floor=old_position+(SIZE[1]/2-max(old_upper[3],old_idle[3]))/100*old_scale
    new_position=floor-(SIZE[1]/2-new_box[3])/100*new_scale
    registration={'canvas':list(SIZE),'ppu':100,'fps':12,'loop_seconds':.5,
                  'source_sha256':digest(SOURCE),'cradle':point(CRADLE),
                  'rig_scale':new_scale,'rig_position_y':new_position,
                  'poses':[{'name':'idle','emitters':[point(p) for p in EMITTERS]},*records],
                  'upper_pixel_invariance':True,'unique_run_frames':6,
                  'exact_idle_reconstruction':True}
    (OUT/'registration.json').write_text(json.dumps(registration,indent=2),encoding='utf-8')
    return registration


def backup(path):
    destination=OUT/'backup'/path.relative_to(ROOT)
    if not destination.exists():
        destination.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(path,destination)


def install(reg):
    paths=[ART/'upper_assembly.png',ART/'idle.png',PREFAB,
           ART/'Droid04Idle.anim',ART/'Droid04Move.anim']
    paths += [ART/f'locomotion_{i:02d}.png' for i in range(1,7)]
    paths += [UI/f'droid_04_{n}.png' for n in ('preview','head','body','chassis','booster')]
    for path in paths:backup(path)
    for name in ('upper_assembly.png',):shutil.copy2(OUT/name,ART/name)
    for pose in reg['poses']:shutil.copy2(OUT/'battle'/f"{pose['name']}.png",ART/f"{pose['name']}.png")
    for name in ('preview','head','body','chassis','booster'):
        shutil.copy2(OUT/f'droid_04_{name}.png',UI/f'droid_04_{name}.png')
    def local(p):
        return ((p[0]-384)/100*reg['rig_scale'],
                (327.5-p[1])/100*reg['rig_scale']+reg['rig_position_y'])
    positions=[[local(p) for p in pose['emitters']] for pose in reg['poses']]
    text=PREFAB.read_text(encoding='utf-8')
    transforms={7407104938049158995:local(reg['cradle']),
                1051581128234145555:positions[0][0],4998402511556517293:positions[0][1],
                3021910077163351512:(0,reg['rig_position_y'])}
    # Locate the upper layer transform from its GameObject, rather than relying on its file ID.
    objects=re.findall(r'--- !u!1 &\d+\nGameObject:.*?(?=--- !u!|\Z)',text,re.S)
    upper_go=next(b for b in objects if 'm_Name: Upper Assembly\n' in b)
    upper_id=int(re.search(r'component: \{fileID: (\d+)\}',upper_go)[1])
    transforms[upper_id]=(0,reg['rig_position_y'])
    for side,name in enumerate(('Rear Left','Rear Right'),2):
        nozzle_go=next(b for b in objects if f'm_Name: {name} Nozzle\n' in b)
        nozzle_id=int(re.search(r'component: \{fileID: (\d+)\}',nozzle_go)[1])
        transforms[nozzle_id]=positions[0][side]
    for fid,p in transforms.items():
        pattern=rf'(--- !u!4 &{fid}\nTransform:.*?m_LocalPosition: )\{{[^\n]+\}}'
        text,n=re.subn(pattern,lambda m:m[1]+f'{{x: {p[0]:.8f}, y: {p[1]:.8f}, z: 0}}',text,flags=re.S)
        assert n==1,(fid,n)
    for fid in (3021910077163351512,upper_id):
        pattern=rf'(--- !u!4 &{fid}\nTransform:.*?m_LocalScale: )\{{[^\n]+\}}'
        text,n=re.subn(pattern,lambda m:m[1]+f"{{x: {reg['rig_scale']:.8f}, y: {reg['rig_scale']:.8f}, z: 1}}",text,flags=re.S)
        assert n==1
    PREFAB.write_text(text,encoding='utf-8',newline='\n')
    for name,frames in [('Droid04Idle.anim',positions[:1]),('Droid04Move.anim',positions[1:])]:
        path=ART/name;text=path.read_text(encoding='utf-8')
        for side,side_name in enumerate(('Left','Right','Rear Left','Rear Right')):
            target=f'JumpJetNozzles/{side_name} Nozzle'
            section=text[text.index('  m_PositionCurves:'):text.index('  m_ScaleCurves:')]
            block=next(b for b in re.findall(r'  - curve:\n.*?    path: [^\n]+\n',section,re.S) if f'path: {target}\n' in b)
            values=iter(frames)
            changed=re.sub(r'value: \{x: [^\n]+\}',lambda m:'value: {x: %.8f, y: %.8f, z: 0}'%next(values)[side],block)
            assert next(values,None) is None
            text=text.replace(block,changed,1)
            for axis,k in (('x',0),('y',1)):
                section=text[text.index('  m_EditorCurves:'):text.index('  m_EulerEditorCurves:')]
                block=next(b for b in re.findall(r'  - serializedVersion: 2\n.*?    flags: [^\n]+\n',section,re.S)
                           if f'path: {target}\n' in b and f'attribute: m_LocalPosition.{axis}\n' in b)
                values=iter(frames)
                changed=re.sub(r'value: -?[0-9.]+',lambda m:f'value: {next(values)[side][k]:.8f}',block)
                assert next(values,None) is None
                text=text.replace(block,changed,1)
        path.write_text(text,encoding='utf-8',newline='\n')
    (OUT/'installed.json').write_text(json.dumps({'files':[str(p.relative_to(ROOT)) for p in paths]},indent=2),encoding='utf-8')


if __name__ == '__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--install',action='store_true')
    args=parser.parse_args();reg=package()
    if args.install:install(reg)
    print(json.dumps({'package':str(OUT),'run_frames':6,'fixed_upper':True,'installed':args.install}))
