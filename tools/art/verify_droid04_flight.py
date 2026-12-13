"""Check the four imported nozzle registrations, unchanged art and live test evidence."""
from pathlib import Path
import hashlib,json,math,re,xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'output/imagegen/droid4/production'
FLIGHT=OUT/'flight'
registration=json.loads((OUT/'registration.json').read_text(encoding='utf-8'))
report=(OUT/'unity_verification.txt').read_text(encoding='utf-8')
assert '\nPASS\n' in report
errors=[]
for pose in registration['poses']:
    for i,side in enumerate(('Left','Right','Rear Left','Rear Right')):
        match=re.search(r'emitter '+pose['name']+' '+side+r': ([0-9.]+),([0-9.]+)',report)
        assert match,(pose['name'],side)
        errors.append(math.dist(tuple(map(float,match.groups())),pose['emitters'][i]))
assert len(errors)==28 and max(errors)<.01
unchanged=json.loads((FLIGHT/'unchanged_art.json').read_text(encoding='utf-8'))
for path,expected in unchanged.items():assert hashlib.sha256((ROOT/path).read_bytes()).hexdigest()==expected,path
prefab=(ROOT/'Assets/_Game/Content/Resources/Visuals/Characters/DroidRig04.prefab').read_text(encoding='utf-8')
assert prefab.count('m_Name: Jump Jet Trail')==4
for name in ('Droid04Idle.anim','Droid04Move.anim'):
    clip=(ROOT/'Assets/_Game/Art/Characters/Droid04'/name).read_text(encoding='utf-8')
    for side in ('Left','Right','Rear Left','Rear Right'):assert f'path: JumpJetNozzles/{side} Nozzle' in clip
first={case.get('fullname'):case.get('result') for case in ET.parse(FLIGHT/'first_green.xml').iter('test-case')}
for model in ('04','01'):
    name=f'Game.Tests.PlayMode.BattlePlaytestRegressionTests.JumpTrail_LightsAtTheSelectedDroidsNozzles("{model}")'
    assert first[name]=='Passed',name
for model in ('02','03','04'):
    name=f'Game.Tests.PlayMode.BattlePlaytestRegressionTests.SelectedBattleDroid_AnimatesAndReturnsToIdle("{model}")'
    assert first[name]=='Passed',name
hover=json.loads((FLIGHT/'hover_green_ready.json').read_text(encoding='utf-8'))
assert hover['data']['status']=='succeeded' and hover['data']['result']['summary']['passed']==1
result={'status':'passed','registered_outlets':4,'imported_pose_samples':len(errors),
        'max_registration_error_pixels':max(errors),'unchanged_character_pngs':len(unchanged),
        'jump_cases_passed':2,'walk_cases_passed':3,'powered_hover_cases_passed':1,
        'real_jump_capture_frames':len(list((FLIGHT/'frames').glob('jump_*.png')))}
(FLIGHT/'acceptance.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result))
