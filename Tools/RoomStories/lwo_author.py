"""Reproducible Last Way Out plan fitting through the Room Studio tool client."""
import importlib.util, json, pathlib, sys
ROOT = pathlib.Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('studio', ROOT/'.agents/skills/ai-room-studio/scripts/room_studio.py')
studio = importlib.util.module_from_spec(spec); spec.loader.exec_module(studio)
JOB = (ROOT/'Docs/Hub/RoomStories/lwo-job.txt').read_text().strip()
F = ROOT/'Library/RoomStudio'/JOB
V = lambda x=0,y=0,z=0: dict(x=x,y=y,z=z)

def meshes():
    scripts = {
    'lwo-arch': '''import math
verts=[]; faces=[]
for i in range(17):
 a=math.pi*i/16
 for depth in [-.5,.5]:
  for r in [1,1.22]: verts.append((r*math.cos(a),depth,r*math.sin(a)))
for i in range(16):
 a=i*4;b=a+4
 faces += [(a,a+1,b+1,b),(a+2,b+2,b+3,a+3),(a,b,b+2,a+2),(a+1,a+3,b+3,b+1)]
faces += [(0,2,3,1),(64,65,67,66)]
m=bpy.data.meshes.new('voussoir arch');m.from_pydata(verts,[],faces);m.update()
o=bpy.data.objects.new('arch',m);bpy.context.scene.collection.objects.link(o)
''',
    'lwo-rope': '''import math
c=bpy.data.curves.new('sagging rope','CURVE');c.dimensions='3D';c.bevel_depth=.035;c.bevel_resolution=2
s=c.splines.new('POLY');s.points.add(48)
for i,p in enumerate(s.points):
 t=i/48;p.co=(-2.35+4.7*t,0,-.32*math.sin(math.pi*t),1)
o=bpy.data.objects.new('rope',c);bpy.context.scene.collection.objects.link(o);o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH')
''',
    'lwo-hook': '''import math
c=bpy.data.curves.new('forged hook','CURVE');c.dimensions='3D';c.bevel_depth=.035;c.bevel_resolution=1
s=c.splines.new('POLY');pts=[(0,0,0),(0,-.45,0),(0,-.48,-.22),(0,-.42,-.28),(0,-.34,-.22)]
s.points.add(len(pts)-1)
for p,v in zip(s.points,pts):p.co=(*v,1)
o=bpy.data.objects.new('hook',c);bpy.context.scene.collection.objects.link(o);o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH')
''',
    'lwo-wedge': '''v=[(-.2,-.45,0),(.2,-.45,0),(-.2,.45,0),(.2,.45,0),(-.2,.45,.24),(.2,.45,.24)]
m=bpy.data.meshes.new('oak wedge');m.from_pydata(v,[],[(0,2,3,1),(0,1,5,4),(2,4,5,3),(0,4,2),(1,3,5)]);m.update()
o=bpy.data.objects.new('wedge',m);bpy.context.scene.collection.objects.link(o)
''',
    'lwo-sole': '''import math
v=[(0,0,0)]+[(.065*math.cos(i*math.tau/12),.15*math.sin(i*math.tau/12),0) for i in range(12)]
f=[(0,i+1,(i+1)%12+1) for i in range(12)]
m=bpy.data.meshes.new('worn footprint');m.from_pydata(v,[],f);m.update()
o=bpy.data.objects.new('sole',m);bpy.context.scene.collection.objects.link(o)
'''}
    for name,code in scripts.items():
        (F/(name+'.py')).write_text(code)
        path=ROOT/f'Assets/_Game/Rooms/StudioDrafts/{JOB}/Models/{name}.fbx'
        if not path.exists(): print(studio.blender_mesh(F,code,name),flush=True)

def plan():
    p=json.loads((ROOT/'Docs/Hub/RoomStories/plans/LastWayOut_plan.json').read_text(encoding='utf-8-sig'))
    base=f'Assets/_Game/Rooms/StudioDrafts/{JOB}/Models/'
    remove={'Rope bollard cap','Lantern hook drop','Dropped lantern glass'}
    p['pieces']=[x for x in p['pieces'] if x['name'] not in remove]
    for x in p['pieces']:
        n=x['name']
        if n=='Rope to bollard':x.update(kind='prefab',asset=base+'lwo-rope.fbx',size=V(1,1,1),rotation=V(0,-23.55,0),collision=False)
        if n=='Lantern hook bracket':x.update(kind='prefab',asset=base+'lwo-hook.fbx',size=V(1,1,1),rotation=V(),position=V(2.65,2.65,-.85),collision=False)
        if n=='Oak wedge':x.update(kind='prefab',asset=base+'lwo-wedge.fbx',size=V(1,1,1),rotation=V(),position=V(-1.62,.02,-4.45),collision=True)
        if n.startswith('Footprint'):x.update(kind='prefab',asset=base+'lwo-sole.fbx',size=V(1,1,1),collision=False);x['position']['y']+=.012
        if n.startswith('Canal grate bar'):x['size']['x']=.17
        if n in ('Theme Wall gate wall west','Theme Wall gate wall east'):x['size']['y']=5.8;x['position']['y']=2.9
        if n=='Theme Wall gate wall over canal':x['size']['y']=3.6;x['position']['y']=4.0
        if n=='Theme Wall gate lintel':x['position']['y']=5.5;x['size']['y']=.6
        if n=='Theme Wall gate coping':x['position']['y']=5.95
        if n.startswith('Wall vines'):x['name']=n.replace('Wall vines','Trailing ivy');x['position']['x']=max(-10.2,x['position']['x'])
        if n.startswith('Wall torch'):x['name']=n.replace('Wall torch','Steady sconce')
        if n=='Theme Ceiling canal vault south' or n=='Theme Ceiling canal vault north':x['size']['x']=3.7;x['position']['x']=8.65
    # Carved arch fits between the two jambs; lintel remains a structural backing.
    p['pieces'].append(dict(name='Theme Wall fitted gate arch',kind='prefab',asset=base+'lwo-arch.fbx',position=V(0,3.25,0),rotation=V(),size=V(1.75,1.75,1.85),collision=True))
    for z in [-8.75,8.75]:
        p['pieces'].append(dict(name=f'Theme Wall arcade arch {z}',kind='prefab',asset=base+'lwo-arch.fbx',position=V(6.5,2.65,z),rotation=V(0,90,0),size=V(2.35,2.35,.8),collision=True))
    a=p['actions'][0];a['moves']=['Dropped lantern frame'];a['pivot']=V(2.65,.25,-2.4);a['travel']=V(0,1.8,1.05);a['turn']=V(0,0,-88);a['position']=V(2.65,1,-2.4)
    p['designIntent']['arrivalPayoff']='Optional revealPayoff: hang the lantern to illuminate Ro. and the ring-branch signature; socket route remains open.'
    p['views']=[dict(name=n,eye=V(*e),target=V(*t),fov=f,resolvedActions=['Hang the lantern'] if n=='payoff' else []) for n,e,t,f in [
      ('entrance',(0,1.65,-12.5),(-1,2.4,0),68),('gate_outer',(-2.8,1.65,5.5),(-3.5,2,.8),64),
      ('gate_inner',(1,1.65,-5.8),(2.7,1.7,-.8),62),('landing',(-6.1,7.6,13.3),(0,1,-4),70),
      ('payoff',(1,1.65,-5.8),(2.7,1.7,-.8),62)]]
    (F/'v01-plan.json').write_text(json.dumps(p,indent=2))
    (ROOT/'Docs/Hub/RoomStories/plans/LastWayOut_build_plan.json').write_text(json.dumps(p,indent=2))
    return p

if __name__=='__main__':
    if sys.argv[1]=='meshes': meshes()
    if sys.argv[1]=='build':
        p=plan();r=studio.unity(F,'build',version='v01',themeLevel=1,plan=p);print(r)
        j=studio.load(F/'job.json');j['candidates']=[dict(version='v01',prefab=r['prefab'],definition=r['definition'],planPath=str(F/'v01-plan.json'),renders=[],visual='',technical='',requiresPlayReview=True)];studio.write(F/'job.json',j)
    if sys.argv[1] in ['validate','unresolved-route']: print(studio.unity(F,sys.argv[1],version='v01',timeout=600))
