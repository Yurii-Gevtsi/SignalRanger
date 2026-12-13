"""Prepare a Unity MCP authoring request for four registered D4 exhaust outlets."""
from pathlib import Path
import hashlib
import json
import shutil

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'output/imagegen/droid4/production'
FLIGHT=OUT/'flight'
FLIGHT.mkdir(exist_ok=True)
registration=json.loads((OUT/'registration.json').read_text(encoding='utf-8'))
points=',\n'.join('{ '+', '.join(f'new Vector2({x:.6f}f,{y:.6f}f)' for x,y in pose['emitters'])+' }' for pose in registration['poses'])
for name in ['Assets/_Game/Content/Resources/Visuals/Characters/DroidRig04.prefab',
             'Assets/_Game/Art/Characters/Droid04/Droid04Idle.anim',
             'Assets/_Game/Art/Characters/Droid04/Droid04Move.anim']:
    path=ROOT/name;destination=FLIGHT/'backup'/name
    if not destination.exists():
        destination.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,destination)
pngs=list((ROOT/'Assets/_Game/Art/Characters/Droid04').glob('*.png'))
manifest=FLIGHT/'unchanged_art.json'
if not manifest.exists():
    manifest.write_text(json.dumps({str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in pngs},indent=2),encoding='utf-8')
code='''
if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode before authoring prefab assets.");
const string prefabPath="Assets/_Game/Content/Resources/Visuals/Characters/DroidRig04.prefab";
var points=new Vector2[7,4] { POINTS };
var names=new[]{"Left Nozzle","Right Nozzle","Rear Left Nozzle","Rear Right Nozzle"};
var root=PrefabUtility.LoadPrefabContents(prefabPath);
var local=new Vector2[7,4];
try {
    var group=root.transform.Find("JumpJetNozzles");
    var platform=root.transform.Find("Platform");
    var template=group.Find("Left Nozzle").gameObject;
    for(int side=0;side<4;side++) {
        var nozzle=group.Find(names[side]);
        if(nozzle==null) { nozzle=UnityEngine.Object.Instantiate(template,group,false).transform;nozzle.name=names[side]; }
        for(int pose=0;pose<7;pose++) {
            var pixel=points[pose,side];
            var p=group.InverseTransformPoint(platform.TransformPoint(new Vector3((pixel.x-384)/100,(327.5f-pixel.y)/100,0)));
            local[pose,side]=new Vector2(p.x,p.y);
        }
        nozzle.localPosition=local[0,side];
        nozzle.localScale=side<2?new Vector3(.36f,.24f,1):new Vector3(.26f,.18f,1);
        foreach(var trail in nozzle.GetComponentsInChildren<SpriteRenderer>(true)) {
            trail.enabled=false;trail.transform.localPosition=Vector3.zero;trail.transform.localScale=Vector3.one;
        }
    }
    PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
} finally { PrefabUtility.UnloadPrefabContents(root); }
for(int clipIndex=0;clipIndex<2;clipIndex++) {
    var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art/Characters/Droid04/"+(clipIndex==0?"Droid04Idle.anim":"Droid04Move.anim"));
    for(int side=0;side<4;side++) for(int axis=0;axis<2;axis++) {
        int count=clipIndex==0?1:6;
        var keys=new Keyframe[count];
        for(int frame=0;frame<count;frame++) keys[frame]=new Keyframe(frame/12f,local[clipIndex==0?0:frame+1,side][axis]);
        var curve=new AnimationCurve(keys);
        for(int frame=0;frame<count;frame++) {
            AnimationUtility.SetKeyLeftTangentMode(curve,frame,AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(curve,frame,AnimationUtility.TangentMode.Constant);
        }
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("JumpJetNozzles/"+names[side],typeof(Transform),"m_LocalPosition."+(axis==0?"x":"y")),curve);
    }
    EditorUtility.SetDirty(clip);
}
AssetDatabase.SaveAssets();
return "Configured four compact trails, standing/rest registration and all six locomotion registrations.";
'''.replace('POINTS',points)
(FLIGHT/'author.json').write_text(json.dumps({'action':'execute','code':code},indent=2),encoding='utf-8')
print('Prepared author.json from the four emitter coordinates in each of the seven registered poses.')
