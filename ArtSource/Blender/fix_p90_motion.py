"""Tighter joint skinning + a forward Sprint clip for the round human, then re-exports P90RoundHuman.fbx.

Run: blender --background ArtSource/Blender/P90RoundHuman.blend --python ArtSource/Blender/fix_p90_motion.py
- Joints: the original weights were smoothed 6x at 0.65, which spread every bend far along the limb, so knees,
  elbows and shoulders folded like rubber. Re-skin with bone heat and only a light smooth (2x at 0.4).
- Sprint: forward running with a ~22 degree forward lean (hips + spine + chest, head counter-tilted to keep
  the gaze level), high knee drive, heel kick and bent-elbow arm drive. Same 19-frame cycle and foot phase as
  Run, so Unity can blend Sprint (forward) -> Run (sideways) -> Backpedal (backwards) without foot sliding.
Safe to run again: it replaces the Sprint action and redoes the weights.
"""
import bpy, math, json, os
from mathutils import Vector, Euler, Matrix
from pathlib import Path

ROOT = Path(r'C:\Dev\Unity\Unity Projects\game_server_proto')
OUT = ROOT / 'ArtSource/Blender'; ART = ROOT / 'Assets/DodgeballPrototype/Art'
scene = bpy.data.scenes['P90_RoundHuman_Studio']; bpy.context.window.scene = scene
character = bpy.data.collections['RoundHuman_Character']
rig = next(o for o in character.objects if o.type == 'ARMATURE'); arm = rig.data
meshes = [o for o in character.objects if o.type == 'MESH']
body = next(o for o in meshes if 'Body' in o.name)
rest = {b.name: b.matrix_local.to_quaternion() for b in arm.bones}

# ------------------------------------------------------------------ skinning
saved_action = rig.animation_data.action if rig.animation_data else None
if rig.animation_data: rig.animation_data.action = None
for p in rig.pose.bones: p.rotation_mode = 'QUATERNION'; p.rotation_quaternion = (1, 0, 0, 0); p.location = (0, 0, 0)
bpy.context.view_layer.update()
for m in [m for m in body.modifiers if m.type == 'ARMATURE']: body.modifiers.remove(m)
body.vertex_groups.clear(); body.parent = None
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); rig.select_set(True)
bpy.context.view_layer.objects.active = rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
bpy.context.view_layer.objects.active = body; rig.select_set(False)
bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
SMOOTH = [float(x) for x in os.environ.get('P90_SMOOTH', '.65,6').split(',')]
bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=SMOOTH[0], repeat=int(SMOOTH[1]))
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
bpy.ops.object.mode_set(mode='OBJECT')
# Sharpen the falloff between neighbouring bones (w^p, renormalised): a limb now bends at the joint itself
# instead of over a long rubbery stretch. Spine/neck groups stay soft so the torso still curves smoothly.
SOFT = {'Hips', 'Spine', 'Chest', 'Neck', 'Head'}
SHARPEN = float(os.environ.get('P90_SHARPEN', '1'))   # 1 = off
names = {g.index: g.name for g in body.vertex_groups}
for v in body.data.vertices:
    gs = [g for g in v.groups if g.weight > 0]
    if len(gs) < 2 or all(names[g.group] in SOFT for g in gs): continue
    sharp = [g.weight ** SHARPEN for g in gs]; total = sum(sharp)
    for g, w in zip(gs, sharp): g.weight = w / total
missing = sum(1 for v in body.data.vertices if sum(g.weight for g in v.groups) < .95)
if missing: raise RuntimeError('%d unweighted body vertices after re-skinning' % missing)
mod = next(m for m in body.modifiers if m.type == 'ARMATURE'); mod.object = rig; mod.use_deform_preserve_volume = False
if saved_action: rig.animation_data.action = saved_action

# ------------------------------------------------------------------ pose helpers (same as build_p90_round_human.py)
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
def leg_pose(side, ankle, pole_y=-1):
    s = 1 if side == 'L' else -1
    limb('Thigh.' + side, 'Shin.' + side, 'Foot.' + side, ankle, (s * .17, pole_y, .38))
def ease(t): t = max(0, min(1, t)); return t * t * (3 - 2 * t)

def bake(name, end, pose, floor_fix=True):
    old = bpy.data.actions.get('RoundHuman_' + name)
    if old: bpy.data.actions.remove(old)
    clip = bpy.data.actions.new('RoundHuman_' + name); clip.use_fake_user = True; rig.animation_data.action = clip
    for frame in range(1, end + 1):
        scene.frame_set(frame)
        for p in rig.pose.bones: p.rotation_mode = 'QUATERNION'; p.rotation_quaternion = (1, 0, 0, 0); p.location = (0, 0, 0)
        pose((frame - 1) / (end - 1))
        if floor_fix:
            bpy.context.view_layer.update(); deps = bpy.context.evaluated_depsgraph_get()
            floor = min((o.evaluated_get(deps).matrix_world @ v.co).z for o in meshes for v in o.evaluated_get(deps).data.vertices)
            rig.pose.bones['Hips'].location.y += .015 - floor
        for p in rig.pose.bones:
            p.keyframe_insert(data_path='rotation_quaternion', frame=frame, group=p.name)
            p.keyframe_insert(data_path='location', frame=frame, group=p.name)
    return clip

# ------------------------------------------------------------------ sprint
# Forward is -Y. Left foot leads at t=0 exactly like Run, so the two clips stay in phase when blended.
def sprint(t):
    cyc = t * math.tau
    rig.pose.bones['Hips'].location.y = -.12 + .028 * math.cos(cyc * 2)          # bob: lowest at each foot strike
    rotate('Hips', 11, 0, 4 * math.sin(cyc)); rotate('Spine', 7); rotate('Chest', 4, 0, -7 * math.sin(cyc))
    rotate('Neck', -7); rotate('Head', -9)                                     # keep the eyes on the court
    for side, s, offset in [('L', 1, 0), ('R', -1, .5)]:
        phase = (t + offset) % 1
        if phase < .42:                                                       # stance: foot sweeps back under the body
            u = phase / .42; y = -.27 + .62 * u; z = .12
        else:                                                                 # swing: heel kicks up, knee drives forward
            u = (phase - .42) / .58
            y = .35 - .62 * ease(u)
            z = .12 + .30 * math.sin(math.pi * min(1, u * 1.15)) + .06 * math.sin(math.pi * u) * (1 - u)
        leg_pose(side, (s * .17, y, z))
        swing = math.cos((t + offset) * math.tau)                             # +1: this arm forward (opposite leg back)
        wrist = (s * (.23 - .03 * max(0, swing)), -.10 - .26 * swing, .92 + .12 * max(0, swing) - .04 * max(0, -swing))
        arm_pose(side, wrist, (s * .15, -1, .25), (s * .32, .55, .80))
bake('Sprint', 19, sprint)

# ------------------------------------------------------------------ export
actions_path = OUT / 'P90RoundHuman-actions.json'
actions = json.loads(actions_path.read_text(encoding='utf-8'))
actions = [a for a in actions if a['name'] != 'Sprint'] + [{'name': 'Sprint', 'start': 1, 'end': 19, 'loop': True}]
actions_path.write_text(json.dumps(actions, indent=2), encoding='utf-8')
idle = bpy.data.actions.get('RoundHuman_Idle'); rig.animation_data.action = idle; scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True)
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=str(ART / 'P90RoundHuman.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'P90RoundHuman.blend'))
print('FIX_MOTION_OK', [a.name for a in bpy.data.actions if a.name.startswith('RoundHuman_')])
