"""Adds the RoundHuman_Punch action to P90RoundHuman.blend and re-exports P90RoundHuman.fbx.

Run: blender --background ArtSource/Blender/P90RoundHuman.blend --python ArtSource/Blender/add_p90_punch.py
Uses the same baked two-bone IK helpers as build_p90_round_human.py, so the result is plain
keyframes on the bones: Unity needs no IK at runtime. Safe to run again (it replaces the action).
"""
import bpy, math, json
from mathutils import Vector, Euler, Matrix
from pathlib import Path

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
OUT = ROOT / 'ArtSource/Blender'; ART = ROOT / 'Assets/DodgeballPrototype/Art'
scene = bpy.data.scenes['P90_RoundHuman_Studio']; bpy.context.window.scene = scene
character = bpy.data.collections['RoundHuman_Character']
rig = next(o for o in character.objects if o.type == 'ARMATURE'); arm = rig.data
meshes = [o for o in character.objects if o.type == 'MESH']
rest = {b.name: b.matrix_local.to_quaternion() for b in arm.bones}

def rotate(name, x=0, y=0, z=0):
    pose = rig.pose.bones[name]; pose.rotation_mode = 'QUATERNION'
    q = Euler(tuple(math.radians(v) for v in (x, y, z)), 'XYZ').to_quaternion()
    pose.rotation_quaternion = rest[name].inverted() @ q @ rest[name]
def point_bone(name, head, direction):
    b = arm.bones[name]; q = (b.tail_local - b.head_local).rotation_difference(direction) @ rest[name]
    rig.pose.bones[name].matrix = Matrix.LocRotScale(head, q, Vector((1, 1, 1)))
    bpy.context.view_layer.update()
def limb(upper, lower, end, target, pole, hand_direction=None):
    bpy.context.view_layer.update(); a = rig.pose.bones[upper].head.copy(); target = Vector(target)
    l1 = arm.bones[upper].length; l2 = arm.bones[lower].length; delta = target - a
    d = max(.02, min(delta.length, l1 + l2 - .001)); direction = delta.normalized(); target = a + direction * d
    bend = Vector(pole) - a; bend = (bend - direction * bend.dot(direction)).normalized()
    along = (l1 * l1 - l2 * l2 + d * d) / (2 * d); height = math.sqrt(max(0, l1 * l1 - along * along))
    joint = a + direction * along + bend * height
    point_bone(upper, a, joint - a); point_bone(lower, joint, target - joint)
    if hand_direction is None: hand_direction = arm.bones[end].tail_local - arm.bones[end].head_local
    point_bone(end, target, Vector(hand_direction))
def arm_pose(side, wrist, palm=(0, -1, 0), pole=None):
    s = 1 if side == 'L' else -1
    limb('UpperArm.' + side, 'Forearm.' + side, 'Hand.' + side, wrist, pole or (s * .6, .3, 1.03), palm)
def leg_pose(side, ankle):
    s = 1 if side == 'L' else -1
    limb('Thigh.' + side, 'Shin.' + side, 'Foot.' + side, ankle, (s * .17, -1, .38))
def ease(t): t = max(0, min(1, t)); return t * t * (3 - 2 * t)
def curve(t, keys):
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            u = ease((t - a[0]) / (b[0] - a[0])); return [a[i] + (b[i] - a[i]) * u for i in range(1, len(a))]
    return list(keys[-1][1:])
def neutral():
    rig.pose.bones['Hips'].location.y = -.035
    for side, s in [('L', 1), ('R', -1)]:
        leg_pose(side, (s * .18, -.015, .12))
        arm_pose(side, (s * .285, -.035, .66), (s * .08, -.1, -1), (s * .24, .25, .75))

# Forward is -Y (the hold pose keeps the ball at y=-0.23). The right hand throws the jab.
def punch(t):
    neutral()
    #            t     wrist x  y     z     palm x  y    z    chest twist  spine lean
    x, y, z, px, py, pz, twist, lean = curve(t, [
        (0.00, -.25, -.16, 1.12, -.25, -.90, .20, 0, 0),     # guard
        (0.28, -.30, .00, 1.15, -.35, -.60, .45, 14, -2),    # cock back, shoulder turns away
        (0.48, -.08, -.62, 1.24, .00, -1.0, .05, -24, 7),    # full extension, fist leads
        (0.62, -.09, -.58, 1.23, .00, -1.0, .05, -22, 6),    # brief hold so the hit reads
        (1.00, -.25, -.16, 1.12, -.25, -.90, .20, 0, 0)])    # back to guard
    rotate('Spine', lean); rotate('Chest', 0, 0, twist)
    arm_pose('R', (x, y, z), (px, py, pz), (-.75, .1, 1.0))
    arm_pose('L', (.23, -.24, 1.13), (.25, -.9, .25), (.7, .2, 1.0))         # left hand stays up as a guard
    # Rear foot pushes: small weight shift toward the punch.
    shift = math.sin(math.pi * min(1, t / .62)) * .04
    leg_pose('L', (.18, -.015 + shift, .12)); leg_pose('R', (-.18, -.015 - shift, .12))

old = bpy.data.actions.get('RoundHuman_Punch')
if old: bpy.data.actions.remove(old)
clip = bpy.data.actions.new('RoundHuman_Punch'); clip.use_fake_user = True
rig.animation_data.action = clip
END = 12  # 12 frames at 30 fps = 0.4 s; the game scrubs it with PunchSeconds (0.3 s)
for frame in range(1, END + 1):
    scene.frame_set(frame)
    for p in rig.pose.bones: p.rotation_mode = 'QUATERNION'; p.rotation_quaternion = (1, 0, 0, 0); p.location = (0, 0, 0)
    punch((frame - 1) / (END - 1))
    for p in rig.pose.bones:
        p.keyframe_insert(data_path='rotation_quaternion', frame=frame, group=p.name)
        p.keyframe_insert(data_path='location', frame=frame, group=p.name)

# Preview frame at full extension, then restore the idle pose for export.
scene.frame_set(6)
scene.render.filepath = str(OUT / 'P90RoundHuman-punch.png')
scene.render.engine = 'BLENDER_EEVEE'; scene.render.resolution_x, scene.render.resolution_y = 700, 770
bpy.ops.render.render(write_still=True)

rig.animation_data.action = bpy.data.actions['RoundHuman_Idle']; scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True)
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=str(ART / 'P90RoundHuman.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True,
                         bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0)
actions_path = OUT / 'P90RoundHuman-actions.json'
actions = json.loads(actions_path.read_text(encoding='utf-8'))
actions = [a for a in actions if a['name'] != 'Punch'] + [{'name': 'Punch', 'start': 1, 'end': END, 'loop': False}]
actions_path.write_text(json.dumps(actions, indent=2), encoding='utf-8')
bpy.ops.wm.save_mainfile()
print('P90_PUNCH_OK', [a.name for a in bpy.data.actions if a.name.startswith('RoundHuman_')])
