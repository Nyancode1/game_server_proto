"""Run in Blender from Untitled.blend. Builds a new scene; preserves the original scene.
Exports a rigged FBX, all named actions, an editable .blend, and a studio preview.
"""
import bpy, math, json
from pathlib import Path
from mathutils import Vector, Quaternion, Euler

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
SOURCE = ROOT / 'ArtSource/Blender'
EXPORT = ROOT / 'Assets/DodgeballPrototype/Art'
SOURCE.mkdir(parents=True, exist_ok=True)
EXPORT.mkdir(parents=True, exist_ok=True)
if bpy.data.scenes.get('P90_Player_Studio'):
    raise RuntimeError('P90_Player_Studio already exists. Run this generator from the original Untitled.blend.')
scene = bpy.data.scenes.new('P90_Player_Studio')
bpy.context.window.scene = scene
scene.unit_settings.system = 'METRIC'
scene.render.fps = 30
scene.frame_start, scene.frame_end = 1, 61
collection = bpy.data.collections.new('P90_Character')
scene.collection.children.link(collection)

def material(name, color, metallic=0, rough=.45):
    m=bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Metallic'].default_value=metallic;bs.inputs['Roughness'].default_value=rough
    return m
team=material('P90_Team',(.025,.65,.73),.15)
ink=material('P90_Ink',(.018,.032,.055),.25)
ivory=material('P90_Ivory',(.82,.9,.91),.15)
visor=material('P90_Visor',(.025,.08,.12),.65,.2)
gold=material('P90_Gold',(1,.48,.045),.25)
glow=material('P90_Light',(.4,.95,1),.1,.3)
parts=[]

def finish(obj,name,bone,mat):
    obj.name=name
    for c in list(obj.users_collection): c.objects.unlink(obj)
    collection.objects.link(obj)
    obj.data.materials.append(mat)
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    group=obj.vertex_groups.new(name=bone);group.add(list(range(len(obj.data.vertices))),1,'REPLACE')
    for polygon in obj.data.polygons: polygon.use_smooth=True
    parts.append(obj)
    return obj

def rounded(name,center,size,bone,mat,bevel=.04):
    bpy.ops.mesh.primitive_cube_add(size=1,location=center)
    obj=bpy.context.object;obj.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=obj.modifiers.new('Soft manufactured edges','BEVEL');mod.width=bevel;mod.segments=3
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(obj,name,bone,mat)

def ellipsoid(name,center,size,bone,mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=10,radius=1,location=center)
    obj=bpy.context.object;obj.scale=size
    return finish(obj,name,bone,mat)

def segment(name,a,b,width,depth,bone,mat):
    a,b=Vector(a),Vector(b)
    obj=rounded(name,(a+b)*.5,(width,depth,(b-a).length),bone,mat,min(width,depth)*.22)
    obj.rotation_mode='QUATERNION';obj.rotation_quaternion=(b-a).to_track_quat('Z','Y')
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=False)
    return obj

rounded('Jersey core',(0,0,1.26),(.53,.34,.42),'Chest',team,.09)
rounded('Abdomen flex',(0,0,1.055),(.36,.28,.23),'Spine',ink,.065)
rounded('Hip armour',(0,0,.92),(.46,.32,.22),'Hips',team,.065)
rounded('Chest bib',(0,-.183,1.31),(.27,.028,.19),'Chest',ivory,.025)
rounded('Chest accent',(0,-.203,1.31),(.075,.02,.13),'Chest',gold,.012)
rounded('Back number plate',(0,.185,1.29),(.27,.03,.22),'Chest',ink,.025)
for x in [-.065,.065]: rounded('Back stripe',(x,.208,1.29),(.035,.022,.13),'Chest',ivory,.008)
ellipsoid('Neck joint',(0,0,1.51),(.11,.1,.1),'Neck',ink)
ellipsoid('Helmet shell',(0,-.015,1.685),(.255,.235,.255),'Head',ivory)
rounded('Wrap visor',(0,-.216,1.704),(.405,.09,.17),'Head',visor,.06)
rounded('Visor light',(0,-.269,1.721),(.29,.014,.025),'Head',glow,.009)
rounded('Helmet crown',(0,0,1.916),(.095,.32,.025),'Head',team,.012)
for sign,side in [(-1,'L'),(1,'R')]:
    ellipsoid('Ear guard '+side,(sign*.249,0,1.69),(.05,.115,.11),'Head',team)
    hip=(sign*.16,0,.9);knee=(sign*.16,-.015,.5);ankle=(sign*.16,.015,.13)
    segment('Thigh '+side,hip,knee,.22,.24,'Thigh.'+side,ink)
    rounded('Thigh plate '+side,(sign*.16,-.117,.72),(.2,.06,.25),'Thigh.'+side,team,.025)
    ellipsoid('Knee '+side,knee,(.12,.125,.105),'Shin.'+side,ivory)
    segment('Shin '+side,knee,ankle,.17,.2,'Shin.'+side,ink)
    rounded('Shin stripe '+side,(sign*.16,-.095,.31),(.1,.045,.2),'Shin.'+side,team,.015)
    rounded('Trainer '+side,(sign*.16,-.085,.1),(.26,.4,.18),'Foot.'+side,ivory,.055)
    rounded('Sole '+side,(sign*.16,-.085,.035),(.27,.41,.065),'Foot.'+side,ink,.023)
    rounded('Toe flash '+side,(sign*.16,-.282,.105),(.2,.028,.05),'Foot.'+side,gold,.012)
    shoulder=(sign*.30,0,1.44);elbow=(sign*.47,0,1.19);wrist=(sign*.51,-.015,.95)
    ellipsoid('Shoulder pad '+side,shoulder,(.16,.18,.155),'UpperArm.'+side,team)
    segment('Sleeve '+side,shoulder,elbow,.19,.2,'UpperArm.'+side,team)
    ellipsoid('Elbow '+side,elbow,(.105,.105,.1),'Forearm.'+side,ink)
    segment('Forearm '+side,elbow,wrist,.155,.17,'Forearm.'+side,ivory)
    rounded('Wrist cuff '+side,(sign*.51,-.015,.97),(.185,.19,.09),'Hand.'+side,team,.025)
    rounded('Glove '+side,(sign*.52,-.025,.88),(.18,.20,.16),'Hand.'+side,ink,.05)
    rounded('Glove back '+side,(sign*.52,.075,.88),(.11,.03,.09),'Hand.'+side,gold,.015)

armature=bpy.data.armatures.new('P90_Skeleton')
rig=bpy.data.objects.new('P90Rig',armature);collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
def bone(name,head,tail,parent=None):
    b=armature.edit_bones.new(name);b.head=head;b.tail=tail
    if parent:b.parent=armature.edit_bones[parent]
bone('Root',(0,0,0),(0,0,.2))
bone('Hips',(0,0,.9),(0,0,1.06),'Root')
bone('Spine',(0,0,1.06),(0,0,1.27),'Hips')
bone('Chest',(0,0,1.27),(0,0,1.47),'Spine')
bone('Neck',(0,0,1.47),(0,0,1.57),'Chest')
bone('Head',(0,0,1.57),(0,0,1.86),'Neck')
for sign,side in [(-1,'L'),(1,'R')]:
    bone('Shoulder.'+side,(0,0,1.44),(sign*.30,0,1.44),'Chest')
    bone('UpperArm.'+side,(sign*.30,0,1.44),(sign*.47,0,1.19),'Shoulder.'+side)
    bone('Forearm.'+side,(sign*.47,0,1.19),(sign*.51,-.015,.95),'UpperArm.'+side)
    bone('Hand.'+side,(sign*.51,-.015,.95),(sign*.52,-.025,.83),'Forearm.'+side)
    bone('Thigh.'+side,(sign*.16,0,.9),(sign*.16,-.015,.5),'Hips')
    bone('Shin.'+side,(sign*.16,-.015,.5),(sign*.16,.015,.13),'Thigh.'+side)
    bone('Foot.'+side,(sign*.16,.015,.13),(sign*.16,-.24,.08),'Shin.'+side)
bone('BallGrip',(.52,-.16,.87),(.52,-.30,.87),'Hand.R')
bpy.ops.object.mode_set(mode='OBJECT')
rig.show_in_front=True
bpy.ops.object.select_all(action='DESELECT')
for obj in parts:obj.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join()
mesh=bpy.context.object;mesh.name='P90_PlayerMesh'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
mesh.parent=rig
modifier=mesh.modifiers.new('P90 skin','ARMATURE');modifier.object=rig
rig.animation_data_create()
rest={b.name:b.matrix_local.to_quaternion() for b in armature.bones}
actions=[]

def rotate(name,x=0,y=0,z=0):
    p=rig.pose.bones[name];p.rotation_mode='QUATERNION'
    q=Euler(tuple(math.radians(v) for v in (x,y,z)),'XYZ').to_quaternion()
    p.rotation_quaternion=rest[name].inverted() @ q @ rest[name]

def pose_reset():
    for p in rig.pose.bones:
        p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)

def arms_hold():
    rotate('UpperArm.R',-45,0,-8);rotate('Forearm.R',-50)
    rotate('UpperArm.L',-26,0,8);rotate('Forearm.L',-65)

def action(name,end,pose,loop=False):
    a=bpy.data.actions.new(name);a.use_fake_user=True;rig.animation_data.action=a
    for frame in range(1,end+1):
        scene.frame_set(frame);pose_reset();pose((frame-1)/(end-1))
        for p in rig.pose.bones:
            p.keyframe_insert(data_path='location',frame=frame,group=p.name)
            p.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=p.name)
    a['loop']=loop;a['description']=name+' / in-place / 30 fps'
    actions.append({'name':name,'start':1,'end':end,'loop':loop})
    return a

def idle(t):
    w=math.sin(t*math.tau)
    rig.pose.bones['Hips'].location.y=.012*w
    rotate('Spine',2+w);rotate('UpperArm.L',-8,0,5);rotate('UpperArm.R',-8,0,-5)
    rotate('Forearm.L',-12);rotate('Forearm.R',-12);rotate('Head',-2-w*.5)
action('Idle',61,idle,True)

def locomotion(t,kind):
    w=math.sin(t*math.tau);rig.pose.bones['Hips'].location.y=.025*math.sin(t*math.tau*2)
    backwards=kind=='WalkBackward';strafe=kind in ('StrafeLeft','StrafeRight')
    rotate('Spine',-3 if backwards else 8 if not strafe else 3)
    for side,phase in [('L',w),('R',-w)]:
        if strafe:
            direction=-1 if kind=='StrafeLeft' else 1
            rotate('Thigh.'+side,3,-phase*26*direction)
            rotate('Shin.'+side,8+max(0,phase)*28)
            rotate('Foot.'+side,-8,phase*10*direction)
        else:
            rotate('Thigh.'+side,phase*(30 if backwards else -40))
            bend=8+max(0,phase if backwards else -phase)*(24 if backwards else 70)
            rotate('Shin.'+side,bend)
            rotate('Foot.'+side,-bend*.5)
        rotate('UpperArm.'+side,phase*(18 if backwards else 32),0,7 if side=='L' else -7)
        rotate('Forearm.'+side,-30 if backwards else -55)
    rotate('Chest',0,0,w*(3 if backwards else 6))
for name,end in [('RunForward',21),('WalkBackward',25),('StrafeLeft',25),('StrafeRight',25)]:
    action(name,end,lambda t,n=name:locomotion(t,n),True)

def dodge(t,x,y):
    intensity=math.sin(math.pi*t)
    rig.pose.bones['Hips'].location.y=-.22*intensity
    rotate('Spine',y*28*intensity,-x*22*intensity)
    rotate('Thigh.L',-32*intensity,-x*15*intensity);rotate('Thigh.R',-32*intensity,-x*15*intensity)
    rotate('Shin.L',65*intensity);rotate('Shin.R',65*intensity)
    rotate('Foot.L',-30*intensity);rotate('Foot.R',-30*intensity)
    rotate('UpperArm.L',-55*intensity);rotate('Forearm.L',-55*intensity)
    rotate('UpperArm.R',-55*intensity);rotate('Forearm.R',-55*intensity)
for name,x,y in [('DodgeForward',0,1),('DodgeBackward',0,-1),('DodgeLeft',-1,0),('DodgeRight',1,0)]:
    action(name,13,lambda t,x=x,y=y:dodge(t,x,y))
action('Hold',31,lambda t:arms_hold(),True)

def charge(t):
    arms_hold();rotate('UpperArm.R',-45+170*t,0,-8-15*t)
    rotate('Forearm.R',-50+140*t);rotate('Chest',0,0,-17*t)
    rotate('Head',0,0,10*t)
action('Charge',34,charge)

def throwing(t):
    arms_hold()
    keys=[(0,125,90,-17),(.14,-78,8,15),(.42,-32,-10,8),(1,-45,-50,0)]
    for i in range(len(keys)-1):
        a,b=keys[i],keys[i+1]
        if t<=b[0]:
            u=(t-a[0])/(b[0]-a[0]);vals=[a[j]+(b[j]-a[j])*u for j in (1,2,3)];break
    rotate('UpperArm.R',vals[0],0,-10);rotate('Forearm.R',vals[1]);rotate('Chest',0,0,vals[2])
    rotate('UpperArm.L',-45,0,12);rotate('Forearm.L',-30)
action('Throw',15,throwing)
action('Feint',16,lambda t:charge(math.sin(math.pi*t)*.8))
def catching(t):
    rotate('UpperArm.L',-72,0,-8);rotate('UpperArm.R',-72,0,8)
    rotate('Forearm.L',-12);rotate('Forearm.R',-12);rotate('Spine',5)
action('Catch',31,catching,True)
def airborne(t):
    rotate('Thigh.L',-22);rotate('Thigh.R',8);rotate('Shin.L',35);rotate('Shin.R',25)
    rotate('UpperArm.L',-30,0,20);rotate('UpperArm.R',-30,0,-20)
action('Airborne',31,airborne,True)

# The single FBX contains the mesh, skin and every action. No Unity .blend importer dependency.
rig.animation_data.action=bpy.data.actions['Idle'];scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT');mesh.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(EXPORT/'P90Player.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},
    axis_forward='-Z',axis_up='Y',apply_unit_scale=True,add_leaf_bones=False,
    bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,
    path_mode='AUTO',use_mesh_modifiers=True)
(SOURCE/'P90Player-actions.json').write_text(json.dumps(actions,indent=2),encoding='utf-8')

# A separate studio collection is excluded from the FBX, but makes the source file reviewable.
studio=bpy.data.collections.new('Preview_Studio');scene.collection.children.link(studio)
def studio_object(obj):
    for c in list(obj.users_collection):c.objects.unlink(obj)
    studio.objects.link(obj);return obj
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.01));floor=studio_object(bpy.context.object)
floor.name='Preview ground';floor.data.materials.append(material('Studio slate',(.025,.045,.065),0,.7))
for name,loc,power,size in [('Key',(-3,-4,5),500,4),('Rim',(2,2,4),700,3),('Fill',(3,-2,2),180,3)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    light=bpy.data.objects.new(name,data);studio.objects.link(light);light.location=loc
    light.rotation_euler=(Vector((0,0,1))-light.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('Preview camera');camera=bpy.data.objects.new('Preview camera',data);studio.objects.link(camera)
camera.location=(3,-5,2.8);camera.rotation_euler=(Vector((0,0,1))-camera.location).to_track_quat('-Z','Y').to_euler()
data.type='ORTHO';data.ortho_scale=2.65;scene.camera=camera
scene.world=bpy.data.worlds.new('P90 studio world');scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.12,.18,.25,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.35
scene.render.engine='CYCLES';scene.cycles.samples=24
scene.render.resolution_x=900;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(SOURCE/'P90Player-preview.png')
rig.animation_data.action=bpy.data.actions['Idle'];scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_distance=3.2
            area.spaces.active.region_3d.view_location=(0,0,1)
            area.spaces.active.shading.type='MATERIAL'
scene['README']='P90 rig / -Y forward / 30 fps. Idle, directional locomotion, directional dodges, Hold, Charge, Throw, Feint, Catch, Airborne. Unity masks the upper body for moving throws.'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'P90Player.blend'))
result={'blend':str(SOURCE/'P90Player.blend'),'fbx':str(EXPORT/'P90Player.fbx'),'actions':actions,'vertices':len(mesh.data.vertices),'bones':len(armature.bones)}
