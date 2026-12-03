"""Smooth reference-matched white figure. Retains other source scenes and assets."""
import bpy, math, json
from mathutils import Vector, Euler, Matrix
from pathlib import Path
ROOT=Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
OUT=ROOT/'ArtSource/Blender';ART=ROOT/'Assets/DodgeballPrototype/Art'
if bpy.data.scenes.get('P90_RoundHuman_Studio'):
    raise RuntimeError('Round human already exists. Preserve edits before rebuilding.')
scene=bpy.data.scenes.new('P90_RoundHuman_Studio');bpy.context.window.scene=scene
scene.render.fps=30;scene.unit_settings.system='METRIC'
collection=bpy.data.collections.new('RoundHuman_Character');scene.collection.children.link(collection)
volumes=[]
def collect(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    collection.objects.link(o);return o
def ellipsoid(name,center,scale,body=True):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=32,radius=1,location=center)
    o=collect(bpy.context.object);o.name=name;o.scale=scale
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    if body:volumes.append(o)
    return o
def capsule(name,a,b,r1,r2):
    a,b=Vector(a),Vector(b);delta=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=40,radius1=r1,radius2=r2,depth=delta.length,location=(a+b)*.5)
    o=collect(bpy.context.object);o.name=name;o.rotation_euler=delta.to_track_quat('Z','Y').to_euler()
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);volumes.append(o)
    ellipsoid(name+' root',a,(r1,r1,r1));ellipsoid(name+' end',b,(r2,r2,r2))

# Dimensions follow References/RoundHuman-turnaround.png: 1.80 m tall,
# 0.57 m spherical head, 0.58 m crotch height, compact waist and rounded limbs.
rings=[(.58,.19,.112),(.65,.221,.12),(.74,.217,.124),(.84,.194,.12),
       (.98,.203,.124),(1.105,.224,.132),(1.17,.211,.128),(1.215,.16,.11),(1.25,.07,.07)]
vertices=[];faces=[];sides=48
for z,rx,ry in rings:
    for j in range(sides):
        a=math.tau*j/sides;vertices.append((rx*math.cos(a),ry*math.sin(a),z))
for i in range(len(rings)-1):
    for j in range(sides):faces.append((i*sides+j,i*sides+(j+1)%sides,(i+1)*sides+(j+1)%sides,(i+1)*sides+j))
faces.extend([tuple(reversed(range(sides))),tuple((len(rings)-1)*sides+j for j in range(sides))])
data=bpy.data.meshes.new('Continuous torso');data.from_pydata(vertices,[],faces);data.update()
torso=bpy.data.objects.new('Continuous torso',data);collection.objects.link(torso);volumes.append(torso)
bpy.context.view_layer.objects.active=torso;sub=torso.modifiers.new('Torso contour','SUBSURF');sub.levels=2;bpy.ops.object.modifier_apply(modifier=sub.name)
for s in [-1,1]:
    capsule('Upper arm',(s*.192,0,1.16),(s*.335,0,.925),.094,.088)
    capsule('Lower arm',(s*.335,0,.925),(s*.475,-.005,.69),.088,.083)
    capsule('Upper leg',(s*.12,0,.665),(s*.17,0,.37),.114,.102)
    capsule('Lower leg',(s*.17,0,.37),(s*.222,-.003,.095),.102,.093)
bpy.ops.object.select_all(action='DESELECT')
for o in volumes:o.select_set(True)
bpy.context.view_layer.objects.active=volumes[0];bpy.ops.object.join();body=bpy.context.object;body.name='RoundHuman_SeamlessBody'
remesh=body.modifiers.new('Joined body surface','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.009
bpy.ops.object.modifier_apply(modifier=remesh.name)
smooth=body.modifiers.new('Continuous shoulder hip and joint transitions','SMOOTH');smooth.factor=.9;smooth.iterations=22
bpy.ops.object.modifier_apply(modifier=smooth.name)
decimate=body.modifiers.new('Game surface','DECIMATE');decimate.ratio=.32;bpy.ops.object.modifier_apply(modifier=decimate.name)
sub=body.modifiers.new('Polished silhouette','SUBSURF');sub.levels=1;bpy.ops.object.modifier_apply(modifier=sub.name)
head=ellipsoid('RoundHuman_SphericalHead',(0,0,1.51),(.285,.285,.285),False)
meshes=[body,head]
mat=bpy.data.materials.new('RoundHuman_White');mat.use_nodes=True;mat.diffuse_color=(.82,.82,.82,1)
shader=mat.node_tree.nodes['Principled BSDF'];shader.inputs['Base Color'].default_value=(.82,.82,.82,1);shader.inputs['Roughness'].default_value=.42
for o in meshes:
    o.data.materials.append(mat)
    for face in o.data.polygons:face.use_smooth=True
arm=bpy.data.armatures.new('RoundHumanSkeleton');rig=bpy.data.objects.new('P90RoundHumanRig',arm);collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
def bone(name,a,b,parent=None):
    o=arm.edit_bones.new(name);o.head=a;o.tail=b
    if parent:o.parent=arm.edit_bones[parent]
bone('Root',(0,0,0),(0,0,.2));bone('Hips',(0,0,.68),(0,0,.83),'Root')
bone('Spine',(0,0,.83),(0,0,1.04),'Hips');bone('Chest',(0,0,1.04),(0,0,1.19),'Spine')
bone('Neck',(0,0,1.19),(0,0,1.26),'Chest');bone('Head',(0,0,1.26),(0,0,1.73),'Neck')
for s,side in [(-1,'R'),(1,'L')]:
    bone('Shoulder.'+side,(0,0,1.16),(s*.192,0,1.16),'Chest')
    bone('UpperArm.'+side,(s*.192,0,1.16),(s*.335,0,.925),'Shoulder.'+side)
    bone('Forearm.'+side,(s*.335,0,.925),(s*.455,-.005,.723),'UpperArm.'+side)
    bone('Hand.'+side,(s*.455,-.005,.723),(s*.49,-.005,.66),'Forearm.'+side)
    bone('Thigh.'+side,(s*.12,0,.665),(s*.17,0,.37),'Hips')
    bone('Shin.'+side,(s*.17,0,.37),(s*.222,-.003,.12),'Thigh.'+side)
    bone('Foot.'+side,(s*.222,-.003,.12),(s*.222,-.07,.055),'Shin.'+side)
hand=arm.edit_bones['Hand.R'];grip=hand.head+(hand.tail-hand.head).normalized()*.38
bone('BallGrip',grip,grip+Vector((0,-.1,0)),'Hand.R')
bpy.ops.object.mode_set(mode='OBJECT');rig.show_in_front=True
# Continuous bone heat weights prevent abrupt skin creases at shoulders and hips.
arm.bones['Root'].use_deform=False;arm.bones['BallGrip'].use_deform=False
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.object.parent_set(type='ARMATURE_AUTO')
bpy.context.view_layer.objects.active=body;rig.select_set(False)
bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
bpy.ops.object.vertex_group_smooth(group_select_mode='ALL',factor=.65,repeat=6)
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL',lock_active=False)
bpy.ops.object.mode_set(mode='OBJECT')
if any(sum(g.weight for g in v.groups)<.95 for v in body.data.vertices):raise RuntimeError('Unweighted body vertices')
group=head.vertex_groups.new(name='Head');group.add(list(range(len(head.data.vertices))),1,'REPLACE')
for o in meshes:
    o.parent=rig;mod=next((m for m in o.modifiers if m.type=='ARMATURE'),None) or o.modifiers.new('Skin deformation','ARMATURE');mod.object=rig
    mod.use_deform_preserve_volume=False # Match Unity linear skinning in the preview.
rest={b.name:b.matrix_local.to_quaternion() for b in arm.bones};rig.animation_data_create();actions=[]
def rotate(name,x=0,y=0,z=0):
    pose=rig.pose.bones[name];pose.rotation_mode='QUATERNION'
    q=Euler(tuple(math.radians(v) for v in (x,y,z)),'XYZ').to_quaternion();pose.rotation_quaternion=rest[name].inverted()@q@rest[name]
def point_bone(name,head,direction):
    b=arm.bones[name];q=(b.tail_local-b.head_local).rotation_difference(direction)@rest[name]
    rig.pose.bones[name].matrix=Matrix.LocRotScale(head,q,Vector((1,1,1)))
    bpy.context.view_layer.update()

def limb(upper,lower,end,target,pole,hand_direction=None):
    # Bake two-bone IK; Unity needs no runtime constraints.
    bpy.context.view_layer.update();a=rig.pose.bones[upper].head.copy();target=Vector(target)
    l1=arm.bones[upper].length;l2=arm.bones[lower].length;delta=target-a
    d=max(.02,min(delta.length,l1+l2-.001));direction=delta.normalized();target=a+direction*d
    bend=Vector(pole)-a;bend=(bend-direction*bend.dot(direction)).normalized()
    along=(l1*l1-l2*l2+d*d)/(2*d);height=math.sqrt(max(0,l1*l1-along*along))
    joint=a+direction*along+bend*height
    point_bone(upper,a,joint-a);point_bone(lower,joint,target-joint)
    if hand_direction is None:hand_direction=arm.bones[end].tail_local-arm.bones[end].head_local
    point_bone(end,target,Vector(hand_direction))

def arm_pose(side,wrist,palm=(0,-1,0),pole=None):
    s=1 if side=='L' else -1
    limb('UpperArm.'+side,'Forearm.'+side,'Hand.'+side,wrist,pole or (s*.6,.3,1.03),palm)

def leg_pose(side,ankle):
    s=1 if side=='L' else -1
    limb('Thigh.'+side,'Shin.'+side,'Foot.'+side,ankle,(s*.17,-1,.38))

def ease(t):return max(0,min(1,t))**2*(3-2*max(0,min(1,t)))

def curve(t,keys):
    for a,b in zip(keys,keys[1:]):
        if t<=b[0]:
            u=ease((t-a[0])/(b[0]-a[0]));return [a[i]+(b[i]-a[i])*u for i in range(1,len(a))]
    return list(keys[-1][1:])

def neutral():
    rig.pose.bones['Hips'].location.y=-.035
    for side,s in [('L',1),('R',-1)]:
        leg_pose(side,(s*.18,-.015,.12))
        arm_pose(side,(s*.285,-.035,.66),(s*.08,-.1,-1),(s*.24,.25,.75))

def action(name,end,pose,loop=False):
    clip=bpy.data.actions.new('RoundHuman_'+name);clip.use_fake_user=True;rig.animation_data.action=clip
    for frame in range(1,end+1):
        scene.frame_set(frame)
        for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0)
        pose((frame-1)/(end-1))
        if name in ('Idle','Run','Backpedal','Roll'):
            bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
            floor=min((o.evaluated_get(deps).matrix_world@v.co).z for o in meshes for v in o.evaluated_get(deps).data.vertices)
            rig.pose.bones['Hips'].location.y+=.015-floor
        for p in rig.pose.bones:
            p.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=p.name);p.keyframe_insert(data_path='location',frame=frame,group=p.name)
    actions.append({'name':name,'start':1,'end':end,'loop':loop});return clip
def idle(t):
    neutral();wave=math.sin(t*math.tau);rotate('Spine',wave*.55)
    rig.pose.bones['Hips'].location.y+=.003*wave
idle_clip=action('Idle',61,idle,True)
def run(t,back=False):
    wave=math.sin(t*math.tau);rig.pose.bones['Hips'].location.y=-.095+.022*math.cos(t*math.tau*2)
    rotate('Spine',-3 if back else 6);rotate('Chest',0,0,wave*3)
    for side,s,offset in [('L',1,0),('R',-1,.5)]:
        phase=(t+offset)%1
        if phase<.55:y=-.29+.58*phase/.55;z=.12
        else:
            u=(phase-.55)/.45;y=.29-.58*ease(u);z=.12+math.sin(math.pi*u)*(.10 if back else .19)
        if back:y=-y*.8
        leg_pose(side,(s*.18,y,z))
        swing=math.cos((t+offset)*math.tau)
        arm_pose(side,(s*.27,-.16+(.18 if not back else -.12)*swing,.97+.025*swing),(s*.1,-1,-.1),(s*.27,.4,.73))
action('Run',19,run,True)
action('Backpedal',21,lambda t:run(t,True),True)

def hold(t):
    neutral();rotate('Chest',0,0,4)
    arm_pose('R',(-.29,-.23,1.02),(-.55,-.83,.10))
    arm_pose('L',(.27,-.12,.90),(.1,-.7,-.4))
action('Hold',31,hold,True)

def charge(t):
    hold(0);u=ease(t);rotate('Chest',-3*u,0,4+12*u)
    arm_pose('R',(-.29-.11*u,-.23+.38*u,1.02+.30*u),(-.55+.10*u,-.83+1.11*u,.10+.75*u))
    arm_pose('L',(.27,-.12-.07*u,.90+.08*u),(.1,-.7,-.4))
action('Charge',31,charge)
def throw(t):
    neutral()
    x,y,z,dx,dy,dz,twist=curve(t,[(0,-.40,.15,1.32,-.45,.28,.85,16),(.22,-.30,-.38,1.22,0,-1,.08,-14),(.48,.02,-.33,.98,.4,-.8,-.4,-18),(1,-.29,-.23,1.02,-.55,-.83,.10,4)])
    rotate('Spine',5*math.sin(math.pi*t));rotate('Chest',0,0,twist)
    arm_pose('R',(x,y,z),(dx,dy,dz),(-.7,0,1.18))
    arm_pose('L',(.29,-.13+.16*math.sin(math.pi*t),.91),(.1,-.7,-.4))
action('Throw',15,throw)
def catch(t,compact=False):
    neutral();reach=curve(t,[(0,0),(.16,1),(.50,1),(1,.45)])[0]
    rotate('Spine',(-3 if compact else -6)*math.sin(math.pi*t))
    for side,s in [('L',1),('R',-1)]:
        wrist=Vector((s*(.285-.045*reach),-.035-(.265 if compact else .345)*reach,.66+.445*reach))
        palm=Vector((s*-.35,-1,.12))
        if t>.5:
            u=ease((t-.5)/.5)
            wrist=Vector((s*.24,-.30 if compact else -.38,1.105)).lerp(Vector((-.29,-.23,1.02) if side=='R' else (.27,-.12,.90)),u)
            palm=palm.lerp(Vector((-.55,-.83,.10) if side=='R' else (.1,-.7,-.4)),u)
        arm_pose(side,wrist,palm,(s*.36,.1,.83))
action('Catch',18,catch)
action('RollCatch',18,lambda t:catch(t,True))

def roll(t):
    tuck=ease(max(0,min(1,t/.16,(1-t)/.22)));rotate('Hips',360*(t*t*(3-2*t)));rig.pose.bones['Hips'].location.y=-.24*tuck
    rotate('Spine',50*tuck);rotate('Chest',18*tuck);rotate('Head',20*tuck)
    for side in ['L','R']:
        rotate('Thigh.'+side,-85*tuck);rotate('Shin.'+side,120*tuck);rotate('Foot.'+side,-30*tuck)
        s=1 if side=='L' else -1
        rotate('UpperArm.'+side,-65*tuck,0,-s*20);rotate('Forearm.'+side,-95*tuck-10*(1-tuck))
action('Roll',13,roll)
rig.animation_data.action=idle_clip;scene.frame_set(1);scene.frame_start=1;scene.frame_end=61
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(ART/'P90RoundHuman.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0)
(OUT/'P90RoundHuman-actions.json').write_text(json.dumps(actions,indent=2),encoding='utf-8')
studio=bpy.data.collections.new('RoundHuman_Studio');scene.collection.children.link(studio)
for name,location,power,size in [('Key',(-3,-4,5),400,5),('Fill',(3,-2,3),150,4),('Rim',(0,3,4),250,4)]:
    data=bpy.data.lights.new('RoundHuman '+name,'AREA');data.energy=power;data.size=size
    o=bpy.data.objects.new(data.name,data);studio.objects.link(o);o.location=location;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('RoundHuman camera');cam=bpy.data.objects.new(data.name,data);studio.objects.link(cam)
cam.location=(2.5,-6,2.4);cam.rotation_euler=(Vector((0,0,.9))-cam.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=2.3;scene.camera=cam
scene.world=bpy.data.worlds.new('RoundHuman world');scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.22,.24,.27,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.65
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=1000;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=-.5
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(OUT/'P90RoundHuman-preview.png')
scene['README']='Reference: References/RoundHuman-turnaround.png. Continuous bone-heat skinning. Baked IK locomotion, backpedal, hold/charge, throw (also feint), catch, roll and compact roll catch. Upper body masked independently of legs.'
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'P90RoundHuman.blend'))
result={'blend':str(OUT/'P90RoundHuman.blend'),'vertices':sum(len(o.data.vertices) for o in meshes),'actions':[a['name'] for a in actions]}
