"""P90 arena building kit. Run: blender --background --factory-startup --python build_p90_arena_kit.py

Every piece fits exactly inside a 1 x 1 x 1 m cube centred on the origin. Unity scales each piece
to the size of the collision box it decorates (ArenaMap.Boxes), so what you see never sticks out of
what the server collides with. Material slot names (P90_Base / Trim / Accent / Dark) are replaced
with the arena's own materials at runtime, so the team colours stay in one place (ArenaView.cs).
"""
import bpy, bmesh, json
from pathlib import Path

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
OUT = ROOT / 'ArtSource/Blender'
EXPORT = ROOT / 'Assets/DodgeballPrototype/Resources/ArenaKit'
EXPORT.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'

def material(name, color, rough=.6, metal=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*color, 1)
    bsdf = m.node_tree.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = rough; bsdf.inputs['Metallic'].default_value = metal
    return m
MAT = {
    'base': material('P90_Base', (.30, .37, .41)),
    'trim': material('P90_Trim', (.62, .72, .75), .45),
    'accent': material('P90_Accent', (.10, .80, .90), .35),
    'dark': material('P90_Dark', (.05, .07, .10), .5, .3),
}

def block(parts, lo, hi, mat, bevel=0.0):
    """Axis-aligned block from lo to hi (x, y, z), optional bevel. Z is up in Blender."""
    lo, hi = [min(a, b) for a, b in zip(lo, hi)], [max(a, b) for a, b in zip(lo, hi)]
    for i in range(3):
        assert -.5001 <= lo[i] and hi[i] <= .5001, ('piece leaves the unit cube', lo, hi)
    mesh = bpy.data.meshes.new('part'); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co.x = lo[0] if v.co.x < 0 else hi[0]
        v.co.y = lo[1] if v.co.y < 0 else hi[1]
        v.co.z = lo[2] if v.co.z < 0 else hi[2]
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', profile=.7)
    bm.to_mesh(mesh); bm.free()
    obj = bpy.data.objects.new('part', mesh); scene.collection.objects.link(obj)
    obj.data.materials.append(MAT[mat]); parts.append(obj)
    return obj

def finish(name, parts):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts: p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join(); obj = bpy.context.object; obj.name = name; obj.data.name = name
    for poly in obj.data.polygons: poly.use_smooth = False
    return obj

pieces = {}
Z0 = -.5  # floor of the unit cube

# --- Wall: concrete cover wall with plinth, panel grooves and a lit top cap -------------------
p = []
block(p, (-.5, -.5, -.5), (.5, .5, -.42), 'dark', .01)                 # plinth
block(p, (-.48, -.44, -.42), (.48, .44, .43), 'base', .02)             # body
block(p, (-.5, -.5, .43), (.5, .5, .5), 'accent', .01)                 # lit cap
for x in (-.3, -.1, .1, .3):                                           # vertical grooves, both faces
    for y in (-.452, .44):
        block(p, (x - .012, y, -.36), (x + .012, y + .012, .37), 'dark')
for y in (-.46, .44):                                                  # mid trim band
    block(p, (-.47, y, .02), (.47, y + .02, .07), 'trim')
pieces['Wall'] = finish('P90_Wall', p)

# --- Tower: pillar with corner posts and two light bands ---------------------------------------
p = []
block(p, (-.42, -.42, -.5), (.42, .42, .46), 'base', .02)
for sx in (-1, 1):
    for sy in (-1, 1):
        block(p, (sx * .5, sy * .5, -.5), (sx * .36, sy * .36, .5), 'dark', .01)
for z in (-.18, .22):
    block(p, (-.44, -.44, z), (.44, .44, z + .05), 'accent')
block(p, (-.46, -.46, .44), (.46, .46, .5), 'trim', .01)
pieces['Tower'] = finish('P90_Tower', p)

# --- Platform: raised deck with a walkable tread, edge light and support posts -----------------
p = []
block(p, (-.46, -.46, -.5), (.46, .46, .40), 'base', .015)             # body
for sx in (-1, 1):
    for sy in (-1, 1):
        block(p, (sx * .5, sy * .5, -.5), (sx * .40, sy * .40, .40), 'dark', .01)
block(p, (-.5, -.5, .40), (.5, .5, .44), 'accent')                     # edge light strip
block(p, (-.5, -.5, .44), (.5, .5, .5), 'trim', .008)                  # tread
for x in (-.2, .2):                                                    # recessed side panels
    for y in (-.47, .46):
        block(p, (x - .12, y, -.35), (x + .12, y + .01, .25), 'dark')
pieces['Platform'] = finish('P90_Platform', p)

# --- Barricade: low jumpable block with hazard stripes ----------------------------------------
p = []
block(p, (-.5, -.47, -.5), (.5, .47, .32), 'base', .02)
block(p, (-.5, -.5, .32), (.5, .5, .5), 'trim', .015)
for i in range(6):
    x = -.42 + i * .15
    for y in (-.51, .50):
        y0, y1 = (-.5, -.47) if y < 0 else (.47, .5)
        block(p, (x, y0, -.3), (x + .07, y1, .2), 'accent' if i % 2 == 0 else 'dark')
pieces['Barricade'] = finish('P90_Barricade', p)

# ---------------- Arena v4 zone pieces ----------------
# Container (yard): corrugated shipping box. Long axis = X; Unity turns it for Z-long boxes.
p = []
block(p, (-.5, -.5, -.5), (.5, .5, .5), 'base', .01)
for i in range(13):                                                    # corrugation ribs, both long faces
    x = -.45 + i * .075
    for y0, y1 in ((-.5, -.47), (.47, .5)):
        block(p, (x, y0, -.44), (x + .03, y1, .44), 'trim')
for y0, y1 in ((-.5, -.46), (.46, .5)):                                # top/bottom rails
    block(p, (-.5, y0, .44), (.5, y1, .5), 'trim'); block(p, (-.5, y0, -.5), (.5, y1, -.44), 'trim')
block(p, (.47, -.42, -.44), (.5, .42, .44), 'trim')                    # door end
for y in (-.21, .21):
    block(p, (.465, y - .012, -.44), (.5, y + .012, .44), 'dark')      # door seams / lock bars
for y in (-.3, -.12, .12, .3):
    block(p, (.46, y - .01, -.38), (.5, y + .01, .38), 'accent')
block(p, (-.5, -.42, -.44), (-.47, .42, .44), 'trim')
pieces['Container'] = finish('P90_Container', p)

# Crate (yard): wooden plank crate with a cross brace. Top is flat: players stand on it.
p = []
block(p, (-.46, -.46, -.5), (.46, .46, .46), 'base', .01)
for sx in (-1, 1):
    for sy in (-1, 1):
        block(p, (sx * .5, sy * .5, -.5), (sx * .4, sy * .4, .5), 'trim', .008)
for z in (-.25, 0, .25):                                               # plank gaps
    for y0, y1 in ((-.47, -.46), (.46, .47)):
        block(p, (-.4, y0, z - .01), (.4, y1, z + .01), 'dark')
block(p, (-.4, -.48, -.42), (.4, -.46, -.34), 'trim'); block(p, (-.4, .46, -.42), (.4, .48, -.34), 'trim')
block(p, (-.46, -.46, .46), (.46, .46, .5), 'trim')
pieces['Crate'] = finish('P90_Crate', p)

# Fountain rim (plaza): stone coping with a water channel on the inner half of the top.
p = []
block(p, (-.5, -.5, -.5), (.5, .5, .38), 'base', .02)
block(p, (-.5, -.5, .38), (.5, .5, .5), 'trim', .015)
block(p, (-.48, -.5, -.42), (.48, -.47, -.3), 'dark'); block(p, (-.48, .47, -.42), (.48, .5, -.3), 'dark')
pieces['FountainRim'] = finish('P90_FountainRim', p)

# Statue (plaza): plinth with a stacked abstract figure; everything stays inside the collision box.
p = []
block(p, (-.5, -.5, -.5), (.5, .5, -.25), 'trim', .02)
block(p, (-.42, -.42, -.25), (.42, .42, -.18), 'dark')
block(p, (-.3, -.3, -.18), (.3, .3, .2), 'base', .04)
block(p, (-.36, -.22, .2), (.36, .22, .3), 'base', .03)
block(p, (-.18, -.18, .3), (.18, .18, .5), 'accent', .04)
pieces['Statue'] = finish('P90_Statue', p)

# Lamp post (plaza): thin pole, base and a lit head. Fitted to a 0.8 x 4 x 0.8 m box.
p = []
block(p, (-.5, -.5, -.5), (.5, .5, -.44), 'dark', .02)
block(p, (-.15, -.15, -.44), (.15, .15, .38), 'trim')
block(p, (-.5, -.5, .38), (.5, .5, .42), 'dark')
block(p, (-.42, -.42, .42), (.42, .42, .48), 'accent')
block(p, (-.5, -.5, .48), (.5, .5, .5), 'dark')
pieces['LampPost'] = finish('P90_LampPost', p)

# Bench (plaza, 0.45 m step): seat slats on two legs.
p = []
for sx in (-1, 1):
    block(p, (sx * .42, -.5, -.5), (sx * .3, .5, .3), 'dark')
for i in range(4):
    y = -.48 + i * .25
    block(p, (-.5, y, .3), (.5, y + .2, .5), 'trim', .01)
pieces['Bench'] = finish('P90_Bench', p)

# Bridge (centre): steel deck, lit edges, girder fascia. Walkable top.
p = []
block(p, (-.5, -.5, -.5), (.5, .5, .38), 'base', .005)
for x in [-.45 + i * .1 for i in range(10)]:                           # girder ribs on the long faces
    for y0, y1 in ((-.5, -.48), (.48, .5)):
        block(p, (x, y0, -.45), (x + .02, y1, .3), 'trim')
block(p, (-.5, -.5, .38), (.5, .5, .42), 'accent')
block(p, (-.5, -.5, .42), (.5, .5, .5), 'trim', .004)
for y in (-.25, 0, .25):                                               # deck seams
    block(p, (-.49, y - .004, .499), (.49, y + .004, .5), 'dark')
pieces['Bridge'] = finish('P90_Bridge', p)

# Half wall (1.4 m cover): concrete jersey-style block with a lit band (replaces the 1 m barricade).
p = []
block(p, (-.5, -.5, -.5), (.5, .5, -.3), 'dark', .02)
block(p, (-.5, -.4, -.3), (.5, .4, .42), 'base', .03)
block(p, (-.5, -.5, .42), (.5, .5, .5), 'trim', .015)
for y0, y1 in ((-.42, -.4), (.4, .42)):
    block(p, (-.48, y0, .05), (.48, y1, .14), 'accent')
pieces['HalfWall'] = finish('P90_HalfWall', p)

# --- Export: one FBX per piece, Unity axes (Y up, -Z forward) baked into the mesh -------------
report = {}
for key, obj in pieces.items():
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = EXPORT / (key + '.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    dims = [round(d, 3) for d in obj.dimensions]
    report[key] = {'fbx': str(path), 'dimensions': dims, 'triangles': sum(len(f.vertices) - 2 for f in obj.data.polygons)}

# --- Preview: all four pieces side by side ----------------------------------------------------
# Preview proportions match the game: each piece shown at the size of a typical box it decorates.
SHOW = {'Wall': (5, 1, 2.6), 'Tower': (2, 2, 4), 'Platform': (4, 4, .9), 'Barricade': (3, 1, 1),
        'Container': (6, 2.4, 2.6), 'Crate': (1.4, 1.4, 1.4), 'FountainRim': (6, .8, 1), 'Statue': (1.4, 1.4, 3),
        'LampPost': (.8, .8, 4), 'Bench': (3, 1, .45), 'Bridge': (8, 4, 2.4), 'HalfWall': (3, 1, 1.4)}
order = ['Bridge', 'Container', 'Crate', 'HalfWall', 'Platform', 'Wall', 'Tower', 'Statue', 'FountainRim', 'LampPost', 'Bench', 'Barricade']
x = -14.0
for key in order:
    obj = pieces[key]; sx, sy, sz = SHOW[key]
    obj.scale = (sx, sy, sz); obj.location = (x + sx / 2, 0, sz / 2); x += sx + 1.2
cam_data = bpy.data.cameras.new('cam'); cam = bpy.data.objects.new('cam', cam_data)
scene.collection.objects.link(cam); scene.camera = cam
cam.location = (14.5, -50, 17); cam.rotation_euler = (1.32, 0, 0)
cam_data.lens = 38
sun_data = bpy.data.lights.new('sun', 'SUN'); sun_data.energy = 3.5
sun = bpy.data.objects.new('sun', sun_data); scene.collection.objects.link(sun); sun.rotation_euler = (.8, .2, .6)
floor_mesh = bpy.data.meshes.new('floor'); bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=40); bm.to_mesh(floor_mesh); bm.free()
floor = bpy.data.objects.new('floor', floor_mesh); scene.collection.objects.link(floor); floor.data.materials.append(material('floor', (.12, .17, .21)))
scene.world = bpy.data.worlds.new('world'); scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.35, .4, .46, 1)
scene.render.engine = 'BLENDER_EEVEE'
scene.render.resolution_x, scene.render.resolution_y = 1800, 700
scene.render.filepath = str(OUT / 'P90ArenaKit-preview.png')
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'P90ArenaKit.blend'))
(OUT / 'P90ArenaKit-report.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print('P90_ARENA_KIT', json.dumps(report))
