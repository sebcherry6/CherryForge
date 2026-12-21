# Builds a fighter's 3D body in Blender from the MakeHuman base human, ready for export_fighter_model.py.
#
#   blender --background --python tools/build_fighter_body.py -- --data <mpfb2>/src/mpfb/data
#           --body tools/bodies/grind.json --out <folder>/grind.blend
#
# --data is the data folder of MPFB2 (github.com/makehumancommunity/mpfb2). Only its data is read - the base
# mesh, the body shape targets, the Mixamo skeleton and its skin weights, and a few masks for painting skin -
# all of it CC0 from the MakeHuman project. None of MPFB's code is run.
#
# --body is the fighter's spec (see instructions.md, "Fighter bodies"): the build (sex, age, muscle, weight, height,
# proportions, ancestry), skin, hair and eye colours, and the outfit as rules saying which parts of the body
# get which colour. The outfit is painted into the body's texture, so it moves with the skin.
#
# --tpose is any Mixamo character (the Y Bot). MakeHuman's base stands in an A-pose with the palms turned in;
# the clips are all made on Mixamo's T-pose, and they're moved onto a body bone by bone from that pose, so the
# body is first turned into exactly that T-pose - every bone pointing the way the Y Bot's does, palms down.
#
# What comes out is a .blend with the body mesh (skin + painted outfit), eyes, any hair cap or tights, all
# weighted to a Mixamo-named skeleton in a T-pose, so every Mixamo clip fits it.

import argparse
import gzip
import json
import math
import os
import sys

import bpy
import bmesh  # after bpy: in Blender's Python module, bmesh only exists once bpy is loaded
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import body_gear as gear  # noqa: E402  (next to this file)

PREFIX = "mixamorig:"
TEXTURE = 1024


def log(text):
    print(f"[body] {text}", flush=True)


# ---- the base mesh and its shape targets ---------------------------------------------------------------

def parse_obj(path):
    verts, uvs, faces = [], [], []
    group = ""
    with open(path) as f:
        for line in f:
            if line.startswith("v "):
                verts.append([float(x) for x in line.split()[1:4]])
            elif line.startswith("vt "):
                uvs.append([float(x) for x in line.split()[1:3]])
            elif line.startswith("g "):
                group = line.split()[1]
            elif line.startswith("f "):
                vs, ts = [], []
                for token in line.split()[1:]:
                    bits = token.split("/")
                    vs.append(int(bits[0]) - 1)
                    ts.append(int(bits[1]) - 1 if len(bits) > 1 and bits[1] else -1)
                faces.append((group, vs, ts))
    return np.array(verts, dtype=np.float64), np.array(uvs, dtype=np.float64), faces


def read_target(path):
    index, offset = [], []
    with gzip.open(path, "rt") as f:
        for line in f:
            bits = line.split()
            if len(bits) == 4 and not line.startswith("#"):
                index.append(int(bits[0]))
                offset.append([float(x) for x in bits[1:]])
    return np.array(index, dtype=np.int64), np.array(offset, dtype=np.float64)


def split3(value, low, mid, high):
    # MakeHuman's sliders: 0.5 is the middle shape, 0 and 1 are the far ones
    if value < 0.5:
        return {low: 1 - value / 0.5, mid: value / 0.5}
    return {mid: (1 - value) / 0.5, high: (value - 0.5) / 0.5}


def ages(age):
    # baby at 0, child at 0.1875, young adult at 0.5, old at 1
    if age < 0.1875:
        return {"baby": 1 - age / 0.1875, "child": age / 0.1875}
    if age < 0.5:
        child = (0.5 - age) / (0.5 - 0.1875)
        return {"child": child, "young": 1 - child}
    young = (1 - age) / 0.5
    return {"young": young, "old": 1 - young}


def macro_targets(data, macro):
    """The weighted target files for a build, the way MakeHuman mixes its macro sliders."""
    folder = os.path.join(data, "targets", "macrodetails")
    genders = {"female": 1 - macro.get("gender", 0.5), "male": macro.get("gender", 0.5)}
    age = ages(macro.get("age", 0.5))
    muscle = split3(macro.get("muscle", 0.5), "minmuscle", "averagemuscle", "maxmuscle")
    weight = split3(macro.get("weight", 0.5), "minweight", "averageweight", "maxweight")
    races = {r: macro.get(r, 0) for r in ("african", "asian", "caucasian")}
    total = sum(races.values()) or 1
    races = {r: w / total for r, w in races.items()}
    height = macro.get("height", 0.5)
    heights = {"minheight": max(0, 1 - height / 0.5)} if height < 0.5 else {"maxheight": (height - 0.5) / 0.5}
    proportions = macro.get("proportions", 0.5)
    shapes = ({"uncommonproportions": (0.5 - proportions) * 2} if proportions < 0.5
              else {"idealproportions": (proportions - 0.5) * 2})

    out = []
    for g, gw in genders.items():
        for a, aw in age.items():
            for r, rw in races.items():
                out.append((os.path.join(folder, f"{r}-{g}-{a}.target.gz"), gw * aw * rw))
            for m, mw in muscle.items():
                for w, ww in weight.items():
                    base = gw * aw * mw * ww
                    out.append((os.path.join(folder, f"universal-{g}-{a}-{m}-{w}.target.gz"), base))
                    for h, hw in heights.items():
                        out.append((os.path.join(folder, "height", f"{g}-{a}-{m}-{w}-{h}.target.gz"), base * hw))
                    for p, pw in shapes.items():
                        out.append((os.path.join(folder, "proportions", f"{g}-{a}-{m}-{w}-{p}.target.gz"), base * pw))
    return [(path, w) for path, w in out if w > 1e-4]


def shaped(data, spec, raw):
    verts = raw.copy()
    targets = macro_targets(data, spec.get("macro", {}))
    targets += [(os.path.join(data, "targets", t), w) for t, w in spec.get("targets", [])]
    used = 0
    for path, weight in targets:
        if not os.path.exists(path):
            continue
        index, offset = read_target(path)
        if len(index):
            verts[index] += offset * weight
            used += 1
    log(f"{used} shape targets mixed in")
    return verts


def to_blender(verts):
    # MakeHuman: y up, decimetres. Blender: z up, metres, facing -y; then stood on the floor.
    p = np.stack([verts[:, 0], -verts[:, 2], verts[:, 1]], axis=1) * 0.1
    return p


# ---- skeleton -----------------------------------------------------------------------------------------

def joint_position(spec, p, cubes):
    strategy = spec.get("strategy")
    if strategy == "CUBE" and spec.get("cube_name") in cubes:
        return p[list(cubes[spec["cube_name"]])].mean(axis=0)
    if strategy in ("MEAN", "VERTEX") and spec.get("vertex_indices"):
        return p[spec["vertex_indices"]].mean(axis=0)
    if "vertex_index" in spec:
        return p[spec["vertex_index"]]
    return np.array(spec["default_position"])


def build_armature(rig, p, cubes):
    data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name, bone in rig.items():
        eb = data.edit_bones.new(name)
        eb.head = Vector(joint_position(bone["head"], p, cubes))
        eb.tail = Vector(joint_position(bone["tail"], p, cubes))
        if (eb.tail - eb.head).length < 1e-4:
            eb.tail = eb.head + Vector((0, 0, 0.02))
        eb.roll = bone.get("roll", 0.0)
    for name, bone in rig.items():
        if bone.get("parent"):
            data.edit_bones[name].parent = data.edit_bones[bone["parent"]]
            data.edit_bones[name].use_connect = False
    heads = {b.name: (np.array(b.head), np.array(b.tail)) for b in data.edit_bones}
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm, heads


# ---- meshes -------------------------------------------------------------------------------------------

def make_object(name, p, uvs, faces, keep, weights, arm, material):
    used = sorted({v for i in keep for v in faces[i][1]})
    remap = {v: k for k, v in enumerate(used)}
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(p[v]) for v in used], [], [[remap[v] for v in faces[i][1]] for i in keep])
    layer = mesh.uv_layers.new(name="UVMap")
    loop = 0
    for i in keep:
        for t in faces[i][2]:
            layer.data[loop].uv = tuple(uvs[t]) if t >= 0 else (0.0, 0.0)
            loop += 1
    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(material)

    # skin weights, a group per bone, added in batches of equal weight
    for bone, pairs in weights.items():
        group = obj.vertex_groups.new(name=bone)
        buckets = {}
        for v, w in pairs:
            if v in remap and w > 0:
                buckets.setdefault(round(w, 4), []).append(remap[v])
        for w, vs in buckets.items():
            group.add(vs, w, "REPLACE")
    obj.parent = arm
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    return obj


def material(name, colour, image=None, rough=0.6):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    # Blender's colours are linear; the game turns them back into screen colours
    bsdf.inputs["Base Color"].default_value = (*[(c / 255.0) ** 2.2 for c in colour], 1.0) if image is None else (1, 1, 1, 1)
    bsdf.inputs["Roughness"].default_value = rough
    if image is not None:
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = image
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


# ---- painting the outfit ------------------------------------------------------------------------------

def side_and_part(bone):
    short = bone[len(PREFIX):] if bone.startswith(PREFIX) else bone
    for side in ("Left", "Right"):
        if short.startswith(side):
            return side.lower(), short[len(side):]
    return "", short


def rule_matches(rule, part, side, t, z):
    bones = rule.get("bones")
    if bones:
        hit = False
        for b in bones:
            if b.endswith("*") and part.startswith(b[:-1]):
                hit = True
            elif part == b:
                hit = True
        if not hit:
            return False
    if "side" in rule and rule["side"] != side:
        return False
    lo, hi = rule.get("t", [-9, 9])
    if not lo <= t <= hi:
        return False
    lo, hi = rule.get("z", [-9, 9])
    return lo <= z <= hi


def srgb(colour):
    return np.array(colour, dtype=np.float64)


def paint(spec, data, p, uvs, faces, keep, dominant, heads, height, eye_centres, eye_boxes, brows):
    """The body's texture: skin everywhere, then the hair, brows and outfit painted over by rules."""
    size = TEXTURE
    skin = srgb(spec.get("skin", [200, 160, 130]))
    image = np.zeros((size, size, 3), dtype=np.float64)
    kinds = np.zeros((size, size), dtype=np.uint8)  # 0 skin, 1 cloth, 2 hair, 3 metal/leather
    canvas = Image.new("RGB", (size, size))
    kind_map = Image.new("L", (size, size))
    draw, draw_kind = ImageDraw.Draw(canvas), ImageDraw.Draw(kind_map)

    masks = {}
    for name in ("face", "lips", "eyelids", "fingernails", "toenails", "ears"):
        path = os.path.join(data, "textures", f"mpfb_{name}.jpg")
        if os.path.exists(path):
            masks[name] = np.asarray(Image.open(path).convert("L").resize((size, size)), dtype=np.float64) / 255.0

    def mask_at(name, u, v):
        m = masks.get(name)
        if m is None:
            return 0.0
        return m[min(size - 1, int((1 - v) * size)), min(size - 1, int(u * size))]

    hair = spec.get("hair", {})
    hair_colour = srgb(hair.get("colour", [40, 30, 25]))
    brow_colour = srgb(hair.get("brows", hair.get("colour", [40, 30, 25]))) * 0.8
    rules = spec.get("outfit", [])
    region = {}
    beard_layer = Image.new("L", (size, size))
    beard_draw = ImageDraw.Draw(beard_layer)
    eye_z = float(np.mean([e[2] for e in eye_centres])) if eye_centres else 0.0
    head_y = heads.get(PREFIX + "Head", (np.zeros(3), np.zeros(3)))[0][1]
    for i in keep:
        group, vs, ts = faces[i]
        centre = p[vs].mean(axis=0)
        z = centre[2] / height
        bone = dominant[i]
        side, part = side_and_part(bone)
        head, tail = heads.get(bone, (centre, centre + 1e-3))
        axis = tail - head
        t = float(np.dot(centre - head, axis) / max(np.dot(axis, axis), 1e-9))
        uv = uvs[[x for x in ts if x >= 0]]
        u, v = uv[:, 0].mean(), uv[:, 1].mean()
        colour, kind = skin, 0
        if part == "Head":
            in_face = mask_at("face", u, v) > 0.25 or mask_at("ears", u, v) > 0.25
            style = hair.get("style", "bald")
            if style in ("buzz", "cap") and not in_face and z > hair.get("line", 0.905):
                colour, kind = hair_colour, 2
            if style == "helmet":
                colour, kind = srgb(hair.get("colour", [40, 40, 45])), 3
            # beard and stubble: the lower face and jaw, under the lips' line
            dz = centre[2] - eye_z
            if "beard" in hair and style != "helmet" and -0.125 < dz < -0.045 and centre[1] < head_y + 0.02 \
                    and mask_at("lips", u, v) < 0.2:
                beard_poly = [(uvs[x][0] * size, (1 - uvs[x][1]) * size) for x in ts if x >= 0]
                if len(beard_poly) >= 3:
                    beard_draw.polygon(beard_poly, fill=255)
            # brows: a short band above each eye, on the front of the face
            if style == "helmet" and "visor" in hair:
                for eye in eye_centres:
                    d = centre - eye
                    if abs(d[2]) < 0.014 and d[1] < 0:
                        colour, kind = srgb(hair["visor"]), 3
        for rule in rules:
            if rule_matches(rule, part, side, t, z):
                colour, kind = srgb(rule["colour"]), {"skin": 0, "cloth": 1, "hair": 2, "hard": 3}[rule.get("kind", "cloth")]
        region[i] = (tuple(int(c) for c in colour), kind)
        poly = [(uvs[x][0] * size, (1 - uvs[x][1]) * size) for x in ts if x >= 0]
        if len(poly) >= 3:
            fill = tuple(int(c) for c in colour)
            draw.polygon(poly, fill=fill, outline=fill)
            draw_kind.polygon(poly, fill=kind, outline=kind)

    # seams: a darker line where one colour of clothing meets another
    edge_owner = {}
    for i in keep:
        vs = faces[i][1]
        for a, b in zip(vs, vs[1:] + vs[:1]):
            edge_owner.setdefault((min(a, b), max(a, b)), []).append(i)
    for (a, b), owners in edge_owner.items():
        if len(owners) != 2:
            continue
        r0, r1 = region[owners[0]], region[owners[1]]
        if r0 == r1 or (r0[1] == 0 and r1[1] == 0):
            continue
        for owner in owners:
            if region[owner][1] in (1, 3):
                group, vs, ts = faces[owner]
                ia, ib = vs.index(a), vs.index(b)
                pa = (uvs[ts[ia]][0] * size, (1 - uvs[ts[ia]][1]) * size)
                pb = (uvs[ts[ib]][0] * size, (1 - uvs[ts[ib]][1]) * size)
                c = tuple(int(x * 0.55) for x in region[owner][0])
                draw.line([pa, pb], fill=c, width=4)

    # the eyeballs live in their own little squares of the same texture: white, then the iris, pupil and a
    # glint centred on the front of the eye
    iris = tuple(int(c) for c in spec.get("eyes", [60, 40, 30]))
    for (u0, u1, v0, v1), (fu, fv) in eye_boxes:
        x0, x1 = u0 * size, u1 * size
        y0, y1 = (1 - v1) * size, (1 - v0) * size
        r = (x1 - x0) / 2
        cx, cy = fu * size, (1 - fv) * size
        draw.rectangle([x0 - 2, y0 - 2, x1 + 2, y1 + 2], fill=(226, 220, 212))
        draw_kind.rectangle([x0 - 2, y0 - 2, x1 + 2, y1 + 2], fill=3)
        draw.ellipse([cx - r * 0.34, cy - r * 0.34, cx + r * 0.34, cy + r * 0.34], fill=iris)
        draw.ellipse([cx - r * 0.15, cy - r * 0.15, cx + r * 0.15, cy + r * 0.15], fill=(12, 10, 10))
        draw.ellipse([cx - r * 0.24, cy - r * 0.24, cx - r * 0.13, cy - r * 0.13], fill=(250, 250, 250))

    # brows: soft strokes along an arch above each eye, drawn straight into the texture
    brow_layer = Image.new("L", (size, size))
    brow_draw = ImageDraw.Draw(brow_layer)
    for stroke in brows:
        points = [(u * size, (1 - v) * size) for u, v in stroke]
        brow_draw.line(points, fill=255, width=max(4, size // 300), joint="curve")
    brow_alpha = np.asarray(brow_layer.filter(ImageFilter.GaussianBlur(size / 1200)), dtype=np.float64)[..., None] / 255.0

    image = np.asarray(canvas, dtype=np.float64)
    kinds = np.asarray(kind_map)
    rng = np.random.default_rng(7)

    # skin: soft blotches, fine grain, redder lips, darker lids, paler nails
    blotch = np.asarray(Image.fromarray((rng.random((size // 16, size // 16)) * 255).astype(np.uint8))
                        .resize((size, size), Image.BICUBIC).filter(ImageFilter.GaussianBlur(6)), dtype=np.float64) / 255 - 0.5
    grain = rng.normal(0, 1, (size, size))
    is_skin = (kinds == 0)[..., None]
    image = np.where(is_skin, image * (1 + 0.07 * blotch[..., None]) + 2.5 * grain[..., None], image)
    if "lips" in masks:
        lip = np.clip(masks["lips"] * 1.4, 0, 1)[..., None]
        image = image * (1 - 0.55 * lip) + (image * np.array([0.95, 0.62, 0.6])) * 0.55 * lip
    if "eyelids" in masks:
        lid = np.clip(masks["eyelids"], 0, 1)[..., None]
        image = image * (1 - 0.25 * lid)
    for nails in ("fingernails", "toenails"):
        if nails in masks:
            nail = np.clip(masks[nails], 0, 1)[..., None] * is_skin
            image = image * (1 - 0.4 * nail) + np.array([235, 205, 200]) * 0.4 * nail

    # cloth: woven grain; hair: strands; hard stuff: a little wear
    weave = (np.sin(np.arange(size) * 2.2)[None, :] * np.sin(np.arange(size) * 2.2)[:, None]) * 3
    image = np.where((kinds == 1)[..., None], image * (1 + 0.05 * rng.normal(0, 1, (size, size, 1))) + weave[..., None], image)
    strands = np.asarray(Image.fromarray((rng.random((size, size // 8)) * 255).astype(np.uint8)).resize((size, size)),
                         dtype=np.float64) / 255 - 0.5
    image = np.where((kinds == 2)[..., None], image * (1 + 0.35 * strands[..., None]), image)
    image = np.where((kinds == 3)[..., None], image * (1 + 0.08 * blotch[..., None] + 0.03 * grain[..., None]), image)

    if hair.get("style") != "helmet":
        image = image * (1 - 0.85 * brow_alpha) + brow_colour * 0.85 * brow_alpha
    if "beard" in hair:
        stubble = np.asarray(beard_layer.filter(ImageFilter.GaussianBlur(size / 400)), dtype=np.float64) / 255.0
        stubble = (stubble * np.clip(0.55 + 0.45 * rng.random((size, size)), 0, 1))[..., None]
        image = image * (1 - 0.8 * stubble) + srgb(hair["beard"]) * 0.8 * stubble
    image = np.clip(image, 0, 255).astype(np.uint8)
    picture = Image.fromarray(image)
    # bleed the colours past the UV islands' edges so filtering never pulls in black
    blurred = picture.filter(ImageFilter.MaxFilter(5))
    covered = Image.fromarray(((np.asarray(kind_map) >= 0) & (image.sum(axis=2) > 0)).astype(np.uint8) * 255)
    picture = Image.composite(picture, blurred, covered)
    return picture


# ---- into Mixamo's T-pose -----------------------------------------------------------------------------

def reference_pose(path):
    """Which way each bone of a Mixamo character points at rest, and which way each palm's knuckles run."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    m = arm.matrix_world
    heads = {b.name: m @ b.head_local for b in arm.data.bones}
    tails = {b.name: m @ b.tail_local for b in arm.data.bones}
    directions = {n: (tails[n] - heads[n]).normalized() for n in heads}
    knuckles = {}
    for side in ("Left", "Right"):
        a, b = PREFIX + side + "HandIndex1", PREFIX + side + "HandPinky1"
        if a in heads and b in heads:
            knuckles[side] = (heads[a] - heads[b]).normalized()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    return directions, knuckles


def into_tpose(arm, meshes, directions, knuckles):
    """Turns every bone to point the way the reference's does (palms down too), then makes that the rest pose."""
    bpy.context.view_layer.objects.active = arm
    order = sorted(arm.pose.bones, key=lambda b: len(b.parent_recursive))
    for pb in order:
        if pb.name not in directions or pb.parent is None:
            continue
        bpy.context.view_layer.update()
        current = pb.matrix.copy()
        head = current.translation.copy()
        axis = (current.to_3x3() @ Vector((0, 1, 0))).normalized()
        turn = axis.rotation_difference(directions[pb.name])
        rotated = turn.to_matrix() @ current.to_3x3()
        side = "Left" if "Left" in pb.name else "Right"
        if pb.name in (PREFIX + "LeftHand", PREFIX + "RightHand") and side in knuckles:
            # twist the hand about its own length until the knuckles run the way the reference's do
            bpy.context.view_layer.update()
            index = arm.pose.bones[PREFIX + side + "HandIndex1"].head - head
            pinky = arm.pose.bones[PREFIX + side + "HandPinky1"].head - head
            run = turn @ (index - pinky)
            along = directions[pb.name]
            have = (run - along * run.dot(along)).normalized()
            want = (knuckles[side] - along * knuckles[side].dot(along)).normalized()
            rotated = have.rotation_difference(want).to_matrix() @ rotated
        m = rotated.to_4x4()
        m.translation = head
        pb.matrix = m
    bpy.context.view_layer.update()

    # bake the posed shape into the meshes, then make the pose the rest
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for obj in meshes:
        evaluated = obj.evaluated_get(depsgraph)
        posed = evaluated.to_mesh()
        coords = [v.co.copy() for v in posed.vertices]
        evaluated.to_mesh_clear()
        for v, c in zip(obj.data.vertices, coords):
            v.co = c
        obj.data.update()
    posed = {pb.name: pb.matrix.copy() for pb in arm.pose.bones}
    bpy.ops.object.mode_set(mode="EDIT")
    for eb in arm.data.edit_bones:
        length = eb.length
        eb.matrix = posed[eb.name]
        eb.length = length
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()


# ---- props held in a hand ------------------------------------------------------------------------------

def hand_frame(arm, side):
    """Where a fist holds something, at rest: the middle of the fist, and which ways the knuckles (thumb side),
    fingers and palm point. A held thing's length runs out of the thumb side of the fist."""
    bones = arm.data.bones
    hand = bones[PREFIX + side + "Hand"].head_local
    middle = bones[PREFIX + side + "HandMiddle1"].head_local
    index = bones[PREFIX + side + "HandIndex1"].head_local
    pinky = bones[PREFIX + side + "HandPinky1"].head_local
    fingers = (middle - hand).normalized()
    thumb_side = (index - pinky)
    thumb_side = (thumb_side - fingers * thumb_side.dot(fingers)).normalized()
    palm = fingers.cross(thumb_side).normalized()
    if palm.z > 0:
        palm = -palm
    centre = middle + fingers * 0.03 + palm * 0.025
    return centre, thumb_side, fingers, palm


def piece(bm, shape, start, end, width, depth=None, segments=10, taper=1.0):
    """A cylinder or box along the hold axis (y) from start to end, in the hold frame."""
    depth = depth if depth is not None else width
    length = end - start
    if shape == "cylinder":
        made = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=width, radius2=width * taper,
                                     depth=length)
        verts = made["verts"]
        bmesh.ops.rotate(bm, verts=verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
    else:
        made = bmesh.ops.create_cube(bm, size=1.0)
        verts = made["verts"]
        for v in verts:
            k = v.co.y + 0.5   # 0 at the start, 1 at the end: narrows towards the end
            shrink = 1 + (taper - 1) * k
            v.co.x *= width * shrink
            v.co.z *= depth
            v.co.y *= length
    bmesh.ops.translate(bm, verts=verts, vec=(0, start + length / 2, 0))
    return verts


PROPS = {
    # katana: a long handle out past the little finger for the second hand, guard, slightly curved blade
    "katana": [("cylinder", -0.24, 0.04, 0.017, None, (25, 22, 22)),
               ("cylinder", 0.04, 0.055, 0.042, None, (120, 100, 60)),
               ("box", 0.055, 0.78, 0.03, 0.004, (196, 200, 210), 0.45)],
    # baton: a short stick with a stun tip
    "baton": [("cylinder", -0.08, 0.42, 0.018, None, (24, 24, 26)),
              ("cylinder", 0.42, 0.47, 0.022, None, (220, 110, 30))],
    # tool lance: a heated tip on a stubby grip
    "lance": [("cylinder", -0.06, 0.12, 0.02, None, (60, 60, 62)),
              ("cylinder", 0.12, 0.3, 0.008, None, (170, 170, 176), 10, 0.4)],
}


def add_prop(arm, kind, side):
    centre, along, fingers, palm = hand_frame(arm, side)
    # the hold frame: x across the fingers, y out of the thumb side, z through the palm
    frame = Matrix((fingers, along, palm)).transposed().to_4x4()
    frame.translation = centre
    objects = []
    for k, spec in enumerate(PROPS[kind]):
        shape, start, end, width, depth, colour = spec[:6]
        taper = spec[6] if len(spec) > 6 and shape == "box" else (spec[7] if len(spec) > 7 else 1.0)
        segments = spec[6] if len(spec) > 6 and shape == "cylinder" else 10
        bm = bmesh.new()
        piece(bm, shape, start, end, width, depth, segments, taper)
        if kind == "katana" and shape == "box":
            # the katana's curve: the blade bends back a little towards its tip
            for v in bm.verts:
                t = max(0.0, (v.co.y - start) / (end - start))
                v.co.x -= 0.03 * t * t
        mesh = bpy.data.meshes.new(f"{kind}-{k}")
        bm.to_mesh(mesh)
        bm.free()
        mesh.transform(frame)
        mesh.uv_layers.new(name="UVMap")
        for poly in mesh.polygons:
            poly.use_smooth = shape == "cylinder"
        obj = bpy.data.objects.new(f"{kind.capitalize()}{k}", mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.data.materials.append(material(f"{kind}-{k}", colour, None, 0.25 if shape == "box" else 0.5))
        group = obj.vertex_groups.new(name=PREFIX + side + "Hand")
        group.add(list(range(len(mesh.vertices))), 1.0, "REPLACE")
        obj.parent = arm
        obj.modifiers.new("Armature", "ARMATURE").object = arm
        objects.append(obj)
    log(f"{kind} in the {side.lower()} hand")
    return objects


# ---- the whole body ----------------------------------------------------------------------------------

def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--data", required=True)
    parser.add_argument("--body", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--tpose", required=True, help="a Mixamo character in its T-pose (the Y Bot)")
    args = parser.parse_args(argv)
    spec = json.load(open(args.body))
    name = os.path.splitext(os.path.basename(args.body))[0]

    directions, knuckles = reference_pose(args.tpose)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    raw, uvs, faces = parse_obj(os.path.join(args.data, "3dobjs", "base.obj"))
    p = to_blender(shaped(args.data, spec, raw))

    groups = {}
    for i, (g, vs, ts) in enumerate(faces):
        groups.setdefault(g, []).append(i)
    cubes = {g: {v for i in idx for v in faces[i][1]} for g, idx in groups.items() if g.startswith("joint-")}
    body = groups["body"]
    floor = p[[v for i in body for v in faces[i][1]]][:, 2].min()
    p[:, 2] -= floor
    height = p[[v for i in body for v in faces[i][1]]][:, 2].max()
    scale = spec.get("scale", 1.0)
    p *= scale
    height *= scale
    log(f"{name}: {height:.2f} m tall")

    rig = json.load(open(os.path.join(args.data, "rigs", "standard", "rig.mixamo.json")))["bones"]
    weights = json.load(open(os.path.join(args.data, "rigs", "standard", "weights.mixamo.json")))["weights"]
    arm, heads = build_armature(rig, p, cubes)

    # each face's bone: the one with most weight over its corners
    vertex_bones = {}
    for bone, pairs in weights.items():
        for v, w in pairs:
            vertex_bones.setdefault(v, []).append((w, bone))
    dominant = {}
    for i in body:
        score = {}
        for v in faces[i][1]:
            for w, bone in vertex_bones.get(v, []):
                score[bone] = score.get(bone, 0) + w
        dominant[i] = max(score, key=score.get) if score else PREFIX + "Hips"

    eye_centres = []
    for g in ("helper-l-eye", "helper-r-eye"):
        if g in groups:
            eye_centres.append(p[[v for i in groups[g] for v in faces[i][1]]].mean(axis=0))

    # robots' frames and aliens' skulls: the body's shape changed before anything's painted or built on it
    gear.morph(spec, p, weights, heads, eye_centres)

    # each vertex's place in the texture
    vertex_uv = {}
    for i in range(len(faces)):
        for v, t in zip(faces[i][1], faces[i][2]):
            if t >= 0:
                vertex_uv.setdefault(v, uvs[t])
    eye_boxes = []
    for g in ("helper-l-eye", "helper-r-eye"):
        if g in groups:
            box = uvs[[t for i in groups[g] for t in faces[i][2] if t >= 0]]
            verts = sorted({v for i in groups[g] for v in faces[i][1]})
            front = min(verts, key=lambda v: p[v][1])   # the body faces -y: the front of the eye
            eye_boxes.append(((box[:, 0].min(), box[:, 0].max(), box[:, 1].min(), box[:, 1].max()), vertex_uv[front]))
    # brow strokes: points along an arch above each eye, put on the nearest skin of the face's front
    face_verts = np.array(sorted({v for i in body for v in faces[i][1] if dominant[i].endswith("Head")}))
    brows = []
    for eye in eye_centres:
        outward = 1 if eye[0] > 0 else -1
        stroke = []
        for k in range(9):
            f = k / 8
            target = eye + np.array([outward * (-0.014 + 0.036 * f), -0.02, 0.019 + 0.008 * math.sin(math.pi * min(1, f * 1.3))])
            nearest = face_verts[np.argmin(((p[face_verts] - target) ** 2).sum(axis=1))]
            stroke.append(tuple(vertex_uv[nearest]))
        brows.append(stroke)
    texture = paint(spec, args.data, p, uvs, faces, body, dominant, heads, height, eye_centres, eye_boxes, brows)
    eyes = [i for g in ("helper-l-eye", "helper-r-eye") for i in groups.get(g, [])]
    described = gear.Body(p, uvs, faces, body, weights, dominant, heads, height, eye_centres)
    described.eye_faces = eyes
    described.eye_boxes = eye_boxes
    texture = gear.paint_details(spec, texture, described)
    folder = os.path.dirname(os.path.abspath(args.out))
    os.makedirs(folder, exist_ok=True)
    texture_path = os.path.join(folder, f"{name}-skin.png")
    texture.save(texture_path)
    image = bpy.data.images.load(texture_path)
    image.pack()

    skin = material("Skin", (255, 255, 255), image, 0.55)
    # the eyes go in the same mesh: same texture, one less thing to draw
    meshes = [make_object("Body", p, uvs, faces, body + eyes, weights, arm, skin)]
    hair = spec.get("hair", {})
    if hair.get("style") == "cap" and "helper-hair" in groups:
        # MakeHuman's hair shell is long hair that hangs over the face: keep the top, and at the back only
        # down to the length asked for (short: above the ears, medium: the nape, long: the shoulders)
        eye_z = float(np.mean([e[2] for e in eye_centres]))
        head_y = heads[PREFIX + "Head"][0][1]
        drop = {"short": 0.01, "medium": 0.09, "long": 0.2}[hair.get("length", "short")]
        keep = []
        for i in groups["helper-hair"]:
            c = p[faces[i][1]].mean(axis=0)
            if c[2] > eye_z + 0.032 or (c[1] > head_y + 0.015 and c[2] > eye_z - drop):
                keep.append(i)
        meshes.append(make_object("Hair", p, uvs, faces, keep, weights, arm,
                                  material("Hair", hair.get("colour", [40, 30, 25]), None, 0.8)))
    tights = spec.get("tights")
    if tights and "helper-tights" in groups:
        lo, hi = tights.get("z", [0, 1])
        keep = [i for i in groups["helper-tights"] if lo <= p[faces[i][1]].mean(axis=0)[2] / height <= hi]
        if keep:
            meshes.append(make_object("Tights", p, uvs, faces, keep, weights, arm,
                                      material("Tights", tights["colour"], None, 0.8)))

    # armour, glowing bits and hard parts, built on the body before it goes into the T-pose with it
    kit = gear.Gear(spec, described, arm, folder, name)
    extras = kit.build()
    meshes += extras

    into_tpose(arm, meshes, directions, knuckles)
    for prop in spec.get("props", []):
        add_prop(arm, prop["kind"], prop.get("hand", "Right"))

    # the armour and glow textures, painted now the pieces exist, then shading baked into the skin and armour
    armour = next((o for o in extras if o.name == "Armour"), None)
    if armour is not None:
        gear.set_pixels(kit.armour_image, kit.paint_armour())
    if any(o.name == "Glow-skin" for o in extras):
        gear.set_pixels(kit.glow_image, kit.paint_glow())
    glows = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("Glow")]
    gear.bake_shading([(meshes[0], image, spec.get("shading", 0.6)),
                       (armour, getattr(kit, "armour_image", None), 0.75)], hide=glows)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.out))
    log(f"wrote {args.out}")


if __name__ == "__main__":
    main()
