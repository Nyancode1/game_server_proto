"""Renders the whole arena from the real collision data, dressed with the Blender kit the way Unity does it.

Run: blender --background --factory-startup --python ArtSource/Blender/render_arena_preview.py
Reads the boxes and ramps straight out of Assets/DodgeballPrototype/Shared/ArenaMap.cs, so the picture
always shows what the server collides with. Writes ArtSource/MapDesign/arena-v4-render-*.png.
Not used by the game: it is only a way to look at the map without opening Unity.
"""
import bpy, re, math
from pathlib import Path

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
KIT = ROOT / 'Assets/DodgeballPrototype/Resources/ArenaKit'
OUT = ROOT / 'ArtSource/MapDesign'
src = (ROOT / 'Assets/DodgeballPrototype/Shared/ArenaMap.cs').read_text(encoding='utf-8')
num = r'(-?[\d.]+)f?'
boxes = [(n, float(x), float(z), float(sx), float(sz), float(h), p == 'true') for n, x, z, sx, sz, h, p in
         re.findall(r'B\("([^"]+)",' + ','.join([num] * 5) + r',(true|false)\)', src)]
ramps = [(float(x), float(a), float(b), float(w), float(h)) for x, a, b, w, h in
         re.findall(r'new ArenaRamp\("[^"]+",' + ','.join([num] * 5) + r'\)', src)]
HALF = float(re.search(r'HalfSize=(\d+)f', src).group(1))
print('boxes', len(boxes), 'ramps', len(ramps))

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def mat(name, rgb, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = .6
    if emit:
        b.inputs['Emission Color'].default_value = (*rgb, 1); b.inputs['Emission Strength'].default_value = emit
    return m
# Same colours as ArenaView.cs (linear-ish approximations of the sRGB values used there).
WALL, TRIM, DARK = (.28, .35, .39), (.52, .65, .68), (.045, .065, .09)
CYAN, CORAL = (.12, .85, .92), (1, .35, .24)
CONTAINERS = [(.62, .24, .12), (.15, .38, .55), (.72, .52, .14)]

def cube(name, loc, size, m):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object
    o.name = name; o.scale = size; o.data.materials.append(m); return o

def kind_of(n, platform):
    n = n.lower()
    for key, kind in (('container', 'Container'), ('crate', 'Crate'), ('bridge', 'Bridge'), ('half wall', 'HalfWall'),
                      ('fountain rim', 'FountainRim'), ('statue', 'Statue'), ('lamp', 'LampPost'), ('bench', 'Bench')):
        if key in n: return kind
    return 'Platform' if platform else 'Wall'

def place(name, kind, cx, cz, sx, sz, h, palette):
    bpy.ops.import_scene.fbx(filepath=str(KIT / (kind + '.fbx')))
    o = bpy.context.selected_objects[0]
    # Bake whatever axis rotation/scale the FBX import added, so the scale below acts on world axes.
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.context.view_layer.update()
    # The FBX is a unit cube in Unity axes; after import it is a unit cube again in Blender axes.
    turn = kind in ('Wall', 'Container', 'Bridge', 'HalfWall', 'FountainRim', 'Bench') and sz > sx * 1.2
    if turn:
        o.rotation_euler = (0, 0, math.pi / 2); bpy.context.view_layer.update()
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    dx, dy, dz = o.dimensions
    lx, ly = sx, sz
    o.scale = (o.scale[0] * lx / dx, o.scale[1] * ly / dy, o.scale[2] * h / dz)
    o.location = (cx, cz, h / 2)
    bpy.context.view_layer.update()
    lo = [min((o.matrix_world @ v.co)[i] for v in o.data.vertices) for i in range(3)]
    hi = [max((o.matrix_world @ v.co)[i] for v in o.data.vertices) for i in range(3)]
    o.location = (o.location[0] + cx - (lo[0] + hi[0]) / 2, o.location[1] + cz - (lo[1] + hi[1]) / 2, o.location[2] - lo[2])
    for slot in o.material_slots:
        n = slot.material.name if slot.material else ''
        role = 'accent' if 'Accent' in n else 'trim' if 'Trim' in n else 'dark' if 'Dark' in n else 'base'
        slot.material = palette[role]
    o.name = name

team = lambda z: mat('Cyan', CYAN, 1.5) if z < -.5 else mat('Coral', CORAL, 1.2) if z > .5 else mat('Trim', TRIM)
for i, (n, x, z, sx, sz, h, platform) in enumerate(boxes):
    kind = kind_of(n, platform)
    pal = {'base': mat('Wall', WALL), 'trim': mat('Trim', TRIM), 'accent': team(z), 'dark': mat('Dark', DARK)}
    if kind == 'Container':
        k = abs(round(x * 3 + z * 7)) % 3
        pal.update(base=mat('Cont%d' % k, CONTAINERS[k]), trim=mat('Cont%d' % ((k + 1) % 3), CONTAINERS[(k + 1) % 3]), accent=mat('Trim', TRIM))
    elif kind == 'Crate': pal.update(base=mat('Wood', (.45, .3, .17)), trim=mat('WoodLight', (.6, .42, .24)))
    elif kind == 'FountainRim': pal.update(base=mat('Stone', (.62, .64, .66)), trim=mat('StoneLight', (.8, .81, .82)))
    elif kind == 'Statue': pal.update(base=mat('Stone', (.62, .64, .66)), trim=mat('StoneLight', (.8, .81, .82)), accent=mat('Gold', (.95, .72, .25), 1))
    elif kind == 'LampPost': pal.update(trim=mat('Pole', (.25, .28, .31)), accent=mat('Lamp', (1, .9, .65), 6))
    elif kind == 'Bench': pal.update(trim=mat('WoodLight', (.6, .42, .24)))
    elif kind == 'Bridge': pal.update(accent=mat('Trim', TRIM))
    place(n, kind, x, z, sx, sz, h, pal)

# Ramps: wedge meshes, same as ArenaView.RampMesh.
for i, (x, z0, z1, w, h) in enumerate(ramps):
    l, r = x - w / 2, x + w / 2
    verts = [(l, z0, 0), (r, z0, 0), (l, z1, 0), (r, z1, 0), (l, z1, h), (r, z1, h)]
    faces = [(0, 1, 5, 4), (0, 4, 2), (1, 3, 5), (2, 4, 5, 3), (0, 2, 3, 1)]
    me = bpy.data.meshes.new('ramp%d' % i); me.from_pydata(verts, [], faces); me.update()
    o = bpy.data.objects.new('Ramp %d' % i, me); scene.collection.objects.link(o); o.data.materials.append(mat('Trim', TRIM))

# Boundary walls and zone floors (ArenaView.BuildZones).
for name, loc, size in (('N', (0, HALF, 2), (HALF * 2 + 1, 1, 4)), ('S', (0, -HALF, 2), (HALF * 2 + 1, 1, 4)),
                        ('W', (-HALF, 0, 2), (1, HALF * 2 - 1, 4)), ('E', (HALF, 0, 2), (1, HALF * 2 - 1, 4))):
    cube('Boundary ' + name, loc, size, mat('Wall', WALL))
h = HALF - .5
cube('Court', (0, 0, -.3), (HALF * 2 + 1, HALF * 2 + 1, .6), mat('Floor', (.12, .17, .21)))
cube('Floor yard', (-(9 + h) / 2, 0, .003), (h - 9, 30, .006), mat('Yard', (.22, .16, .11)))
cube('Floor centre', (0, 0, .003), (18, 30, .006), mat('Steel', (.1, .13, .17)))
cube('Floor plaza', ((9 + h) / 2, 0, .003), (h - 9, 30, .006), mat('Plaza', (.38, .42, .45)))
cube('Floor south', (0, -(15 + h) / 2, .003), (2 * h, h - 15, .006), mat('BaseA', (.06, .2, .24)))
cube('Floor north', (0, (15 + h) / 2, .003), (2 * h, h - 15, .006), mat('BaseB', (.26, .1, .09)))
for z in (-14.6, 14.6):
    x = -h + .5
    while x < -9.5:
        cube('Hazard', (x, z, .009), (.55, .5, .006), mat('Hazard', (.95, .68, .12), .5)); x += 1.2
x = 9 + 1.5
while x < h:
    cube('Tile X', (x, 0, .008), (.035, 30, .006), mat('Groove', (.27, .31, .34))); x += 1.5
z = -15 + 1.5
while z < 15:
    cube('Tile Z', ((9 + h) / 2, z, .008), (h - 9, .035, .006), mat('Groove', (.27, .31, .34))); z += 1.5
cube('Fountain water', (17, 0, .12), (4.4, 5.2, .02), mat('Water', (.12, .5, .75), .6))
cube('South baseline', (0, -15.2, .012), (2 * h, .12, .006), mat('Cyan', CYAN, 1.5))
cube('North baseline', (0, 15.2, .012), (2 * h, .12, .006), mat('Coral', CORAL, 1.2))

# Light, world, cameras.
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); scene.collection.objects.link(sun)
sun.data.energy = 3.2; sun.rotation_euler = (math.radians(42), 0, math.radians(-35))
scene.world = bpy.data.worlds.new('World'); scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.06, .09, .13, 1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value = 1.6
scene.render.engine = 'BLENDER_EEVEE'
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); scene.collection.objects.link(cam); scene.camera = cam

def shot(path, loc, rot, lens=30, ortho=None, res=(1600, 1000)):
    cam.location = loc; cam.rotation_euler = [math.radians(a) for a in rot]
    cam.data.type = 'ORTHO' if ortho else 'PERSP'
    if ortho: cam.data.ortho_scale = ortho
    cam.data.lens = lens
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = str(OUT / path); bpy.ops.render.render(write_still=True)

shot('arena-v4-render-top.png', (0, 0, 60), (0, 0, 0), ortho=50, res=(1200, 1200))
shot('arena-v4-render-from-A.png', (0, -34, 15), (66, 0, 0), lens=24)            # behind team A's spawn
shot('arena-v4-render-yard.png', (-6, -13, 3.2), (82, 0, 58), lens=22)            # player eye level, into the yard
shot('arena-v4-render-plaza.png', (6, -13, 3.2), (82, 0, -50), lens=22)           # player eye level, into the plaza
print('ARENA_PREVIEW_OK')
