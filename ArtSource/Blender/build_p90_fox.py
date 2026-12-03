"""Editable fox, welded organic skin, tailored tunic, skinned tail and baked actions.
Run once in Blender. Adds a separate scene and saves P90Fox.blend; the robot is retained.
"""
import bpy, bmesh, math, json
from pathlib import Path
from mathutils import Vector, Euler

ROOT=Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
SOURCE=ROOT/'ArtSource/Blender'; EXPORT=ROOT/'Assets/DodgeballPrototype/Art'
if bpy.data.scenes.get('P90_Fox_Studio'):
    raise RuntimeError('Fox scene already exists. Edit it instead of rerunning the generator.')
scene=bpy.data.scenes.new('P90_Fox_Studio');bpy.context.window.scene=scene
scene.unit_settings.system='METRIC';scene.render.fps=30
collection=bpy.data.collections.new('Fox_Character');scene.collection.children.link(collection)
parts=[]
def material(name,color,rough=.75):
    linear=tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in color)
    m=bpy.data.materials.new(name);m.diffuse_color=(*linear,1);m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*linear,1);bs.inputs['Roughness'].default_value=rough
    return m
fur=material('Fox_Amber',(226/255,104/255,22/255));cream=material('Fox_Cream',(238/255,205/255,145/255))
dark=material('Fox_Paws',(108/255,59/255,37/255));eye=material('Fox_Eyes',(.14,.07,.035),.30)
cloth=material('Fox_Cloth',(75/255,84/255,23/255));plum=material('Fox_Scarf',(133/255,36/255,83/255))
leather=material('Fox_Leather',(192/255,106/255,17/255));gold=material('Fox_Brass',(.78,.47,.07),.7)
team=material('P90_Team',(.08,.72,.77));white=material('Fox_Glint',(1,.96,.83),.3)
ear_pink=material('Fox_InnerEar',(.82,.42,.32))

def move_to_collection(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    collection.objects.link(o)
    return o
def sphere(name,pos,scale):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=16,radius=1,location=pos)
    o=move_to_collection(bpy.context.object);o.name=name;o.scale=scale
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
def tube(name,a,b,r1,r2):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=20,radius1=r1,radius2=r2,depth=d.length,location=(a+b)*.5)
    o=move_to_collection(bpy.context.object);o.name=name;o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
def mesh_object(name,verts,faces):
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    o=bpy.data.objects.new(name,data);collection.objects.link(o);return o
def loft(name,rings,n=24):
    # Each ring: center, x radius, y radius. Shared edges create a continuous surface.
    controls=[Vector((*center,rx,ry)) for center,rx,ry in rings];smooth_rings=[]
    for k in range(len(controls)-1):
        a,b,c,d=controls[max(0,k-1)],controls[k],controls[k+1],controls[min(len(controls)-1,k+2)]
        for step in range(5):
            t=step/5;v=.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t)
            smooth_rings.append((tuple(v[:3]),max(.001,v[3]),max(.001,v[4])))
    smooth_rings.append(rings[-1]);rings=smooth_rings
    v=[];f=[]
    for (x,y,z),rx,ry in rings:
        for j in range(n):
            a=j*math.tau/n;v.append((x+math.cos(a)*rx,y+math.sin(a)*ry,z))
    for k in range(len(rings)-1):
        for j in range(n):
            a=k*n+j;b=k*n+(j+1)%n;f.append((a,b,b+n,a+n))
    f.extend([tuple(reversed(range(n))),tuple((len(rings)-1)*n+j for j in range(n))])
    return mesh_object(name,v,f)
def join(objects,name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join()
    o=bpy.context.object;o.name=name;return o
def weld(objects,name,voxel=.018):
    o=join(objects,name)
    mod=o.modifiers.new('Union skin and close seams','REMESH');mod.mode='VOXEL';mod.voxel_size=voxel;mod.use_smooth_shade=True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    smooth=o.modifiers.new('Relax joined transitions','SMOOTH');smooth.factor=.65;smooth.iterations=3
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    dec=o.modifiers.new('Game surface','DECIMATE');dec.ratio=.45
    bpy.ops.object.modifier_apply(modifier=dec.name)
    for p in o.data.polygons:p.use_smooth=True
    return o
def rigid(o,bone,mat):
    o.data.materials.append(mat);g=o.vertex_groups.new(name=bone);g.add(list(range(len(o.data.vertices))),1,'REPLACE')
    for p in o.data.polygons:p.use_smooth=True
    parts.append(o);return o

# Anatomical volumes are welded into one skin, including the ears, muzzle and all limbs.
skin_parts=[sphere('Torso',(0,0,.73),(.225,.17,.30)),sphere('Pelvis',(0,0,.43),(.22,.17,.14)),sphere('Neck',(0,0,1.03),(.14,.13,.18))]
# One designed cheek-to-chin contour, with a muzzle that grows out of the face.
# The turnaround has a wide cheek line and tapered chin, not two round cheek pads.
head_rings=[(1.075,.025,.07),(1.10,.16,.16),(1.145,.29,.21),(1.21,.40,.25),
    (1.27,.47,.273),(1.288,.485,.28),(1.31,.50,.284),(1.335,.508,.288),
    (1.354,.51,.29),(1.385,.505,.29),(1.405,.49,.285),
    (1.44,.46,.28),(1.53,.40,.255),(1.62,.31,.21),(1.69,.18,.14),(1.72,.015,.025)]
def muzzle_projection(z):
    return .235*math.exp(-((z-1.425)/.08)**2)+.080*math.exp(-((z-1.28)/.115)**2)
hv=[];hf=[];hn=64
for z,rx,ry in head_rings:
    for j in range(hn):
        a=j*math.tau/hn;front=max(0,-math.sin(a));side=math.cos(a)
        tuft=sum(height*math.exp(-((z-level)/.009)**2) for level,height in [(1.288,.045),(1.335,.065),(1.385,.092)])
        x=side*rx+math.copysign(tuft*abs(side)**24,side)
        # A projected muzzle and a tapered chin are part of the skull surface.
        y=.025+math.sin(a)*ry-muzzle_projection(z)*front**12
        hv.append((x,y,z))
for k in range(len(head_rings)-1):
    for j in range(hn):hf.append((k*hn+j,k*hn+(j+1)%hn,(k+1)*hn+(j+1)%hn,(k+1)*hn+j))
hf.extend([tuple(reversed(range(hn))),tuple((len(head_rings)-1)*hn+j for j in range(hn))])
head=mesh_object('Designed fox head',hv,hf)
bpy.context.view_layer.objects.active=head
sub=head.modifiers.new('Smooth designed facial contour','SUBSURF');sub.levels=2;bpy.ops.object.modifier_apply(modifier=sub.name)
skin_parts.append(head)
for s,side in [(-1,'R'),(1,'L')]:
    skin_parts.append(loft('Ear '+side,[((s*.30,.055,1.52),.17,.13),((s*.37,.07,1.65),.164,.12),((s*.47,.09,1.80),.106,.075),((s*.58,.10,1.96),.004,.006)],28))
    shoulder=(s*.225,0,.90);elbow=(s*.33,0,.69);wrist=(s*.39,-.015,.52)
    # Narrow continuous upper arm, elbow and tapered paw: no ball-shaped joints.
    skin_parts.append(loft('Slim arm '+side,[((s*.405,-.025,.385),.012,.018),
        ((s*.400,-.025,.43),.043,.046),((s*.39,-.018,.50),.047,.050),
        ((s*.37,-.010,.565),.048,.051),((s*.33,0,.69),.057,.054),
        ((s*.275,0,.80),.062,.060),((s*.225,0,.90),.065,.066),
        ((s*.205,0,.94),.045,.045)],28))
    hip=(s*.16,0,.43);knee=(s*.175,-.01,.19);ankle=(s*.18,.005,.055)
    skin_parts.extend([tube('Thigh '+side,hip,knee,.10,.075),sphere('Knee '+side,knee,(.077,.075,.075)),
        tube('Shin '+side,knee,ankle,.075,.05),sphere('Foot '+side,(s*.18,-.025,.045),(.062,.09,.045))])
skin_parts.extend([
    loft('Swept main forelock',[((-.025,-.08,1.63),.13,.095),((-.02,-.10,1.71),.135,.085),((.025,-.065,1.80),.12,.065),((.10,.005,1.88),.08,.044),((.19,.10,1.96),.030,.018),((.25,.17,2.025),.002,.002)],32),
    loft('Swept left forelock',[((-.16,-.07,1.64),.075,.08),((-.18,-.095,1.72),.075,.06),((-.165,-.065,1.80),.055,.038),((-.12,-.005,1.87),.022,.017),((-.065,.06,1.94),.002,.002)],24),
    loft('Swept outer forelock',[((.10,-.08,1.63),.10,.09),((.17,-.09,1.68),.10,.07),((.25,-.06,1.74),.075,.044),((.32,.0,1.80),.03,.022),((.375,.075,1.855),.002,.002)],24),
    loft('Front curled lock',[((-.07,-.18,1.615),.09,.065),((.015,-.21,1.655),.09,.050),((.095,-.20,1.70),.065,.035),((.165,-.17,1.75),.025,.016),((.215,-.12,1.805),.002,.002)],24)])
skin=weld(skin_parts,'Fox_ContinuousSkin',.006)
# The cavity follows the continuous head surface in profile.
def mouth_surface(x,z):
    for k in range(len(head_rings)-1):
        a,b=head_rings[k:k+2]
        if a[0]<=z<=b[0]:
            t=(z-a[0])/(b[0]-a[0]);rx=a[1]*(1-t)+b[1]*t;ry=a[2]*(1-t)+b[2]*t
            front=math.sqrt(max(0,1-(x/rx)**2))
            return .025-front*ry-muzzle_projection(z)*front**12+.004
    return -.3
cv=[];cf=[];n=40
for depth in [-.05,.09]:
    for j in range(n):
        a=j*math.tau/n;x=.068*math.cos(a)*(1+.28*math.sin(a));z=1.29+.073*math.sin(a);cv.append((x,mouth_surface(x,z)+depth,z))
for j in range(n):cf.append((j,(j+1)%n,(j+1)%n+n,j+n))
cf.extend([tuple(reversed(range(n))),tuple(n+j for j in range(n))])
cutter=mesh_object('Mouth cavity tool',cv,cf)
bm=bmesh.new();bm.from_mesh(cutter.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(cutter.data);bm.free()
bpy.context.view_layer.objects.active=skin
cut=skin.modifiers.new('Sculpted mouth cavity','BOOLEAN');cut.operation='DIFFERENCE';cut.solver='EXACT';cut.object=cutter
bpy.ops.object.modifier_apply(modifier=cut.name);bpy.data.objects.remove(cutter,do_unlink=True)
for p in skin.data.polygons:p.use_smooth=True
for m in [fur,cream,dark]:skin.data.materials.append(m)
for p in skin.data.polygons:
    x,y,z=p.center
    if z>1.02 and y<-.065 and z<1.36+.09*max(0,1-abs(x)/.40):p.material_index=1
    if z<.12 or (abs(x)>.34 and z<.53):p.material_index=2

# Face details lie on the continuous skull; no mechanical joints or segmented limbs.
for s,side in [(-1,'R'),(1,'L')]:
    inner=loft('Inner ear '+side,[((s*.32,-.047,1.605),.04,.008),((s*.38,-.048,1.67),.117,.009),((s*.47,.016,1.80),.070,.008),((s*.558,.067,1.924),.003,.004)],24)
    rigid(inner,'Head',ear_pink)
    ear_fur=[(s*x,-.063+(z-1.67)*.49,z) for x,z in [(.32,1.63),(.41,1.66),(.36,1.685),(.435,1.705),(.37,1.715),(.43,1.76),(.29,1.69)]]
    winding=tuple(range(len(ear_fur))) if s>0 else tuple(reversed(range(len(ear_fur))))
    rigid(mesh_object('Inner ear fur '+side,ear_fur,[winding]),'Head',cream)
    eye_center=Vector((s*.19,mouth_surface(s*.19,1.512)-.018,1.512))
    q=Euler((math.radians(-28),0,math.radians(s*12)),'XYZ').to_quaternion()
    o=sphere('Eye '+side,eye_center,(.034,.022,.058))
    for v in o.data.vertices:v.co=eye_center+q@(v.co-eye_center)
    rigid(o,'Head',eye)
    glint=eye_center+q@Vector((-s*.008,-.020,.022))
    o=sphere('Eye glint '+side,glint,(.009,.006,.013));rigid(o,'Head',white)
nose=mesh_object('Triangular nose',[(-.052,-.456,1.451),(.052,-.456,1.451),(0,-.504,1.396),(0,-.530,1.438)],[(0,1,3),(1,2,3),(2,0,3),(2,1,0)])
bpy.context.view_layer.objects.active=nose;bpy.ops.object.select_all(action='DESELECT');nose.select_set(True)
bevel=nose.modifiers.new('Round nose corners','BEVEL');bevel.width=.009;bevel.segments=3;bpy.ops.object.modifier_apply(modifier=bevel.name);rigid(nose,'Head',eye)
rigid(sphere('Nose highlight',(-.012,-.521,1.444),(.018,.003,.006)),'Head',white)
# Open mouth from the selected reference, curved along the muzzle (not a W-shaped sticker).
mouth_mat=material('Fox_Mouth',(.30,.095,.025));tongue_mat=material('Fox_Tongue',(.85,.27,.065))
v=[];faces=[];n=32
for factor,depth in [(1,.003),(.86,.035),(.45,.065),(.001,.082)]:
    for j in range(n):
        a=j*math.tau/n;x=math.cos(a)*.068*(1+.28*math.sin(a))*factor;z=1.29+math.sin(a)*.073*factor;v.append((x,mouth_surface(x,z)+depth,z))
for k in range(3):
    for j in range(n):faces.append((k*n+j,k*n+(j+1)%n,(k+1)*n+(j+1)%n,(k+1)*n+j))
rigid(mesh_object('Recessed mouth lining',v,faces),'Head',mouth_mat)
rigid(sphere('Tongue',(0,mouth_surface(0,1.244)+.018,1.244),(.030,.010,.020)),'Head',tongue_mat)
tooth=mesh_object('Upper tooth',[(x,mouth_surface(x,z)+.007,z) for x,z in [(-.043,1.349),(0,1.357),(.043,1.349),(.039,1.332),(0,1.340),(-.039,1.332)]],[(0,1,4,5),(1,2,3,4)])
rigid(tooth,'Head',cream)

# The shirt and short sleeves are a second connected, fitted surface.
shirt_parts=[loft('Tunic body',[((0,0,.28),.35,.22),((0,0,.45),.275,.19),((0,0,.70),.25,.185),((0,0,.91),.235,.17),((0,0,.99),.14,.125)])]
shirt=weld(shirt_parts,'Fox_TailoredTunic',.013);shirt.data.materials.append(cloth)
# Rounded leather belt follows the waist instead of floating as a box.
bpy.ops.mesh.primitive_torus_add(major_radius=.275,minor_radius=.013,major_segments=48,minor_segments=10,location=(0,0,.48))
belt=move_to_collection(bpy.context.object);belt.scale.y=.80;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);rigid(belt,'Hips',leather)
rigid(sphere('Belt clasp',(.10,-.221,.48),(.024,.012,.021)),'Hips',gold)
# Wrap and triangular drape share a continuous fabric surface. Layered ridges
# follow the same descending V as the painted scarf in the turnaround.
sv=[];sf=[];sn=64
for k,(z,rx,ry,drop) in enumerate([(1.075,.17,.145,0),(1.045,.235,.20,.015),(1.012,.25,.215,.02),(.985,.229,.19,.045),(.967,.247,.215,.075),(.938,.225,.19,.10),(.922,.235,.202,.14),(.91,.21,.18,.16)]):
    for j in range(sn):
        a=j*math.tau/sn;front=max(0,-math.sin(a))
        sv.append((math.cos(a)*rx,math.sin(a)*ry-.012,z-drop*front**3+.008*math.cos(a)*front))
for k in range(7):
    for j in range(sn):sf.append((k*sn+j,(k+1)*sn+j,(k+1)*sn+(j+1)%sn,k*sn+(j+1)%sn))
scarf=mesh_object('Folded scarf wrap',sv,sf)
bpy.context.view_layer.objects.active=scarf
solid=scarf.modifiers.new('Fabric edge','SOLIDIFY');solid.thickness=.012;bpy.ops.object.modifier_apply(modifier=solid.name)
sub=scarf.modifiers.new('Soft woven folds','SUBSURF');sub.levels=1;bpy.ops.object.modifier_apply(modifier=sub.name);rigid(scarf,'Chest',plum)
# Team identity is shown by the ground ring; the reference costume keeps its own palette.
# The reference's diagonal leather strap, with a fitted continuous ribbon and gold hems.
strap_path=[(-.19,-.13,.95),(-.13,-.19,.85),(-.07,-.211,.77),(.03,-.219,.69),(.14,-.215,.59),(.25,-.175,.50)]
sv=[];sf=[]
for x,y,z in strap_path:sv.extend([(x-.018,y,z-.019),(x+.018,y,z+.019)])
for k in range(len(strap_path)-1):sf.append((k*2,k*2+1,k*2+3,k*2+2))
strap=mesh_object('Cross body strap',sv,sf)
for vertex in strap.data.vertices:
    hit,point,normal,index=shirt.ray_cast(Vector((vertex.co.x,-2,vertex.co.z)),Vector((0,1,0)))
    if hit:vertex.co.y=point.y-.008
bpy.context.view_layer.objects.active=strap;bpy.ops.object.select_all(action='DESELECT');strap.select_set(True)
solid=strap.modifiers.new('Strap thickness','SOLIDIFY');solid.thickness=.018;bpy.ops.object.modifier_apply(modifier=solid.name)
strap.data.materials.append(leather)
for z,rx,ry in [(.295,.342,.212)]:
    bpy.ops.mesh.primitive_torus_add(major_radius=1,minor_radius=.005,major_segments=48,minor_segments=8,location=(0,0,z))
    hem=move_to_collection(bpy.context.object);hem.scale=(rx,ry,1);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);rigid(hem,'Hips',gold)

# Swept, shared-vertex tail: broad fox silhouette with a creamy tip.
tail_points=[((0,.19,.38),.07),((.035,.28,.40),.14),((.075,.37,.48),.21),
    ((.10,.43,.61),.24),((.12,.45,.76),.22),((.14,.46,.88),.15),((.15,.47,1.00),.05),((.12,.46,1.065),.002)]
v=[];f=[];n=20
for i,(center,radius) in enumerate(tail_points):
    center=Vector(center);prev=Vector(tail_points[max(0,i-1)][0]);nxt=Vector(tail_points[min(len(tail_points)-1,i+1)][0]);axis=(nxt-prev).normalized()
    u=Vector((1,0,0));w=axis.cross(u).normalized()
    for j in range(n):
        a=j*math.tau/n;v.append(center+radius*(u*math.cos(a)+w*math.sin(a)))
for i in range(len(tail_points)-1):
    for j in range(n):f.append((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j))
f.extend([tuple(reversed(range(n))),tuple((len(tail_points)-1)*n+j for j in range(n))])
tail=mesh_object('Fox_SweptTail',v,f)
sub=tail.modifiers.new('Continuous tail curvature','SUBSURF');sub.levels=3
bpy.context.view_layer.objects.active=tail;bpy.ops.object.modifier_apply(modifier=sub.name)
tail_volumes=[tail]
for x,y,z,dx,dy,dz,r in [(.075,.46,.71,-.20,.015,.23,.13),(.17,.46,.70,.15,.025,.23,.12)]:
    tail_volumes.append(loft('Swept fur lock',[((x,y,z),r,r*.65),
        ((x+dx*.35,y+dy*.35,z+dz*.45),r*.70,r*.40),
        ((x+dx*.8,y+dy*.8,z+dz*.83),r*.28,r*.17),((x+dx,y+dy,z+dz),.001,.001)],20))
tail=weld(tail_volumes,'Fox_SweptTail',.006);tail.data.materials.append(fur);tail.data.materials.append(cream)
for p in tail.data.polygons:
    x,y,z=p.center
    a=math.atan2(y-.45,x-.12)
    # Broad cream cap and deliberately shaped fur points, rather than a noisy stripe.
    phase=(a/math.tau*5+.1)%1
    edge=.73+.095*(1-4*abs(phase-.5))
    p.material_index=1 if z>edge else 0
sub=tail.modifiers.new('Polish tail surface','SUBSURF');sub.levels=1
bpy.context.view_layer.objects.active=tail;bpy.ops.object.modifier_apply(modifier=sub.name)

armature=bpy.data.armatures.new('Fox_Skeleton');rig=bpy.data.objects.new('P90FoxRig',armature);collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
def bone(name,head,tail,parent=None):
    b=armature.edit_bones.new(name);b.head=head;b.tail=tail
    if parent:b.parent=armature.edit_bones[parent]
bone('Root',(0,0,0),(0,0,.2));bone('Hips',(0,0,.43),(0,0,.59),'Root')
bone('Spine',(0,0,.59),(0,0,.81),'Hips');bone('Chest',(0,0,.81),(0,0,.99),'Spine')
bone('Neck',(0,0,.99),(0,0,1.15),'Chest');bone('Head',(0,0,1.15),(0,0,1.58),'Neck')
for s,side in [(-1,'R'),(1,'L')]:
    bone('Shoulder.'+side,(0,0,.90),(s*.225,0,.90),'Chest')
    bone('UpperArm.'+side,(s*.225,0,.90),(s*.33,0,.69),'Shoulder.'+side)
    bone('Forearm.'+side,(s*.33,0,.69),(s*.39,-.015,.52),'UpperArm.'+side)
    bone('Hand.'+side,(s*.39,-.015,.52),(s*.40,-.025,.40),'Forearm.'+side)
    bone('Thigh.'+side,(s*.16,0,.43),(s*.175,-.01,.19),'Hips')
    bone('Shin.'+side,(s*.175,-.01,.19),(s*.18,.005,.055),'Thigh.'+side)
    bone('Foot.'+side,(s*.18,.005,.055),(s*.18,-.11,.03),'Shin.'+side)
bone('BallGrip',(-.40,-.19,.46),(-.40,-.31,.46),'Hand.R')
bone('TailBase',(0,.14,.48),(.14,.371,.65),'Hips');bone('TailTip',(.14,.371,.65),(.17,.481,1.22),'TailBase')
bpy.ops.object.mode_set(mode='OBJECT');rig.show_in_front=True

def distance(p,b):
    a=b.head_local;d=b.tail_local-a;t=max(0,min(1,(p-a).dot(d)/d.length_squared));return (p-a-d*t).length
def skin_weights(o):
    for b in armature.bones:
        if b.name not in ('Root','BallGrip'):o.vertex_groups.new(name=b.name)
    for v in o.data.vertices:
        x,y,z=v.co;side='R' if x<0 else 'L'
        if o.name in ('Fox_TailoredTunic','Cross body strap'):
            # Continuous weights across the waist and sleeves, without region seams.
            upper=0
            if z<.61:
                t=max(0,min(1,(z-.46)/.15));weights={'Hips':1-t,'Spine':t}
            else:
                t=max(0,min(1,(z-.61)/.23));weights={'Spine':1-t,'Chest':t}
            for name,w in weights.items():o.vertex_groups[name].add([v.index],w*(1-upper),'REPLACE')
            o.vertex_groups['UpperArm.'+side].add([v.index],upper,'REPLACE')
            continue
        elif z>1.05:names=['Head']
        elif z>.98 and abs(x)<.26:names=['Neck','Head','Chest']
        elif abs(x)>.29 and z>.34:names=['UpperArm.'+side,'Forearm.'+side,'Hand.'+side,'Shoulder.'+side]
        elif z<.35:names=['Thigh.'+side,'Shin.'+side,'Foot.'+side]
        else:names=['Hips','Spine','Chest','Thigh.'+side] if z<.54 else ['Spine','Chest','Neck','Shoulder.'+side]
        entries=sorted([(name,distance(v.co,armature.bones[name])) for name in names],key=lambda a:a[1])[:3]
        weights=[1/(d+.055)**5 for _,d in entries];total=sum(weights)
        for (name,_),w in zip(entries,weights):o.vertex_groups[name].add([v.index],w/total,'REPLACE')
    parts.append(o)
skin_weights(skin);skin_weights(shirt);skin_weights(strap)
for name in ['TailBase','TailTip']:tail.vertex_groups.new(name=name)
for v in tail.data.vertices:
    t=max(0,min(1,(v.co.z-.65)/.28));tail.vertex_groups['TailBase'].add([v.index],1-t,'REPLACE');tail.vertex_groups['TailTip'].add([v.index],t,'REPLACE')
parts.append(tail)

def paint_skin_texture(skin):
    # Bake smooth fur markings to a real UV texture, avoiding jagged face-material borders.
    colors=skin.data.color_attributes.get('FoxFur') or skin.data.color_attributes.new(name='FoxFur',type='FLOAT_COLOR',domain='CORNER')
    def smooth(a,b,x):
        t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
    for loop in skin.data.loops:
        x,y,z=skin.data.vertices[loop.vertex_index].co
        edge=1.445-.075*(abs(x)/.55)**2
        cheek_end=(1.445-z)*.65-.03
        light=smooth(1.00,1.025,z)*(1-smooth(cheek_end-.012,cheek_end+.012,y))*(1-smooth(edge-.005,edge+.005,z))
        black=max(1-smooth(.10,.125,z),smooth(.32,.35,abs(x))*(1-smooth(.515,.54,z)))
        c=Vector(fur.diffuse_color[:3]).lerp(Vector(cream.diffuse_color[:3]),light).lerp(Vector(dark.diffuse_color[:3]),black)
        colors.data[loop.index].color=(*c,1)
    bpy.ops.object.select_all(action='DESELECT');skin.select_set(True);bpy.context.view_layer.objects.active=skin
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
    mat=material('Fox_FurSkin',(1,1,1));skin.data.materials.clear();skin.data.materials.append(mat)
    for p in skin.data.polygons:p.material_index=0
    nodes=mat.node_tree.nodes;links=mat.node_tree.links;output=nodes.get('Material Output');bs=nodes.get('Principled BSDF')
    attr=nodes.new('ShaderNodeVertexColor');attr.layer_name='FoxFur';emission=nodes.new('ShaderNodeEmission');links.new(attr.outputs['Color'],emission.inputs['Color']);links.new(emission.outputs[0],output.inputs['Surface'])
    image=bpy.data.images.new('P90FoxFur',width=2048,height=2048,alpha=False);tex=nodes.new('ShaderNodeTexImage');tex.image=image;nodes.active=tex
    scene.render.engine='CYCLES';scene.cycles.samples=1;scene.render.bake.margin=12
    bpy.ops.object.bake(type='EMIT')
    image.filepath_raw=str(EXPORT/'P90FoxFur.png');image.file_format='PNG';image.save();image.pack()
    links.new(tex.outputs['Color'],bs.inputs['Base Color']);links.new(bs.outputs['BSDF'],output.inputs['Surface'])
paint_skin_texture(skin)

for o in parts:
    o.parent=rig;mod=o.modifiers.new('Fox skin deformation','ARMATURE');mod.object=rig;mod.use_deform_preserve_volume=True
mesh_objects=list(parts)
rig.animation_data_create();rest={b.name:b.matrix_local.to_quaternion() for b in armature.bones};actions=[]
def rotate(name,x=0,y=0,z=0):
    p=rig.pose.bones[name];p.rotation_mode='QUATERNION';q=Euler(tuple(math.radians(v) for v in (x,y,z)),'XYZ').to_quaternion()
    p.rotation_quaternion=rest[name].inverted()@q@rest[name]
def reset():
    for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0)
def action(name,end,pose,loop=False):
    a=bpy.data.actions.new('Fox_'+name);a.use_fake_user=True;rig.animation_data.action=a
    for frame in range(1,end+1):
        scene.frame_set(frame);reset();pose((frame-1)/(end-1))
        if name.startswith('Roll'):
            bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
            floor=min((o.evaluated_get(deps).matrix_world@Vector(c)).z for o in mesh_objects for c in o.evaluated_get(deps).bound_box)
            rig.pose.bones['Hips'].location.y+=max(0,.015-floor)
        for p in rig.pose.bones:
            p.keyframe_insert(data_path='location',frame=frame,group=p.name);p.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=p.name)
    a['loop']=loop;actions.append({'name':name,'start':1,'end':end,'loop':loop});return a
def idle(t):
    w=math.sin(t*math.tau);rig.pose.bones['Hips'].location.y=.01*w
    rotate('Spine',2+w);rotate('Head',-2-w*.5);rotate('TailBase',0,0,w*7);rotate('TailTip',w*5)
    for side in ['L','R']:rotate('UpperArm.'+side,-7);rotate('Forearm.'+side,-14)
idle_action=action('Idle',61,idle,True)
def walk(t,kind):
    w=math.sin(t*math.tau);back=kind=='WalkBackward';strafe=kind.startswith('Strafe')
    rig.pose.bones['Hips'].location.y=.018*math.sin(t*math.tau*2)
    rotate('Spine',-4 if back else 5);rotate('TailBase',0,0,w*10)
    for side,phase in [('L',w),('R',-w)]:
        if strafe:
            sign=-1 if kind=='StrafeLeft' else 1
            rotate('Thigh.'+side,3,-phase*23*sign);bend=8+max(0,phase)*25
        else:
            rotate('Thigh.'+side,phase*(27 if back else -34));bend=7+max(0,phase if back else -phase)*(27 if back else 56)
        rotate('Shin.'+side,bend);rotate('Foot.'+side,-bend*.65)
        rotate('UpperArm.'+side,phase*(16 if back else 26));rotate('Forearm.'+side,-30)
    rotate('Chest',0,0,w*4)
for name,end in [('RunForward',23),('WalkBackward',29),('StrafeLeft',29),('StrafeRight',29)]:action(name,end,lambda t,n=name:walk(t,n),True)
def turning(t,sign):
    idle(t);w=math.sin(t*math.tau)
    for side,p in [('L',w),('R',-w)]:
        rotate('Thigh.'+side,-max(0,p)*15,sign*p*8);rotate('Shin.'+side,max(0,p)*27);rotate('Foot.'+side,-max(0,p)*12)
action('TurnLeft',25,lambda t:turning(t,-1),True);action('TurnRight',25,lambda t:turning(t,1),True)
def roll(t,x,y):
    tuck=min(1,t/.12,(1-t)/.14);tuck=max(0,tuck)
    # A complete 360-degree hip rotation, sampled every frame, with tucked limbs.
    angle=360*(t*t*(3-2*t));rotate('Hips',angle*y,-angle*x,0)
    rig.pose.bones['Hips'].location.y=.35*tuck
    rotate('Spine',40*tuck);rotate('Chest',15*tuck);rotate('Head',20*tuck)
    for side in ['L','R']:
        rotate('Thigh.'+side,-75*tuck);rotate('Shin.'+side,112*tuck);rotate('Foot.'+side,-40*tuck)
        rotate('UpperArm.'+side,-105*tuck);rotate('Forearm.'+side,-65*tuck)
    rotate('TailBase',-35*tuck);rotate('TailTip',-35*tuck)
for name,x,y in [('RollForward',0,1),('RollBackward',0,-1),('RollLeft',-1,0),('RollRight',1,0)]:action(name,16,lambda t,x=x,y=y:roll(t,x,y))
def hold(t=0):
    rotate('UpperArm.R',-45,0,8);rotate('Forearm.R',-50);rotate('UpperArm.L',-26,0,-8);rotate('Forearm.L',-65)
action('Hold',31,hold,True)
def charge(t):
    hold();rotate('UpperArm.R',-45+160*t,0,8+15*t);rotate('Forearm.R',-50+135*t);rotate('Chest',0,0,17*t);rotate('Head',0,0,-10*t)
action('Charge',34,charge)
def throwing(t):
    hold();keys=[(0,115,85,17),(.14,-78,8,-15),(.42,-32,-10,-8),(1,-45,-50,0)]
    for a,b in zip(keys,keys[1:]):
        if t<=b[0]:
            u=(t-a[0])/(b[0]-a[0]);vals=[a[j]+(b[j]-a[j])*u for j in (1,2,3)];break
    rotate('UpperArm.R',vals[0],0,10);rotate('Forearm.R',vals[1]);rotate('Chest',0,0,vals[2]);rotate('UpperArm.L',-45,0,-12);rotate('Forearm.L',-30)
action('Throw',15,throwing);action('Feint',16,lambda t:charge(math.sin(math.pi*t)*.8))
def catch(t):
    for side in ['L','R']:rotate('UpperArm.'+side,-72);rotate('Forearm.'+side,-12)
    rotate('Spine',5)
action('Catch',31,catch,True)
def air(t):
    rotate('Thigh.L',-22);rotate('Thigh.R',8);rotate('Shin.L',35);rotate('Shin.R',25)
    rotate('UpperArm.L',-30,0,-20);rotate('UpperArm.R',-30,0,20);rotate('TailBase',-15)
action('Airborne',31,air,True)
rig.animation_data.action=idle_action;scene.frame_start=1;scene.frame_end=61;scene.frame_set(1)
# Limit all-action baking to this rig's actions; original robot actions are retained but temporarily unmarked.
old_flags=[]
for a in bpy.data.actions:
    if not a.name.startswith('Fox_'):old_flags.append((a,a.use_fake_user));a.use_fake_user=False
bpy.ops.object.select_all(action='DESELECT')
for o in mesh_objects:o.select_set(True)
rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(EXPORT/'P90Fox.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,
    add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='AUTO')
for a,value in old_flags:a.use_fake_user=value
(SOURCE/'P90Fox-actions.json').write_text(json.dumps(actions,indent=2),encoding='utf-8')
studio=bpy.data.collections.new('Fox_PreviewStudio');scene.collection.children.link(studio)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015));floor=bpy.context.object;floor.name='Fox studio floor';floor.data.materials.append(material('Fox_Studio',(.07,.10,.13)))
for c in list(floor.users_collection):c.objects.unlink(floor)
studio.objects.link(floor)
for name,loc,power,size in [('Fox key',(-3,-4,5),500,4),('Fox rim',(2,2,4),650,3),('Fox fill',(3,-2,2),150,3)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    light=bpy.data.objects.new(name,data);studio.objects.link(light);light.location=loc;light.rotation_euler=(Vector((0,0,1))-light.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('Fox preview');camera=bpy.data.objects.new('Fox preview',data);studio.objects.link(camera)
camera.location=(3,-6,2.9);camera.rotation_euler=(Vector((0,0,1.1))-camera.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=2.85;scene.camera=camera
scene.world=bpy.data.worlds.new('Fox studio world');scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.15,.2,.25,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.4
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=0;scene.view_settings.gamma=1
scene.render.resolution_x=1000;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(SOURCE/'P90Fox-preview.png')
scene['README']='Continuous welded fox skin and tailored tunic. 30 fps. Full rolls, directional gait, layered upper-body actions. Unity drives independent pelvis/aim yaw.'
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':area.spaces.active.region_3d.view_distance=3.4;area.spaces.active.region_3d.view_location=(0,0,1.1);area.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'P90Fox.blend'))
result={'blend':str(SOURCE/'P90Fox.blend'),'actions':len(actions),'skin_vertices':len(skin.data.vertices),'bones':len(armature.bones),'meshes':len(mesh_objects)}
