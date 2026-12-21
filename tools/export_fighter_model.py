# Turns a Mixamo character and its animations into one model file the game can load (fighter.cfm).
#
#   blender --background --python tools/export_fighter_model.py -- --skin <character.fbx> --clips <folder>
#           --out content/fighters/temper/model/fighter.cfm [--alias stand=fighting-idle ...]
#
# --skin is the character, downloaded from Mixamo *with* skin. --clips is a folder of animation FBX files named
# after the fight's animations (jab.fbx, walk-forward.fbx...), downloaded on any Mixamo character - each one is
# moved onto this character here. --alias saves a clip under another fight name as well (Kiln's own stance),
# --drop leaves clips out (spares that were only there to be aliased).
#
# --moves tools/moves/<fighter>.json --library <folder> gives a fighter their own animations: the move list
# says which Mixamo animation plays each fight animation, and the library folder holds them downloaded as
# mx_<mixamo id>.fbx. Anything the list doesn't name comes from --clips as usual.
#
# What ends up in the file, all in the game's 3D axes (x the way the fighter faces, y up, z towards the camera)
# and in metres: the mesh with its skin weights, the skeleton, and every animation baked to each bone's
# position and rotation 30 times a second. The game just plays those back - no curves, no retargeting at
# runtime. Layout is in src/CherryForge.Desktop/Graphics/FighterModel.cs, which reads it.

import argparse
import json
import math
import os
import pickle
import struct
import sys
import time

import bpy
from mathutils import Matrix, Quaternion, Vector

PREFIX = "mixamorig:"
# what lands a blow: hands, feet, knees (Mixamo's "Leg" starts at the knee) and the head, for headbutts
STRIKERS = ("LeftHand", "RightHand", "LeftFoot", "RightFoot", "LeftLeg", "RightLeg", "Head")
# clips that aren't blows, so they get no moment of contact
NOT_BLOWS = ("stand", "fighting-idle", "walk", "run", "crouch", "guard", "hit-", "dazed", "fall", "lie-down",
             "get-up", "land", "jump", "hop-back", "intro", "taunt", "win", "lose", "looking", "thrown",
             "sweep-fall", "bounce", "uppercut-hit", "stand-to-crouch", "crouch-to-stand")
# clips where the fight does the jumping, so the clip mustn't add its own height
AIRBORNE = ("jump", "air-", "hop-back", "firebrick-flight", "firing-line", "fall", "sweep-fall", "thrown", "land")
# hands that should stay open when a clip has no fingers of its own: casting, grabbing, falling about
OPEN_HANDS = ("ki-", "throw", "thrown", "fall", "lie-down", "get-up", "bounce", "dazed", "sweep-fall",
              "lose-time-over", "looking")

FORMAT_VERSION = 2
# bumped whenever bake() keeps something new, so clips cached by an older version get baked again
CACHE_VERSION = 3
# the joints that touch the floor when standing - for telling when a clip leaves the ground
FEET = ("LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase")
# what moves when a clip is really doing something - for trimming the standing about at either end
BUSY = ("Hips", "Head", "LeftHand", "RightHand", "LeftFoot", "RightFoot")


def log(text):
    print(f"[export] {text}", flush=True)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    fresh()
    if path.endswith(".blend"):
        # a body made by build_fighter_body.py
        bpy.ops.wm.open_mainfile(filepath=path)
    else:
        bpy.ops.import_scene.fbx(filepath=path)
    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not armatures:
        raise RuntimeError(f"{path} has no skeleton in it")
    return armatures[0]


def rigid(m):
    # position and rotation only - Mixamo's armature carries a 0.01 scale that mustn't leak into the bones
    out = m.to_3x3().normalized().to_4x4()
    out.translation = m.translation
    return out


def short(name):
    return name[len(PREFIX):] if name.startswith(PREFIX) else name


def soft(value, limit):
    # squashes anything past the limit smoothly instead of cutting it off
    return limit * math.tanh(value / limit)


def is_finger(name):
    return any(f in name for f in ("Thumb", "Index", "Middle", "Ring", "Pinky"))


class Character:
    """The target character: skeleton at rest, mesh, and the turn from Blender's axes into the game's."""

    def __init__(self, path, folder):
        self.folder = folder
        os.makedirs(folder, exist_ok=True)
        arm = load(path)
        self.world = arm.matrix_world.copy()
        bones = list(arm.data.bones)
        depth = {b.name: len(b.parent_recursive) for b in bones}
        self.bones = sorted(bones, key=lambda b: depth[b.name])
        self.names = [b.name for b in self.bones]
        self.index = {n: i for i, n in enumerate(self.names)}
        self.parent = [self.index[b.parent.name] if b.parent else -1 for b in self.bones]
        self.rest = [rigid(self.world @ b.matrix_local) for b in self.bones]
        # where each bone sits on its parent, from the rest pose
        self.offset = [Vector((0, 0, 0)) if p < 0 else (self.rest[p].inverted() @ self.rest[i]).translation
                       for i, p in enumerate(self.parent)]
        if len(self.bones) > 72:
            raise RuntimeError(f"{len(self.bones)} bones - MonoGame's skinned shader takes 72 at most")

        # which way the character faces: from the foot to the toes
        foot = self.rest[self.index[PREFIX + "LeftFoot"]].translation
        toe = self.rest[self.index[PREFIX + "LeftToeBase"]].translation
        forward = Vector((toe.x - foot.x, toe.y - foot.y, 0)).normalized()
        up = Vector((0, 0, 1))
        depth_axis = forward.cross(up)
        # game x = forward, y = up, z = forward x up (towards the camera when facing right)
        self.basis = Matrix((forward, up, depth_axis)).to_4x4()
        self.basis_inv = self.basis.inverted()
        self.hips_height = self.rest[0].translation.z

        self.parts = self._mesh()

    def to_game(self, m):
        return self.basis @ m @ self.basis_inv

    def _mesh(self):
        parts = []
        for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
            mesh = obj.data
            mesh.calc_loop_triangles()
            uv = mesh.uv_layers.active.data if mesh.uv_layers.active else None
            normals = mesh.corner_normals if hasattr(mesh, "corner_normals") else None
            to_world = obj.matrix_world
            normal_matrix = to_world.to_3x3().inverted().transposed()
            groups = {g.index: g.name for g in obj.vertex_groups}
            by_material = {}
            for tri in mesh.loop_triangles:
                by_material.setdefault(tri.material_index, []).append(tri)
            for material_index, tris in by_material.items():
                material = obj.material_slots[material_index].material if obj.material_slots else None
                colour, texture = (0.6, 0.6, 0.6, 1.0), None
                if material and material.use_nodes:
                    for node in material.node_tree.nodes:
                        if node.type == "BSDF_PRINCIPLED":
                            colour = tuple(node.inputs["Base Color"].default_value)
                        if node.type == "TEX_IMAGE" and node.image is not None:
                            # saved now - loading the clips later clears everything out of Blender
                            texture = f"{obj.name}-{material_index}.png"
                            node.image.filepath_raw = os.path.join(self.folder, texture)
                            node.image.file_format = "PNG"
                            node.image.save()
                vertices, indices, seen = [], [], {}
                for tri in tris:
                    for loop_index in tri.loops:
                        loop = mesh.loops[loop_index]
                        v = mesh.vertices[loop.vertex_index]
                        n = normals[loop_index].vector if normals is not None else v.normal
                        t = tuple(uv[loop_index].uv) if uv else (0.0, 0.0)
                        key = (loop.vertex_index, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(t[0], 4), round(t[1], 4))
                        if key not in seen:
                            p = self.basis.to_3x3() @ (to_world @ v.co)
                            nn = (self.basis.to_3x3() @ (normal_matrix @ n)).normalized()
                            weights = sorted(((g.weight, self.index.get(groups.get(g.group, ""), -1)) for g in v.groups),
                                             reverse=True)
                            weights = [(w, b) for w, b in weights if b >= 0 and w > 0][:4]
                            total = sum(w for w, _ in weights) or 1.0
                            weights = [(w / total, b) for w, b in weights] + [(0.0, 0)] * (4 - len(weights))
                            seen[key] = len(vertices)
                            vertices.append((p, nn, (t[0], 1.0 - t[1]), weights))
                        indices.append(seen[key])
                if len(vertices) > 65535:
                    raise RuntimeError(f"{obj.name} has {len(vertices)} vertices - split it, 16-bit indices only")
                parts.append({"name": obj.name, "colour": colour, "texture": texture, "vertices": vertices, "indices": indices})
                log(f"mesh {obj.name}: {len(vertices)} vertices, {len(indices) // 3} triangles")
        return parts

    def height(self):
        # the body's own height: horns, antennae and swords sticking out don't make the fighter shrink to fit
        body = [part for part in self.parts if part["name"] == "Body"] or self.parts
        ys = [v[0].y for part in body for v in part["vertices"]]
        return max(ys) - min(ys)


class Clip:
    """One animation, moved onto the character and baked in the game's axes."""

    def __init__(self, name, frames, fps, contact, travel, markers=None, source=""):
        self.name, self.frames, self.fps, self.contact, self.travel = name, frames, fps, contact, travel
        self.source = source
        # moments in the clip the game lines the fight up with, in seconds (see markers())
        self.markers = markers or {}
        self.version = CACHE_VERSION


def bake(character, path, name, fist, paired=None):
    # Each bone's turn away from its own character's T-pose is put onto the same bone of ours from our
    # T-pose. Every Mixamo character is bound in a T-pose, so this works whoever the clip was made on.
    # paired = (start, grab, peak, land, end) frames: half of a paired throw (Mixamo's Shoulder Throw), cut
    # to the part from just before the grab to lying on the floor, with those moments marked - the game
    # plays the two halves on the fight's clock, the thrower's through the move and the thrown one's through
    # being held, flying and landing.
    source = load(path)
    scene = bpy.context.scene
    action = source.animation_data.action if source.animation_data else None
    if action is None:
        raise RuntimeError(f"{path} has no animation")
    start, end = int(action.frame_range[0]), int(action.frame_range[1])
    if paired is not None:
        moments = paired
        start, end = max(start, moments[0]), min(end, moments[4])
    fps = scene.render.fps / scene.render.fps_base

    world = source.matrix_world
    rest = {b.name: rigid(world @ b.matrix_local) for b in source.data.bones}
    source_hips = rest[PREFIX + "Hips"].translation
    scale = character.hips_height / max(source_hips.z, 0.01)
    has_fingers = PREFIX + "LeftHandMiddle1" in rest
    open_hands = name.startswith(OPEN_HANDS)

    frames = []
    for f in range(start, end + 1):
        scene.frame_set(f)
        posed = {pb.name: rigid(world @ pb.matrix) for pb in source.pose.bones}
        worlds = []
        for i, bone_name in enumerate(character.names):
            parent = character.parent[i]
            rest_ours = character.rest[i]
            if bone_name in posed and (has_fingers or not is_finger(bone_name)):
                turn = posed[bone_name].to_3x3() @ rest[bone_name].to_3x3().inverted()
                rotation = turn @ rest_ours.to_3x3()
            elif parent >= 0:
                # a bone the clip doesn't move (the Mutant's missing fingers): ours, as a fist unless open-handed
                local = fist.get(bone_name) if (fist and not open_hands) else None
                if local is None:
                    local = (character.rest[parent].to_3x3().inverted() @ rest_ours.to_3x3())
                rotation = worlds[parent].to_3x3() @ local
            else:
                rotation = rest_ours.to_3x3()
            if parent < 0:
                moved = posed[bone_name].translation - source_hips if bone_name in posed else Vector((0, 0, 0))
                position = rest_ours.translation + moved * scale
            else:
                position = worlds[parent] @ character.offset[i]
            m = rotation.to_4x4()
            m.translation = position
            worlds.append(m)
        frames.append(worlds)

    # into the game's axes
    frames = [[character.to_game(m) for m in worlds] for worlds in frames]
    # found before anything's pinned in place, while the feet still really leave the floor
    found = markers(character, frames, fps)

    # how fast a walk really goes, before it's pinned in place
    seconds = max((len(frames) - 1) / fps, 1e-3)
    travel = abs(frames[-1][0].translation.x - frames[0][0].translation.x) / seconds if name.startswith(("walk", "run")) else 0.0

    # when the blow lands: the striking limb furthest out in front of the hips
    contact = -1.0
    if paired is not None:
        found = {k: (moments[i + 1] - start) / fps for i, k in enumerate(("grab", "peak", "land"))}
    elif not name.startswith(NOT_BLOWS):
        reach = [max(w[character.index[PREFIX + s]].translation.x - w[0].translation.x for s in STRIKERS)
                 for w in frames]
        best = max(range(len(reach)), key=lambda k: reach[k])
        if reach[best] - reach[0] > 0.15 and best > 0:
            contact = best / fps

    # The fight moves the fighters; the clip only poses them. Pull the hips back over the feet (forward and
    # sideways travel squashed to a few cm) and, where the fight does the jumping, take out any rise above
    # standing height. Going down - crouching, lying on the floor - is left alone.
    first = frames[0][0].translation.copy()
    home = first.copy()
    standing = character.to_game(character.rest[0]).translation.y
    if paired is not None:
        # half of a paired throw stands wherever the pair was placed: measured from the moment of the grab,
        # and brought back over our own feet
        home = frames[min(len(frames) - 1, paired[1] - start)][0].translation.copy()
        first = character.to_game(character.rest[0]).translation.copy()
    airborne = name.startswith(AIRBORNE)
    for worlds in frames:
        hips = worlds[0].translation
        x = first.x + soft(hips.x - home.x, 0.12)
        z = first.z + soft(hips.z - home.z, 0.06)
        y = hips.y
        if airborne and y > standing:
            y = standing + soft(y - standing, 0.08)
        # the whole body moves with the hips, or the bones above them would stay behind and stretch the mesh
        shift = Vector((x, y, z)) - hips
        for m in worlds:
            m.translation = m.translation + shift

    # each bone against its parent - what the game stores and blends
    baked = []
    for worlds in frames:
        locals_ = []
        for i, m in enumerate(worlds):
            p = character.parent[i]
            local = m if p < 0 else worlds[p].inverted() @ m
            q = local.to_quaternion().normalized()
            locals_.append((tuple(local.translation), (q.x, q.y, q.z, q.w)))
        baked.append(locals_)
    log(f"{name}: {len(baked)} frames at {fps:g} fps" + (f", blow lands at {contact:.2f}s" if contact >= 0 else "")
        + (f", walks {travel:.2f} m/s" if travel > 0 else "") + ("" if has_fingers else " (fists added)"))
    if found:
        log(f"{name}: " + ", ".join(f"{k} {v:.2f}s" for k, v in found.items()))
    return Clip(name, baked, fps, contact, travel, found, os.path.basename(path)), frames


def markers(character, frames, fps):
    """The moments the game needs to know about, in seconds:
         in, out            where the clip starts and stops really moving (most have standing about at each end)
         takeoff, touchdown the feet leaving the floor and landing again (jumps, flying kicks)
         fall, down         the last moment still upright and the first lying on the floor for good (knockdowns)
    """
    def at(f, bone):
        return frames[f][character.index[PREFIX + bone]].translation

    n = len(frames)
    found = {}
    if n < 3:
        return found

    speed = [0.0] + [sum((at(f, b) - at(f - 1, b)).length for b in BUSY) / len(BUSY) * fps for f in range(1, n)]
    limit = max(0.25, 0.2 * max(speed))
    busy = [f for f in range(n) if speed[f] > limit]
    if busy:
        found["in"] = max(0, busy[0] - 2) / fps
        found["out"] = min(n - 1, busy[-1] + 1) / fps

    # does it loop (ends the way it starts), and its peak: the frame furthest from how it starts (a block's
    # guard all the way up), both measured on the hands, feet and head against the hips
    def shape(f):
        hips = at(f, "Hips")
        return [at(f, b) - hips for b in ("Head", "LeftHand", "RightHand", "LeftFoot", "RightFoot")]
    first = shape(0)
    apart = [sum((a - b).length for a, b in zip(shape(f), first)) / 5 for f in range(n)]
    if apart[-1] < 0.03:
        found["loop"] = 1.0
    found["hold"] = max(range(n), key=lambda f: apart[f]) / fps

    # off the floor: the lowest foot joint well clear of where it sits when standing. The floor is taken from
    # the skeleton at rest, or from the clip itself if its feet go lower (most clips are mostly on the ground).
    low = [min(at(f, b).y for b in FEET) for f in range(n)]
    rest_low = min(character.to_game(character.rest[character.index[PREFIX + b]]).translation.y for b in FEET)
    floor = min(rest_low, sorted(low)[n // 4])
    off = [h > floor + 0.06 for h in low]
    f = 0
    while f < n:
        if off[f]:
            end = f
            while end < n and off[end]:
                end += 1
            if end - f >= 3:
                found["takeoff"] = f / fps
                if end < n:
                    found["touchdown"] = end / fps
                break
            f = end
        f += 1

    # lying down: the head down level with the hips, and the hips near the floor
    def facing_up(f):
        up = at(f, "Head") - at(f, "Hips")
        return up.normalized().y

    def lying(f):
        return facing_up(f) < 0.45 and at(f, "Hips").y < 0.45

    if lying(n - 1):
        down = n - 1
        while down > 0 and lying(down - 1):
            down -= 1
        upright = down
        while upright > 0 and facing_up(upright) < 0.85:
            upright -= 1
        if down > 0:
            found["down"] = down / fps
            found["fall"] = upright / fps
    return found


def fist_from(character, path):
    # a closed fist off a boxing clip that has real fingers, as rotations against each finger bone's parent
    _, frames = bake(character, path, "guard-stand", None)
    worlds = frames[len(frames) // 2]
    fist = {}
    for i, name in enumerate(character.names):
        if is_finger(name) and character.parent[i] >= 0:
            to_blender = character.basis_inv
            parent = (to_blender @ worlds[character.parent[i]] @ character.basis).to_3x3()
            own = (to_blender @ worlds[i] @ character.basis).to_3x3()
            fist[name] = parent.inverted() @ own
    return fist


def write(path, character, clips):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as out:
        def text(s):
            data = s.encode("utf-8")
            out.write(struct.pack("<i", len(data)))
            out.write(data)

        out.write(b"CFM1")
        out.write(struct.pack("<i", FORMAT_VERSION))

        out.write(struct.pack("<i", len(character.names)))
        for i, name in enumerate(character.names):
            text(short(name))
            out.write(struct.pack("<i", character.parent[i]))
            bind = character.to_game(character.rest[i]).inverted()
            # MonoGame matrices are row-vector, translation in the bottom row: write the transpose
            out.write(struct.pack("<16f", *[bind[c][r] for r in range(4) for c in range(4)]))

        out.write(struct.pack("<i", len(character.parts)))
        for part in character.parts:
            text(part["name"])
            out.write(struct.pack("<4f", *part["colour"]))
            text(part["texture"] or "")
            out.write(struct.pack("<i", len(part["vertices"])))
            for p, n, uv, weights in part["vertices"]:
                out.write(struct.pack("<8f", p.x, p.y, p.z, n.x, n.y, n.z, uv[0], uv[1]))
                out.write(struct.pack("<4B", *[b for _, b in weights]))
                out.write(struct.pack("<4f", *[w for w, _ in weights]))
            out.write(struct.pack("<i", len(part["indices"])))
            out.write(struct.pack(f"<{len(part['indices'])}H", *part["indices"]))

        out.write(struct.pack("<f", character.height()))

        out.write(struct.pack("<i", len(clips)))
        for clip in clips:
            text(clip.name)
            out.write(struct.pack("<fiff", clip.fps, len(clip.frames), clip.contact, clip.travel))
            marks = getattr(clip, "markers", {})
            out.write(struct.pack("<i", len(marks)))
            for key, seconds in marks.items():
                text(key)
                out.write(struct.pack("<f", seconds))
            # bone by bone: a flags byte (1 = position moves, 2 = rotation moves), then the position (once, or
            # every frame as 3 floats) and the rotation (once as 4 floats, or every frame as 4 shorts /32767)
            for i in range(len(character.names)):
                positions = [frame[i][0] for frame in clip.frames]
                rotations = [list(frame[i][1]) for frame in clip.frames]
                # q and -q are the same turn: keep neighbours on the same side so they blend the short way
                for k in range(1, len(rotations)):
                    if sum(a * b for a, b in zip(rotations[k], rotations[k - 1])) < 0:
                        rotations[k] = [-c for c in rotations[k]]
                moves = any(max(abs(a - b) for a, b in zip(p, positions[0])) > 1e-5 for p in positions)
                turns = any(max(abs(a - b) for a, b in zip(q, rotations[0])) > 1e-4 for q in rotations)
                out.write(struct.pack("<B", (1 if moves else 0) | (2 if turns else 0)))
                for p in (positions if moves else positions[:1]):
                    out.write(struct.pack("<3f", *p))
                if turns:
                    for q in rotations:
                        out.write(struct.pack("<4h", *[max(-32767, min(32767, round(c * 32767))) for c in q]))
                else:
                    out.write(struct.pack("<4f", *rotations[0]))
    log(f"wrote {path}: {len(character.names)} bones, {len(character.parts)} parts, {len(clips)} animations, "
        f"{os.path.getsize(path) / 1e6:.1f} MB")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--skin", required=True)
    parser.add_argument("--clips", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--only", nargs="*", default=None)
    parser.add_argument("--alias", nargs="*", default=[])
    parser.add_argument("--drop", nargs="*", default=[], help="clips to leave out of the file (after aliasing)")
    parser.add_argument("--moves", default=None, help="the fighter's move list (tools/moves/<fighter>.json)")
    parser.add_argument("--library", default=None, help="folder of downloaded mx_<mixamo id>.fbx animations")
    parser.add_argument("--fist", default="guard-stand")
    parser.add_argument("--cache", default=None, help="folder for baked clips (shared between fighters on one skin)")
    parser.add_argument("--budget", type=float, default=0, help="stop baking after this many seconds (0 = no limit)")
    parser.add_argument("--paired", nargs=2, default=None, metavar=("THROWER", "THROWN"),
                        help="a paired throw: the thrower's and the thrown one's halves, baked as throw and thrown")
    parser.add_argument("--paired-frames", nargs=5, type=int, default=[62, 70, 85, 103, 140],
                        metavar=("START", "GRAB", "PEAK", "LAND", "END"),
                        help="the paired throw's frames: where to start, the grab, the lift's peak, the slam, the end")
    args = parser.parse_args(argv)

    character = Character(args.skin, os.path.dirname(os.path.abspath(args.out)))
    log(f"{args.skin}: {len(character.names)} bones, {character.height():.2f} m tall")

    # fight name -> source file: the shared clips, with the fighter's own move list on top
    sources = {f[:-4]: os.path.join(args.clips, f) for f in os.listdir(args.clips)
               if f.endswith(".fbx") and not f.startswith("_")}
    own = set()
    if args.moves:
        moves = json.load(open(args.moves))["clips"]
        for fight_name, move in moves.items():
            path = os.path.join(args.library or "", f"mx_{move['mixamo']}.fbx")
            if os.path.exists(path):
                sources[fight_name] = path
                own.add(fight_name)
            else:
                log(f"{fight_name}: {move['what']} isn't downloaded yet - using the shared clip")
    # a paired throw replaces any other throw clip: the game plays its two halves together
    paired = {}
    if args.paired:
        for fight_name in ("throw", "throw-back", "thrown"):
            sources.pop(fight_name, None)
            own.discard(fight_name)
        paired = {"throw": args.paired[0], "thrown": args.paired[1]}
        sources.update(paired)
    files = sorted(sources)
    if args.only:
        files = [f for f in files if f in args.only]
    # Each baked clip is kept in a cache beside the output, so a long export can be run in goes (--budget
    # seconds at a time) and a re-export only bakes clips that changed.
    cache = args.cache or os.path.join(os.path.dirname(os.path.abspath(args.out)), ".bake")
    os.makedirs(cache, exist_ok=True)
    started = time.time()
    fist = None
    clips = []
    for name in files:
        source = sources[name]
        cached = os.path.join(cache, name + ".pickle")
        label = os.path.basename(source) + (f" home {args.paired_frames}" if name in paired else "")
        if os.path.exists(cached) and os.path.getmtime(cached) >= os.path.getmtime(source):
            with open(cached, "rb") as f:
                clip = pickle.load(f)
            if getattr(clip, "version", 1) == CACHE_VERSION and getattr(clip, "source", "") == label:
                clips.append(clip)
                continue
        if args.budget and time.time() - started > args.budget:
            log("out of time for this go - run it again to carry on")
            sys.exit(2)
        if fist is None:
            fist_file = sources.get(args.fist, os.path.join(args.clips, args.fist + ".fbx"))
            fist = fist_from(character, fist_file) if os.path.exists(fist_file) else {}
        try:
            clip, _ = bake(character, source, name, fist, args.paired_frames if name in paired else None)
            clip.source = label
            with open(cached, "wb") as f:
                pickle.dump(clip, f)
            clips.append(clip)
        except Exception as error:
            log(f"{name}: skipped - {error}")
    by_name = {c.name: c for c in clips}
    for alias in args.alias:
        fight_name, clip_name = alias.split("=", 1)
        # the fighter's own animation always wins over a shared stand-in
        if fight_name in own:
            continue
        if clip_name in by_name:
            c = by_name[clip_name]
            clips = [x for x in clips if x.name != fight_name] + [
                Clip(fight_name, c.frames, c.fps, c.contact, c.travel, getattr(c, "markers", {}))]
    clips = [c for c in clips if c.name not in args.drop]
    write(args.out, character, clips)


if __name__ == "__main__":
    main()
