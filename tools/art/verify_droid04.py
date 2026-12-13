"""Independent acceptance checks for the installed D4 artwork and six-pose cycle."""
from pathlib import Path
from hashlib import sha256
import json
import re

import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]
PACKAGE=ROOT/'output/imagegen/droid4/production'
ART=ROOT/'Assets/_Game/Art/Characters/Droid04'
UI=ROOT/'Assets/_Game/Content/Resources/UI/Generated/Droids'


def pixels(path):
    image=Image.open(path)
    assert image.format=='PNG' and image.mode=='RGBA',str(path)
    a=np.asarray(image)
    assert np.any(a[:,:,3]==0),str(path)
    assert all(a[y,x,3]==0 for x,y in [(0,0),(image.width-1,0),(0,image.height-1),(image.width-1,image.height-1)])
    return a


upper=pixels(ART/'upper_assembly.png')
fixed=upper[:,:,3]>0
master=pixels(PACKAGE/'master_registered.png')
assert upper.shape==master.shape==(655,768,4)
assert np.array_equal(upper[fixed],master[fixed])
identities=[]
for i in range(1,7):
    frame=pixels(PACKAGE/f'frames/locomotion_{i:02d}.png')
    legs=pixels(ART/f'locomotion_{i:02d}.png')
    assert frame.shape==legs.shape==upper.shape
    assert np.array_equal(frame[fixed],upper[fixed]),f'upper moved in phase {i}'
    assert not np.any(legs[fixed]),f'leg artwork overlaps the locked upper in phase {i}'
    identities.append(sha256(legs.tobytes()).hexdigest())
    meta=(ART/f'locomotion_{i:02d}.png.meta').read_text(encoding='utf-8')
    for required in ['spritePixelsToUnits: 100','spritePivot: {x: 0.5, y: 0.5}',
                     'enableMipMap: 0','filterMode: 1','alphaIsTransparency: 1','textureType: 8']:
        assert required in meta,required
assert len(set(identities))==6
resources={}
for part in ('preview','head','body','chassis','booster'):
    path=UI/f'droid_04_{part}.png'
    a=pixels(path)
    assert sha256(path.read_bytes()).digest()==sha256((PACKAGE/path.name).read_bytes()).digest()
    resources[part]=[a.shape[1],a.shape[0]]
source=ROOT/'output/imagegen/droid4/droid4_thrusters_04_small_nozzles.png'
assert source.read_bytes()==(PACKAGE/'droid_04_full_master.png').read_bytes()
scene=(ROOT/'Assets/_Game/Scenes/Dungeon/DungeonAnimationTestScene.unity').read_text(encoding='utf-8')
parts=ROOT/'Assets/_Game/Art/Characters/Raccoon/rig_parts/three_quarter'
for field,part in [('movingFarUpperArm','far_upper_arm'),('movingFarForearm','far_forearm'),('movingFarHand','far_hand')]:
    guid=re.search(r'guid: (\w+)',(parts/f'{part}.png.meta').read_text(encoding='utf-8'))[1]
    assert re.search(rf'{field}: \{{fileID: 21300000, guid: {guid}, type: 3\}}',scene),field
report={'status':'passed','run_frames':6,'unique_leg_poses':len(set(identities)),
        'fixed_upper_pixels':int(fixed.sum()),'changed_upper_channels':0,
        'canvas':[768,655],'ppu':100,'workshop_resources':resources,
        'approved_source_preserved':True,'far_arm_motion_uses_approved_idle_art':True,
        'unity_runtime_verification':'separate Unity run required'}
(PACKAGE/'acceptance.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
