"""White low-poly humanoid with exactly Idle, Run, Throw and Roll actions."""
import bpy, math, json, bmesh
from mathutils import Vector, Euler
from pathlib import Path
ROOT=Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
OUT=ROOT/'ArtSource/Blender';ART=ROOT/'Assets/DodgeballPrototype/Art'
if bpy.data.scenes.get('P90_Mannequin_Studio'):raise RuntimeError('Mannequin already exists; preserve edits before rebuilding.')
scene=bpy.data.scenes.new('P90_Mannequin_Studio');bpy.context.window.scene=scene;scene.render.fps=30
collection=bpy.data.collections.new('Mannequin_Character');scene.collection.children.link(collection)
volumes=[]
def collect(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    collection.objects.link(o);volumes.append(o);return o
def ellipsoid(pos,scale):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1,location=pos)
    o=collect(bpy.context.object);o.scale=scale;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
def limb(a,b,r1,r2):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=10,radius1=r1,radius2=r2,depth=d.length,location=(a+b)*.5)
    o=collect(bpy.context.object);o.rotation_euler=d.to_track_quat('Z','Y').to_euler();bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
ellipsoid((0,0,1.16),(.21,.115,.25));ellipsoid((0,0,.90),(.17,.12,.15))
limb((0,0,.90),(0,0,1.35),.16,.20)
ellipsoid((0,0,1.39),(.095,.08,.13));ellipsoid((0,-.008,1.66),(.137,.125,.182))
for s in [-1,1]:
    shoulder=(s*.23,0,1.34);elbow=(s*.34,-.005,1.10);wrist=(s*.40,-.015,.88)
    ellipsoid(shoulder,(.077,.08,.09));limb(shoulder,elbow,.075,.058);ellipsoid(elbow,(.06,.06,.06));limb(elbow,wrist,.06,.042)
    ellipsoid((s*.413,-.018,.813),(.052,.038,.088));ellipsoid((s*.365,-.045,.825),(.027,.025,.045))
    hip=(s*.105,0,.90);knee=(s*.13,-.016,.51);ankle=(s*.14,.012,.12)
    limb(hip,knee,.095,.067);ellipsoid(knee,(.069,.067,.072));limb(knee,ankle,.073,.045)
    ellipsoid((s*.14,-.065,.067),(.064,.137,.067))
bpy.ops.object.select_all(action='DESELECT')
for o in volumes:o.select_set(True)
bpy.context.view_layer.objects.active=volumes[0];bpy.ops.object.join();skin=bpy.context.object;skin.name='WhiteHumanoid'
remesh=skin.modifiers.new('Connected skin','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.025;bpy.ops.object.modifier_apply(modifier=remesh.name)
smooth=skin.modifiers.new('Joint transitions','SMOOTH');smooth.factor=.65;smooth.iterations=3;bpy.ops.object.modifier_apply(modifier=smooth.name)
dec=skin.modifiers.new('Low polygon planes','DECIMATE');dec.ratio=.24;bpy.ops.object.modifier_apply(modifier=dec.name)
for polygon in skin.data.polygons:polygon.use_smooth=False
mat=bpy.data.materials.new('P90_White');mat.use_nodes=True;mat.diffuse_color=(.8,.8,.8,1)
mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.8,.8,.8,1);mat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.83;skin.data.materials.append(mat)
arm=bpy.data.armatures.new('MannequinSkeleton');rig=bpy.data.objects.new('P90MannequinRig',arm);collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
def bone(name,a,b,parent=None):
    o=arm.edit_bones.new(name);o.head=a;o.tail=b
    if parent:o.parent=arm.edit_bones[parent]
bone('Root',(0,0,0),(0,0,.2));bone('Hips',(0,0,.9),(0,0,1.02),'Root');bone('Spine',(0,0,1.02),(0,0,1.22),'Hips');bone('Chest',(0,0,1.22),(0,0,1.40),'Spine')
bone('Neck',(0,0,1.4),(0,0,1.51),'Chest');bone('Head',(0,0,1.51),(0,0,1.8),'Neck')
for s,side in [(-1,'R'),(1,'L')]:
    bone('Shoulder.'+side,(0,0,1.34),(s*.23,0,1.34),'Chest')
    bone('UpperArm.'+side,(s*.23,0,1.34),(s*.34,-.005,1.10),'Shoulder.'+side)
    bone('Forearm.'+side,(s*.34,-.005,1.10),(s*.40,-.015,.88),'UpperArm.'+side)
    bone('Hand.'+side,(s*.40,-.015,.88),(s*.413,-.018,.75),'Forearm.'+side)
    bone('Thigh.'+side,(s*.105,0,.90),(s*.13,-.016,.51),'Hips')
    bone('Shin.'+side,(s*.13,-.016,.51),(s*.14,.012,.12),'Thigh.'+side)
    bone('Foot.'+side,(s*.14,.012,.12),(s*.14,-.17,.05),'Shin.'+side)
bone('BallGrip',(-.413,-.19,.81),(-.413,-.30,.81),'Hand.R')
bpy.ops.object.mode_set(mode='OBJECT');rig.show_in_front=True
def distance(p,b):
    d=b.tail_local-b.head_local;t=max(0,min(1,(p-b.head_local).dot(d)/d.length_squared));return (p-b.head_local-d*t).length
for b in arm.bones:
    if b.name not in ('Root','BallGrip'):skin.vertex_groups.new(name=b.name)
for v in skin.data.vertices:
    x,y,z=v.co;side='R' if x<0 else 'L'
    if z>1.51:names=['Head']
    elif z>1.40:names=['Neck','Head','Chest']
    elif abs(x)>.215 and z>.73:names=['Shoulder.'+side,'UpperArm.'+side,'Forearm.'+side,'Hand.'+side]
    elif z<.84:names=['Thigh.'+side,'Shin.'+side,'Foot.'+side]
    else:names=['Hips','Spine','Chest']
    nearest=sorted([(name,distance(v.co,arm.bones[name])) for name in names],key=lambda a:a[1])[:3]
    weights=[1/(d+.035)**5 for _,d in nearest];total=sum(weights)
    for (name,_),w in zip(nearest,weights):skin.vertex_groups[name].add([v.index],w/total,'REPLACE')
skin.parent=rig;mod=skin.modifiers.new('Skin','ARMATURE');mod.object=rig;mod.use_deform_preserve_volume=True
rest={b.name:b.matrix_local.to_quaternion() for b in arm.bones};rig.animation_data_create();actions=[]
def rotate(name,x=0,y=0,z=0):
    p=rig.pose.bones[name];p.rotation_mode='QUATERNION';q=Euler(tuple(math.radians(v) for v in (x,y,z)),'XYZ').to_quaternion();p.rotation_quaternion=rest[name].inverted()@q@rest[name]
def action(name,end,pose,loop=False):
    a=bpy.data.actions.new('Mannequin_'+name);a.use_fake_user=True;rig.animation_data.action=a
    for frame in range(1,end+1):
        scene.frame_set(frame)
        for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0)
        pose((frame-1)/(end-1))
        if name=='Roll':
            bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();evaluated=skin.evaluated_get(deps)
            floor=min((evaluated.matrix_world@v.co).z for v in evaluated.data.vertices)
            rig.pose.bones['Hips'].location.y+=max(0,.015-floor)
        for p in rig.pose.bones:
            p.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=p.name);p.keyframe_insert(data_path='location',frame=frame,group=p.name)
    actions.append({'name':name,'start':1,'end':end,'loop':loop});return a
def idle(t):
    w=math.sin(t*math.tau);rotate('Spine',1+w);rig.pose.bones['Hips'].location.y=.006*w
    for side in ['L','R']:rotate('Forearm.'+side,-8)
idle_action=action('Idle',61,idle,True)
def running(t):
    w=math.sin(t*math.tau);rig.pose.bones['Hips'].location.y=.035*abs(w);rotate('Spine',8);rotate('Chest',0,0,w*5)
    for side,p in [('L',w),('R',-w)]:
        rotate('Thigh.'+side,-p*40);bend=12+max(0,-p)*68;rotate('Shin.'+side,bend);rotate('Foot.'+side,-bend*.55)
        rotate('UpperArm.'+side,p*32);rotate('Forearm.'+side,-64)
action('Run',21,running,True)
def throwing(t):
    keys=[(0,105,70,20),(.20,-90,-10,-20),(.50,-30,-12,-8),(1,-7,-8,0)]
    for a,b in zip(keys,keys[1:]):
        if t<=b[0]:
            u=(t-a[0])/(b[0]-a[0]);rx,elbow,twist=[a[j]+(b[j]-a[j])*u for j in (1,2,3)];break
    rotate('UpperArm.R',rx,0,12);rotate('Forearm.R',elbow);rotate('Chest',0,0,twist)
    rotate('UpperArm.L',-30,0,-12);rotate('Forearm.L',-45)
action('Throw',15,throwing)
def rolling(t):
    tuck=max(0,min(1,t/.13,(1-t)/.17));rotate('Hips',360*(t*t*(3-2*t)));rig.pose.bones['Hips'].location.y=-.32*tuck
    rotate('Spine',60*tuck);rotate('Chest',22*tuck);rotate('Head',25*tuck)
    for side in ['L','R']:
        rotate('Thigh.'+side,-90*tuck);rotate('Shin.'+side,125*tuck);rotate('Foot.'+side,-35*tuck)
        rotate('UpperArm.'+side,-105*tuck);rotate('Forearm.'+side,-70*tuck)
action('Roll',13,rolling)
rig.animation_data.action=idle_action;scene.frame_set(1);scene.frame_start=1;scene.frame_end=61
bpy.ops.object.select_all(action='DESELECT');skin.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
# This rig's own actions are the only compatible clips exported.
bpy.ops.export_scene.fbx(filepath=str(ART/'P90Mannequin.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0)
(OUT/'P90Mannequin-actions.json').write_text(json.dumps(actions,indent=2),encoding='utf-8')
studio=bpy.data.collections.new('Mannequin_Studio');scene.collection.children.link(studio)
for name,location,power,size in [('Key',(-3,-4,5),550,4),('Fill',(3,-2,3),280,3),('Rim',(0,3,4),500,3)]:
    data=bpy.data.lights.new('Mannequin '+name,'AREA');data.energy=power;data.size=size;o=bpy.data.objects.new(data.name,data);studio.objects.link(o);o.location=location;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('Mannequin camera');cam=bpy.data.objects.new(data.name,data);studio.objects.link(cam);cam.location=(3,-6,2.5);cam.rotation_euler=(Vector((0,0,.95))-cam.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=2.35;scene.camera=cam
scene.world=bpy.data.worlds.new('Mannequin world');scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.08,.10,.13,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.4
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=900;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.render.image_settings.file_format='PNG'
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'P90Mannequin.blend'))
result={'file':str(OUT/'P90Mannequin.blend'),'vertices':len(skin.data.vertices),'clips':[a['name'] for a in actions]}
