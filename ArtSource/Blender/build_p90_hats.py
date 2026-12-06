"""P90 shop hats, modelled to sit on the P90Player helmet.

Run: blender --factory-startup -b --python ArtSource/Blender/build_p90_hats.py
Coordinates are relative to the Head joint of the in-game character P90RoundHuman (Blender 0,0,1.26):
its head is a sphere centred at (0,0,.25) with radius .285, so the top is +.535. Front is -Y.
Each hat is exported to Assets/DodgeballPrototype/Resources/Hats/Hat<index>.fbx with the origin on the
Head joint; Unity places it on the head bone. Material names say what the game recolours:
Main (shop colour), Dark (trim), Glow (emissive), Accent (gems).
"""
import bpy, bmesh, math
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
EXPORT = ROOT / 'Assets/DodgeballPrototype/Resources/Hats'
SOURCE = ROOT / 'ArtSource/Blender'
EXPORT.mkdir(parents=True, exist_ok=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
scene = bpy.context.scene
C = (0, 0, .25); R = (.285, .285, .285)

def material(name, color, emit=0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; bs = m.node_tree.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value = (*color, 1); bs.inputs['Roughness'].default_value = .45
    if emit: bs.inputs['Emission Color'].default_value = (*color, 1); bs.inputs['Emission Strength'].default_value = emit
    m.diffuse_color = (*color, 1); return m

MAIN = material('Hat_Main', (.9, .3, .25)); DARK = material('Hat_Dark', (.06, .07, .1))
GLOW = material('Hat_Glow', (1, .92, .55), 3); ACCENT = material('Hat_Accent', (.9, .1, .2), 1)
parts = []

def add(obj, mat, smooth=True, sub=0, bevel=0):
    obj.data.materials.clear(); obj.data.materials.append(mat)
    if bevel: m = obj.modifiers.new('Bevel', 'BEVEL'); m.width = bevel; m.segments = 3
    if sub: m = obj.modifiers.new('Subsurf', 'SUBSURF'); m.levels = sub; m.render_levels = sub
    if smooth:
        for p in obj.data.polygons: p.use_smooth = True
    parts.append(obj); return obj

def mesh_object(name, bm):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    obj = bpy.data.objects.new(name, me); scene.collection.objects.link(obj); return obj

def sphere(name, center, radii, mat, cut_below=None, segments=48, rings=24):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1)
    bmesh.ops.scale(bm, vec=radii, verts=bm.verts); bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    if cut_below is not None:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, cut_below), plane_no=(0, 0, 1), clear_inner=True)
        bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary])
    return add(mesh_object(name, bm), mat)

def torus(name, center, major, minor, mat, scale=(1, 1, 1), segments=64):
    bm = bmesh.new()
    ring = []
    for i in range(segments):
        a = i / segments * math.tau
        circle = []
        for k in range(16):
            b = k / 16 * math.tau
            r = major + minor * math.cos(b)
            circle.append(bm.verts.new((r * math.cos(a) * scale[0], r * math.sin(a) * scale[1], minor * math.sin(b) * scale[2])))
        ring.append(circle)
    for i in range(segments):
        for k in range(16):
            a, b = ring[i], ring[(i + 1) % segments]
            bm.faces.new((a[k], b[k], b[(k + 1) % 16], a[(k + 1) % 16]))
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return add(mesh_object(name, bm), mat)

def cylinder(name, center, radius, depth, mat, segments=32, bevel=.006):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=depth)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return add(mesh_object(name, bm), mat, bevel=bevel)

def tube(name, points, radii, mat, sides=20):
    """Tapered tube along a polyline (horns, stalks, tails)."""
    bm = bmesh.new(); loops = []
    for i, p in enumerate(points):
        p = Vector(p); d = (Vector(points[min(i + 1, len(points) - 1)]) - Vector(points[max(i - 1, 0)])).normalized()
        side = d.cross(Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))).normalized(); up = side.cross(d).normalized()
        loops.append([bm.verts.new(p + (side * math.cos(k / sides * math.tau) + up * math.sin(k / sides * math.tau)) * radii[i]) for k in range(sides)])
    for i in range(len(loops) - 1):
        for k in range(sides):
            a, b = loops[i], loops[i + 1]; bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    bm.faces.new(list(reversed(loops[0]))); bm.faces.new(loops[-1])
    return add(mesh_object(name, bm), mat)

def dome_height(z):  # helmet horizontal radii at height z above the joint
    t = max(0, 1 - ((z - C[2]) / R[2]) ** 2) ** .5
    return R[0] * t, R[1] * t

def cap():
    # Crown of the cap: a shell just over the top half of the helmet, panels meeting at a button.
    sphere('Cap crown', (0, C[1], C[2] + .015), (R[0] + .017, R[1] + .02, R[2] + .01), MAIN, cut_below=C[2] + .07)
    rx, ry = dome_height(C[2] + .07)
    torus('Cap band', (0, C[1], C[2] + .075), 1, .018, DARK, scale=(rx + .015, ry + .025, 1))
    # Brim: the front half of a flat oval disc out of the front (-Y), slightly tipped down.
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=1, radius2=1, depth=.022)
    bmesh.ops.scale(bm, vec=(.24, .23, 1), verts=bm.verts)
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, .01, 0), plane_no=(0, 1, 0), clear_outer=True)
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary])
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-10), 3, 'X'), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, -ry + .03, C[2] + .075), verts=bm.verts)
    add(mesh_object('Cap brim', bm), MAIN, smooth=False, bevel=.008)
    sphere('Cap button', (0, C[1], C[2] + R[2] + .022), (.03, .03, .018), DARK, segments=16, rings=8)

def headband():
    z = C[2] + .085; rx, ry = dome_height(z)
    torus('Band', (0, C[1], z), 1, .03, MAIN, scale=(rx + .012, ry + .012, 1.25))
    sphere('Knot', (0, C[1] + ry + .03, z), (.045, .03, .04), MAIN, segments=16, rings=10)
    for side in (-1, 1):
        tube('Tail', [(side * .01, C[1] + ry + .04, z), (side * .05, C[1] + ry + .1, z - .06), (side * .08, C[1] + ry + .13, z - .16)],
             [.022, .02, .012], MAIN)

def horns():
    for side in (-1, 1):
        base = Vector((side * .16, C[1] - .02, C[2] + .22))
        pts = [base + Vector((side * .07 * t + side * .06 * t * t, -.02 * t, .27 * t - .07 * t * t)) for t in (0, .25, .5, .75, 1)]
        tube('Horn', pts, [.07, .058, .043, .025, .004], MAIN)
        torus('Horn ring', tuple(base + Vector((0, 0, .01))), .056, .012, DARK)

def antenna():
    top = C[2] + R[2] - .01
    cylinder('Base', (0, C[1], top + .012), .055, .03, DARK)
    coil = [(math.cos(t * 9) * .02, C[1] + math.sin(t * 9) * .02, top + .03 + t * .09) for t in [i / 40 for i in range(41)]]
    tube('Spring', coil, [.006] * len(coil), DARK, sides=8)
    tube('Stalk', [(0, C[1], top + .12), (0, C[1] + .01, top + .2), (0, C[1] + .03, top + .27)], [.008, .007, .006], DARK, sides=10)
    sphere('Bulb', (0, C[1] + .03, top + .31), (.045, .045, .045), GLOW, segments=24, rings=12)

def halo():
    torus('Halo', (0, C[1], C[2] + .47), .21, .024, GLOW)

def crown():
    z0 = C[2] + .21; rx, ry = dome_height(z0)
    radius, spikes, seg = rx * .92, 5, 80
    bm = bmesh.new(); bottom, top = [], []
    for i in range(seg):
        a = i / seg * math.tau; phase = (i / seg * spikes) % 1
        h = .07 + .07 * max(0, 1 - abs(phase - .5) * 4)  # points rise between the gems
        bottom.append(bm.verts.new((math.sin(a) * radius, C[1] - math.cos(a) * radius * .95, z0)))
        top.append(bm.verts.new((math.sin(a) * radius * 1.06, C[1] - math.cos(a) * radius * 1.01, z0 + h)))
    for i in range(seg):
        j = (i + 1) % seg; bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
    obj = mesh_object('Crown', bm); s = obj.modifiers.new('Thickness', 'SOLIDIFY'); s.thickness = .014
    add(obj, MAIN)
    torus('Crown rim', (0, C[1], z0 + .012), 1, .014, MAIN, scale=(radius + .004, radius * .95 + .004, 1))
    for i in range(spikes):
        a = (i + .5) / spikes * math.tau
        sphere('Crown tip', (math.sin(a) * radius * 1.06, C[1] - math.cos(a) * radius * 1.01, z0 + .148), (.017, .017, .017), MAIN, segments=12, rings=8)
        g = i / spikes * math.tau
        sphere('Gem', (math.sin(g) * (radius + .012), C[1] - math.cos(g) * (radius * .95 + .012), z0 + .04), (.016, .009, .02), ACCENT, segments=12, rings=8)

HATS = [(1, cap), (2, headband), (3, horns), (4, antenna), (5, halo), (6, crown)]
report = []
for index, build in HATS:
    parts.clear(); build()
    for o in parts: o.select_set(False)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.convert(target='MESH')
    bpy.ops.object.join(); hat = bpy.context.view_layer.objects.active; hat.name = 'Hat%d' % index
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.export_scene.fbx(filepath=str(EXPORT / ('Hat%d.fbx' % index)), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    report.append((hat.name, [round(d, 3) for d in hat.dimensions], len(hat.data.polygons)))
    hat.location.x = (index - 3.5) * .8; hat.rotation_euler.z = math.radians(30)
# A helmet stand-in for the preview render, so each hat can be judged on the head.
for index, _ in HATS:
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=1)
    bmesh.ops.scale(bm, vec=R, verts=bm.verts); bmesh.ops.translate(bm, vec=(C[0] + (index - 3.5) * .8, C[1], C[2]), verts=bm.verts)
    o = mesh_object('Helmet %d' % index, bm); o.data.materials.append(material('Helmet', (.82, .9, .91)))
    for p in o.data.polygons: p.use_smooth = True
cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); scene.collection.objects.link(cam)
cam.location = (0, -6.5, 1.9); cam.rotation_euler = (math.radians(73), 0, math.radians(0)); cam.data.lens = 38; scene.camera = cam
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(30))
scene.collection.objects.link(sun)
scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_WORKBENCH'
scene.render.resolution_x, scene.render.resolution_y = 1600, 500
scene.world = bpy.data.worlds.new('World'); scene.world.color = (.05, .06, .09)
scene.render.filepath = str(SOURCE / 'P90Hats-preview.png'); bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / 'P90Hats.blend'))
print('HATS', report)
