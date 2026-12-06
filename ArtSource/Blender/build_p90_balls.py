"""P90 ball skins (shop tab "Ball"; the host's pick is the room's ball).

Run: blender --factory-startup -b --python ArtSource/Blender/build_p90_balls.py
Each ball is radius 1 at the origin; the game scales it to ArenaMap.BallRadius. Exported to
Assets/DodgeballPrototype/Resources/Balls/Ball<index>.fbx. Material names say what the game does with them:
Main (tinted while thrown / pulled / about to burst), Second, Dark, Glow (emissive).
"""
import bpy, bmesh, math
from pathlib import Path
from mathutils import Vector

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
EXPORT = ROOT / 'Assets/DodgeballPrototype/Resources/Balls'
SOURCE = ROOT / 'ArtSource/Blender'
EXPORT.mkdir(parents=True, exist_ok=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
scene = bpy.context.scene

def material(name, color, emit=0, rough=.5):
    m = bpy.data.materials.new(name); m.use_nodes = True; bs = m.node_tree.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value = (*color, 1); bs.inputs['Roughness'].default_value = rough
    if emit: bs.inputs['Emission Color'].default_value = (*color, 1); bs.inputs['Emission Strength'].default_value = emit
    m.diffuse_color = (*color, 1); return m

def ball(name, mats, assign, segments=256, rings=128):
    """UV sphere; assign(point) -> material slot index decides each face's material from its centre."""
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1)
    me = bpy.data.meshes.new(name); obj = bpy.data.objects.new(name, me); scene.collection.objects.link(obj)
    for m in mats: me.materials.append(m)
    for f in bm.faces: f.material_index = assign(f.calc_center_median().normalized()); f.smooth = True
    bm.to_mesh(me); bm.free(); return obj

def ring(name, axis_rot, radius, minor, mat, segments=96):
    bm = bmesh.new(); loops = []
    for i in range(segments):
        a = i / segments * math.tau; loop = []
        for k in range(12):
            b = k / 12 * math.tau; r = radius + minor * math.cos(b)
            loop.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(b))))
        loops.append(loop)
    for i in range(segments):
        for k in range(12):
            a, b = loops[i], loops[(i + 1) % segments]; bm.faces.new((a[k], b[k], b[(k + 1) % 12], a[(k + 1) % 12]))
    for v in bm.verts: v.co.rotate(axis_rot)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    obj = bpy.data.objects.new(name, me); scene.collection.objects.link(obj); me.materials.append(mat); return obj

from mathutils import Euler
built = []
# 0 Classic: orange rubber dodgeball with two dark grooves.
o = ball('Ball0', [material('Ball_Main', (1, .5, .08), rough=.6), material('Ball_Dark', (.35, .12, .03))],
         lambda p: 1 if abs(p.z) < .035 or abs(p.x) < .035 else 0)
built.append([o])
# 1 Volley: three-colour curved panels.
def volley(p):
    a = sorted([abs(p.x), abs(p.y), abs(p.z)], reverse=True)
    if a[0] - a[1] < .03: return 3
    k = [abs(p.x), abs(p.y), abs(p.z)].index(a[0])
    return k
built.append([ball('Ball1', [material('Ball_Main', (.95, .95, .92)), material('Ball_Second', (.1, .3, .75)),
                             material('Ball_Second2', (1, .8, .15)), material('Ball_Dark', (.2, .22, .3))], volley)])
# 2 Street: basketball with black lines (equator, meridian, two curves).
def street(p):
    if abs(p.z) < .025 or abs(p.x) < .025: return 1
    if abs(abs(p.y) - .72 + .25 * p.z * p.z) < .025: return 1
    return 0
built.append([ball('Ball2', [material('Ball_Main', (.9, .4, .1), rough=.75), material('Ball_Dark', (.06, .05, .05))], street)])
# 3 Tennis: lime felt with the white curving seam.
def tennis(p):
    t = math.atan2(p.y, p.x); seam = .55 * math.sin(2 * t)
    return 1 if abs(p.z - seam * (1 - p.z * p.z) ** .5) < .045 else 0
built.append([ball('Ball3', [material('Ball_Main', (.8, .95, .2), rough=.9), material('Ball_Second', (.97, .97, .95))], tennis)])
# 4 Neon: dark glossy shell, glowing magenta and cyan rings.
shell = ball('Ball4', [material('Ball_Dark', (.06, .05, .1), rough=.2), material('Ball_Glow', (1, .25, .64), 4)],
             lambda p: 1 if abs(p.z) < .06 else 0)
r1 = ring('Ball4 ring', Euler((math.radians(90), 0, 0)), 1.0, .045, material('Ball_Glow2', (.13, .83, .93), 4))
built.append([shell, r1])

for i, objs in enumerate(built):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active; obj.name = 'Ball%d' % i
    bpy.ops.export_scene.fbx(filepath=str(EXPORT / ('Ball%d.fbx' % i)), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    obj.location.x = (i - 2) * 2.6; obj.rotation_euler = (math.radians(20), math.radians(-25), 0)
cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); scene.collection.objects.link(cam)
cam.location = (0, -15, 2); cam.rotation_euler = (math.radians(83), 0, 0); cam.data.lens = 45; scene.camera = cam
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(30))
scene.collection.objects.link(sun)
scene.render.engine = 'BLENDER_EEVEE'; scene.render.resolution_x, scene.render.resolution_y = 1600, 420
scene.world = bpy.data.worlds.new('World'); scene.world.color = (.05, .06, .09)
scene.render.filepath = str(SOURCE / 'P90Balls-preview.png'); bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / 'P90Balls.blend'))
print('BALLS', len(built))
