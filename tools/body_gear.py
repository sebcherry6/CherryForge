# Gear for a fighter's body, used by build_fighter_body.py: armour moulded to the body, things that glow,
# hard parts fixed to the bones, and the reshaping that turns a human body into a robot's frame or an alien.
#
# Everything here is built on the MakeHuman body while it's still in its A-pose and weighted to the same
# skeleton, so build_fighter_body.py turns it into the T-pose along with the body.
#
# What it makes, as parts of the model (the game goes by the names):
#   Armour      plates moulded to the body, painted into their own texture (shiny in the game)
#   Bits-n      hard shapes on the bones - spines, pistons, joints, antennae - one part per colour
#   Glow-n      anything that gives off light - eyes, seams, visors, trims - added on in the game, so black
#               in a glow texture is see-through
#
# The spec's sections (see instructions.md, "Fighter bodies"):
#   "kind": "human" | "android" | "robot" | "alien"     (just for the record - the sections do the work)
#   "morph": {"frame": 0-1, "skull": 0-1, "frame_bones": [...]}
#   "armour": [{"name", "bones", "side", "t", "z", "facing", "colour", "finish", "lift", "thick", "smooth",
#               "bands", "trim"}]
#   "glow": [{"name", "bones", "side", "t", "z", "facing", "colour", "pattern", "over"}]  (or "eyes": true)
#   "bits": [{"shape", "bone", "along", "offset", "size", "dir", "colour", "glow", "count", "step"}]
#   "detail": {"grime", "scars", "blood", "seams", "veins"}

import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree
from PIL import Image, ImageDraw, ImageFilter

PREFIX = "mixamorig:"


def log(text):
    print(f"[body] {text}", flush=True)


def linear(colour):
    return tuple((c / 255.0) ** 2.2 for c in colour[:3])


def material(name, colour, image=None, rough=0.5):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*linear(colour), 1.0) if image is None else (1, 1, 1, 1)
    bsdf.inputs["Roughness"].default_value = rough
    if image is not None:
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = image
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


# ---- what each face of the body is ------------------------------------------------------------------

def side_and_part(bone):
    short = bone[len(PREFIX):] if bone.startswith(PREFIX) else bone
    for side in ("Left", "Right"):
        if short.startswith(side):
            return side.lower(), short[len(side):]
    return "", short


class Body:
    """The body as the gear sees it: positions, normals, UVs, faces, each vertex's weights, and for every face
    which bone it's on, how far along it, how high up the body (0-1) and where it sits round the bone."""

    def __init__(self, p, uvs, faces, keep, weights, dominant, heads, height, eye_centres):
        self.p, self.uvs, self.faces, self.keep = p, uvs, faces, keep
        self.heads, self.height, self.eye_centres = heads, height, eye_centres
        self.weights_of = {}
        for bone, pairs in weights.items():
            for v, w in pairs:
                if w > 0:
                    self.weights_of.setdefault(v, []).append((bone, w))
        self.dominant = dominant
        self.info = {}
        self.describe()
        self.normals = self.vertex_normals()

    def describe(self):
        p = self.p
        for i in self.keep:
            vs = self.faces[i][1]
            centre = p[vs].mean(axis=0)
            bone = self.dominant[i]
            side, part = side_and_part(bone)
            head, tail = self.heads.get(bone, (centre, centre + 1e-3))
            axis = tail - head
            t = float(np.dot(centre - head, axis) / max(float(np.dot(axis, axis)), 1e-9))
            closest = head + axis * min(max(t, 0.0), 1.0)
            self.info[i] = {"part": part, "side": side, "t": t, "z": centre[2] / self.height, "centre": centre,
                            "off": centre - closest, "bone": bone}

    def vertex_normals(self):
        p = self.p
        normals = np.zeros_like(p)
        for i in self.keep:
            vs = self.faces[i][1]
            pts = p[vs]
            n = np.zeros(3)
            for a, b in zip(pts, np.roll(pts, -1, axis=0)):
                n += np.array([(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])])
            normals[vs] += n
        length = np.linalg.norm(normals, axis=1, keepdims=True)
        length[length == 0] = 1
        normals /= length
        # the faces could be wound either way: make them point out of the body
        used = sorted({v for i in self.keep for v in self.faces[i][1]})
        centre = p[used].mean(axis=0)
        out = ((p[used] - centre) * normals[used]).sum(axis=1)
        if np.mean(out > 0) < 0.5:
            normals = -normals
        return normals

    def matches(self, rule, i):
        info = self.info.get(i)
        if info is None:
            return False
        bones = rule.get("bones")
        if bones:
            part = info["part"]
            if not any((b.endswith("*") and part.startswith(b[:-1])) or part == b for b in bones):
                return False
        if "side" in rule and rule["side"] != info["side"]:
            return False
        lo, hi = rule.get("t", [-9, 9])
        if not lo <= info["t"] <= hi:
            return False
        lo, hi = rule.get("z", [-9, 9])
        if not lo <= info["z"] <= hi:
            return False
        facing = rule.get("facing")
        if facing:
            wanted = facing if isinstance(facing, list) else [facing]
            if not any(self.faces_way(w, info) for w in wanted):
                return False
        return True

    @staticmethod
    def faces_way(want, info):
        x, y = info["off"][0], info["off"][1]
        outward = 1.0 if info["centre"][0] >= 0 else -1.0
        if want == "front":
            return y < 0 and -y >= abs(x) * 0.5
        if want == "back":
            return y > 0 and y >= abs(x) * 0.5
        if want == "out":
            return x * outward > 0
        if want == "in":
            return x * outward < 0
        return True

    def chosen(self, rule):
        return [i for i in self.keep if self.matches(rule, i)]


# ---- reshaping: robots' frames and aliens' skulls -----------------------------------------------------

LIMBS = ("Arm", "ForeArm", "UpLeg", "Leg", "Neck")


def morph(spec, p, weights, heads, eye_centres):
    """Changes the body's shape before anything's built on it. frame: limbs pulled in towards their bones,
    down to struts (a robot's frame); skull: the back of the head drawn out long (an alien)."""
    shape = spec.get("morph", {})
    frame = shape.get("frame", 0.0)
    if frame > 0:
        bones = shape.get("frame_bones", list(LIMBS))
        moved = np.zeros_like(p)
        total = np.zeros(len(p))
        for bone, pairs in weights.items():
            side, part = side_and_part(bone)
            k = frame if part in bones else frame * shape.get("frame_torso", 0.3) if part.startswith("Spine") else 0.0
            head, tail = heads.get(bone, (None, None))
            if head is None:
                continue
            axis = tail - head
            length2 = max(float(np.dot(axis, axis)), 1e-9)
            for v, w in pairs:
                if w <= 0:
                    continue
                t = min(max(float(np.dot(p[v] - head, axis) / length2), 0.0), 1.0)
                closest = head + axis * t
                moved[v] += w * (closest + (p[v] - closest) * (1 - k))
                total[v] += w
        has = total > 0
        p[has] = moved[has] / total[has][:, None]
        log(f"frame: limbs pulled in by {frame:.0%}")

    skull = shape.get("skull", 0.0)
    if skull > 0 and eye_centres:
        eye = np.mean(eye_centres, axis=0)
        head_bone = heads.get(PREFIX + "Head")
        front = eye[1]
        for v in range(len(p)):
            up = p[v][2] - eye[2]
            if up < -0.02 or abs(p[v][0] - eye[0]) > 0.14:
                continue
            a = smooth01((up + 0.02) / 0.12)
            b = smooth01((p[v][1] - front - 0.02) / 0.16)
            if a * b <= 0:
                continue
            # drawn out backwards, rising only a little, narrower at the temples as it goes
            p[v][1] += skull * 0.2 * a * b
            p[v][2] += skull * 0.015 * a * b
            p[v][0] = eye[0] + (p[v][0] - eye[0]) * (1 - skull * 0.14 * a * b)
        log(f"skull drawn out by {skull:.0%}")


def smooth01(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


# ---- building meshes weighted to the skeleton --------------------------------------------------------

class Builder:
    """One mesh being put together from pieces, weighted to the skeleton - one part in the game."""

    def __init__(self, name, arm, mat, smooth=True):
        self.name = name
        self.arm = arm
        self.mesh = bpy.data.meshes.new(name)
        self.obj = bpy.data.objects.new(name, self.mesh)
        bpy.context.scene.collection.objects.link(self.obj)
        self.obj.data.materials.append(mat)
        self.groups = {b.name: self.obj.vertex_groups.new(name=b.name).index for b in arm.data.bones}
        self.bm = bmesh.new()
        self.deform = self.bm.verts.layers.deform.verify()
        self.uv = self.bm.loops.layers.uv.verify()
        self.smooth = smooth

    def vert(self, co, weights):
        v = self.bm.verts.new(Vector(tuple(co)))
        for bone, w in weights:
            if bone in self.groups and w > 0:
                v[self.deform][self.groups[bone]] = w
        return v

    def face(self, verts, uvs=None, smooth=None):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return None
        f.smooth = self.smooth if smooth is None else smooth
        if uvs is not None:
            for loop, uv in zip(f.loops, uvs):
                loop[self.uv].uv = uv
        return f

    def add(self, piece, bone, matrix, uv_scale=1.0):
        """Copies a bmesh shape in, placed by matrix and fixed to one bone."""
        mapping = {}
        for v in piece.verts:
            mapping[v] = self.vert(matrix @ v.co, [(bone, 1.0)])
        for f in piece.faces:
            verts = [mapping[v] for v in f.verts]
            uvs = [((matrix @ v.co).x * uv_scale, (matrix @ v.co).z * uv_scale) for v in f.verts]
            self.face(verts, uvs, smooth=f.smooth)

    def finish(self):
        if len(self.bm.faces) == 0:
            self.bm.free()
            bpy.data.objects.remove(self.obj)
            return None
        self.bm.normal_update()
        self.bm.to_mesh(self.mesh)
        self.bm.free()
        self.obj.parent = self.arm
        self.obj.modifiers.new("Armature", "ARMATURE").object = self.arm
        log(f"{self.name}: {len(self.mesh.vertices)} vertices")
        return self.obj


def surface(builder, body, chosen, lift, smooth=0, bands=0):
    """Copies the chosen faces of the body into builder, lifted off the skin by "lift" metres along its
    normals, optionally smoothed (moulded rather than following every muscle) and cut into bands across.
    Returns the new faces and, for each new vertex, the body vertex it came from."""
    p, normals, faces, uvs = body.p, body.normals, body.faces, body.uvs
    if bands and bands > 1 and chosen:
        zs = {i: body.info[i]["z"] for i in chosen}
        lo, hi = min(zs.values()), max(zs.values())
        span = (hi - lo) / bands
        if span > 0:
            kept = []
            for i in chosen:
                k = (zs[i] - lo) / span
                band = min(int(k), bands - 1)
                if band < bands - 1 and k - band > 0.84:
                    continue
                kept.append(i)
            chosen = kept
    made = {}
    origin = {}
    new_faces = []
    for i in chosen:
        vs, ts = faces[i][1], faces[i][2]
        verts = []
        for v in vs:
            if v not in made:
                made[v] = builder.vert(p[v] + normals[v] * lift, body.weights_of.get(v, [(PREFIX + "Hips", 1.0)]))
                origin[made[v]] = v
            verts.append(made[v])
        f = builder.face(verts, [tuple(uvs[t]) if t >= 0 else (0.0, 0.0) for t in ts])
        if f is not None:
            new_faces.append(f)
    # wound to face out of the body, whichever way MakeHuman's faces run (thickening then goes inwards)
    if new_faces:
        builder.bm.normal_update()
        votes = 0.0
        for f in new_faces[:50]:
            v = origin[f.verts[0]]
            votes += f.normal.dot(Vector(tuple(normals[v])))
        if votes < 0:
            bmesh.ops.reverse_faces(builder.bm, faces=new_faces)
            builder.bm.normal_update()
    if smooth and new_faces:
        edge_count = {}
        for f in new_faces:
            for e in f.edges:
                edge_count[e] = edge_count.get(e, 0) + 1
        edges = [e for e, n in edge_count.items() if n == 1]
        boundary = {v for e in edges for v in e.verts}
        inner = [v for v in made.values() if v not in boundary]
        for _ in range(smooth):
            bmesh.ops.smooth_vert(builder.bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        # the edge follows the body's faces in steps: run each edge vertex towards the middle of its two
        # neighbours along the edge, so plates end in clean lines
        along = {}
        for e in edges:
            a, b = e.verts
            along.setdefault(a, []).append(b)
            along.setdefault(b, []).append(a)
        for _ in range(smooth * 3):
            moved = {}
            for v, near in along.items():
                if len(near) == 2:
                    moved[v] = v.co.lerp((near[0].co + near[1].co) / 2, 0.5)
            for v, co in moved.items():
                v.co = co
        # smoothing pulls the bulges in: keep everything at least most of the lift clear of the skin
        for bv in list(made.values()):
            v = origin[bv]
            n = Vector(tuple(normals[v]))
            d = (bv.co - Vector(tuple(p[v]))).dot(n)
            if d < lift * 0.75:
                bv.co += n * (lift * 0.75 - d)
    return new_faces, origin


def thicken(builder, faces, thick):
    """Gives a patch some thickness: a copy of it "thick" in behind (facing the other way) and a rim joining
    the two round its edge. Each corner goes straight back along its own normal, so folds can't blow up."""
    bm, uv = builder.bm, builder.uv
    bm.normal_update()
    verts = {v for f in faces for v in f.verts}
    back = {}
    for v in verts:
        n = v.normal if v.normal.length > 0.5 else Vector((0, 0, 0))
        back[v] = bm.verts.new(v.co - n * thick, v)
    count = {}
    for f in faces:
        for e in f.edges:
            count[e] = count.get(e, 0) + 1
    for f in faces:
        loops = list(f.loops)
        uvs = [l[uv].uv.copy() for l in loops]
        made = builder.face([back[l.vert] for l in reversed(loops)], list(reversed(uvs)), smooth=f.smooth)
        # the rim: a quad down each open edge, wound to face out
        for i, l in enumerate(loops):
            e = l.edge
            if count.get(e, 0) != 1:
                continue
            a, b = l.vert, loops[(i + 1) % len(loops)].vert
            builder.face([b, a, back[a], back[b]], [uvs[(i + 1) % len(loops)], uvs[i], uvs[i], uvs[(i + 1) % len(loops)]], smooth=False)


def edge_strips(faces, width, weights):
    """Thin strips running just inside a patch's edge, on its surface and a hair off it: for each edge no
    other face shares, its two ends and the same two moved "width" in across the face. Taken before the patch
    is thickened, with the weights of the corners they came from."""
    count = {}
    for f in faces:
        for e in f.edges:
            count[e] = count.get(e, 0) + 1
    strips = []
    for f in faces:
        centre = f.calc_center_median()
        n = f.normal.copy()
        for e in f.edges:
            if count[e] != 1:
                continue
            a, b = e.verts
            mid = (a.co + b.co) / 2
            inward = centre - mid
            inward -= n * inward.dot(n)
            if inward.length < 1e-6:
                continue
            inward = inward.normalized() * width
            lift = n * 0.0015
            wa, wb = weights(a), weights(b)
            strips.append(([a.co + lift, b.co + lift, b.co + inward + lift, a.co + inward + lift], [wa, wb, wb, wa]))
    return strips


def boundary_ring(faces):
    """The faces along the edge of a patch: the ones with an edge no other face in the patch shares."""
    count = {}
    for f in faces:
        for e in f.edges:
            count[e] = count.get(e, 0) + 1
    return [f for f in faces if any(count[e] == 1 for e in f.edges)]


# ---- primitive shapes for bits -----------------------------------------------------------------------

def primitive(shape, size, segments=12):
    """A shape around the origin, its length along +y: box, cylinder, cone, spike, sphere, ring, disc."""
    bm = bmesh.new()
    w, l, d = (list(size) + [size[0]] * 3)[:3] if isinstance(size, (list, tuple)) else (size, size, size)
    if shape == "box":
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(w, l, d), verts=bm.verts)
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(w, l, d) * 0.12, segments=1, affect="EDGES")
        smooth = False
    elif shape in ("cylinder", "cone", "spike"):
        tip = {"cylinder": w, "cone": w * 0.45, "spike": 0.0}[shape]
        made = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=w, radius2=tip, depth=l)
        bmesh.ops.rotate(bm, verts=made["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
        smooth = shape != "cylinder"
    elif shape == "sphere":
        bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=max(6, segments // 2), radius=w)
        bmesh.ops.scale(bm, vec=(1, l / w if w else 1, d / w if w else 1), verts=bm.verts)
        smooth = True
    elif shape == "ring":
        # an open band round the bone (a collar, a cuff): radius w, as long as l
        made = bmesh.ops.create_cone(bm, cap_ends=False, segments=segments, radius1=w, radius2=w, depth=l)
        bmesh.ops.rotate(bm, verts=made["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
        smooth = True
    else:  # disc
        made = bmesh.ops.create_circle(bm, cap_ends=True, segments=segments, radius=w)
        bmesh.ops.rotate(bm, verts=made["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
        smooth = False
    for f in bm.faces:
        f.smooth = smooth
    return bm


def frame_on(direction):
    """A rotation taking +y to direction (any twist)."""
    d = Vector(direction).normalized()
    return Vector((0, 1, 0)).rotation_difference(d).to_matrix().to_4x4()


def add_bits(spec, body, builders):
    """Hard shapes on the bones. Each bit: shape, bone (or a list), along (0-1 down the bone), offset (metres:
    x out to the side the bone's on, y back, z up), size [width, length, depth], dir (which way its length
    points; the bone by default), colour, glow. both: on the Left and Right bones of that name; mirror: a
    copy either side of a middle bone. count + step (and along_step) repeat it."""
    for bit in spec.get("bits", []):
        bones = bit["bone"] if isinstance(bit["bone"], list) else [bit["bone"]]
        for bone_name in bones:
            for side in (["Left", "Right"] if bit.get("both") else [""]):
                name = PREFIX + side + bone_name
                if name not in body.heads:
                    log(f"no bone {name} for a bit")
                    continue
                head, tail = (Vector(tuple(x)) for x in body.heads[name])
                axis = tail - head
                if bit.get("mirror"):
                    flips = [1.0, -1.0]
                else:
                    flips = [-1.0 if (side == "Right" or (not side and head.x < -0.01)) else 1.0]
                for flip in flips:
                    for n in range(bit.get("count", 1)):
                        along = bit.get("along", 0.5) + bit.get("along_step", 0.0) * n
                        offset = Vector(tuple(bit.get("offset", [0, 0, 0]))) + Vector(tuple(bit.get("step", [0, 0, 0]))) * n
                        offset.x *= flip
                        at = head + axis * along + offset
                        if "dir" in bit:
                            direction = Vector(tuple(bit["dir"]))
                            direction.x *= flip
                        else:
                            direction = axis.normalized()
                        piece = primitive(bit["shape"], bit.get("size", [0.02, 0.05, 0.02]), bit.get("segments", 12))
                        matrix = Matrix.Translation(at) @ frame_on(direction)
                        builder = builders(bit.get("colour", [60, 62, 66]), bit.get("glow", False))
                        builder.add(piece, name, matrix, uv_scale=4.0)
                        piece.free()


# ---- the whole lot --------------------------------------------------------------------------------------

class Gear:
    """Everything a spec asks for beyond the body itself."""

    def __init__(self, spec, body, arm, folder, name, size=1024):
        self.spec, self.body, self.arm = spec, body, arm
        self.folder, self.name, self.size = folder, name, size
        self.objects = []
        self.glow_builders = {}
        self.bit_builders = {}
        self.armour_regions = []   # (faces, finish, colour) for painting the armour texture
        self.glow_regions = []     # (faces, rule) for painting the glow texture

    def solid_builder(self, colour, glow):
        key = tuple(colour)
        table = self.glow_builders if glow else self.bit_builders
        if key not in table:
            k = len(table)
            name = f"Glow-bits-{k}" if glow else f"Bits-{k}"
            table[key] = Builder(name, self.arm, material(name, colour, None, 0.35))
        return table[key]

    def build(self):
        spec, body = self.spec, self.body
        armour_rules = spec.get("armour", [])
        glow_rules = [g for g in spec.get("glow", []) if not g.get("eyes")]

        # armour: one mesh, painted into its own texture with the body's UVs
        if armour_rules:
            self.armour_image = bpy.data.images.new(f"{self.name}-armour", self.size, self.size)
            builder = Builder("Armour", self.arm, material("Armour", (255, 255, 255), self.armour_image, 0.3))
            trims = {}
            taken = set()
            bone_of = {index: bone for bone, index in builder.groups.items()}

            def weights_of(v):
                return [(bone_of[g], w) for g, w in v[builder.deform].items()]

            for rule in armour_rules:
                # a face only gets one plate: the first rule to claim it
                chosen = [i for i in body.chosen(rule) if i not in taken]
                taken.update(chosen)
                if not chosen:
                    log(f"armour '{rule.get('name', '?')}': no faces")
                    continue
                lift = rule.get("lift", 0.012)
                new_faces, _ = surface(builder, body, chosen, lift, rule.get("smooth", 2), rule.get("bands", 0))
                outer = list(new_faces)
                builder.bm.normal_update()
                if "trim" in rule:
                    trims.setdefault(tuple(rule["trim"]), []).append(edge_strips(outer, rule.get("trim_width", 0.004), weights_of))
                thick = rule.get("thick", min(0.008, lift * 0.7))
                thicken(builder, outer, thick)
                self.armour_regions.append((chosen, rule))
            # glowing trims just inside the plates' edges, a hair off the plate
            for colour, strips in trims.items():
                glow = self.solid_builder(list(colour), True)
                for strip in strips:
                    for corners, weights in strip:
                        verts = [glow.vert(co, w) for co, w in zip(corners, weights)]
                        glow.face(verts, [(0.0, 0.0)] * 4)
            self.objects.append(builder.finish())

        # glowing overlays on the skin (or over the armour), painted into a glow texture
        if glow_rules or any(g.get("eyes") for g in spec.get("glow", [])):
            self.glow_image = bpy.data.images.new(f"{self.name}-glow", self.size, self.size)
            builder = Builder("Glow-skin", self.arm, material("Glow-skin", (255, 255, 255), self.glow_image, 1.0))
            taken = set()
            for rule in glow_rules:
                chosen = [i for i in body.chosen(rule) if i not in taken]
                taken.update(chosen)
                if not chosen:
                    log(f"glow '{rule.get('name', '?')}': no faces")
                    continue
                lift = rule.get("lift", 0.0015)
                surface(builder, body, chosen, lift, rule.get("smooth", 0))
                self.glow_regions.append((chosen, rule))
            for rule in spec.get("glow", []):
                if rule.get("eyes"):
                    self.eye_glow = rule
                    surface(builder, body, body.eye_faces, 0.0006)
            self.objects.append(builder.finish())

        if spec.get("bits"):
            add_bits(spec, body, self.solid_builder)
        for table in (self.bit_builders, self.glow_builders):
            for b in table.values():
                self.objects.append(b.finish())
        self.objects = [o for o in self.objects if o is not None]
        return self.objects

    # ---- painting ----

    def polygon(self, i):
        uvs, faces, size = self.body.uvs, self.body.faces, self.size
        return [(uvs[t][0] * size, (1 - uvs[t][1]) * size) for t in faces[i][2] if t >= 0]

    def paint_armour(self):
        """Each plate: its colour and finish (metal, painted, chitin, leather, plastic, rust), worn at the edges,
        dark lines between plates, grime in the low spots (the baked shading does the rest)."""
        if not self.armour_regions:
            return None
        size = self.size
        rng = np.random.default_rng(11)
        image = np.zeros((size, size, 3))
        finish_map = Image.new("L", (size, size))
        canvas = Image.new("RGB", (size, size))
        draw, draw_finish = ImageDraw.Draw(canvas), ImageDraw.Draw(finish_map)
        finishes = {"metal": 1, "painted": 2, "chitin": 3, "leather": 4, "plastic": 5, "rust": 6}
        edges = Image.new("L", (size, size))
        for chosen, rule in self.armour_regions:
            colour = tuple(int(c) for c in rule.get("colour", [70, 72, 78]))
            code = finishes.get(rule.get("finish", "metal"), 1)
            for i in chosen:
                poly = self.polygon(i)
                if len(poly) >= 3:
                    draw.polygon(poly, fill=colour, outline=colour)
                    draw_finish.polygon(poly, fill=code, outline=code)
            # the plate's own edge, for wear and a dark line
            mask = Image.new("L", (size, size))
            md = ImageDraw.Draw(mask)
            for i in chosen:
                poly = self.polygon(i)
                if len(poly) >= 3:
                    md.polygon(poly, fill=255, outline=255)
            inner = mask.filter(ImageFilter.MinFilter(9))
            ring = np.asarray(mask, dtype=np.float64) - np.asarray(inner, dtype=np.float64)
            edges = Image.fromarray(np.maximum(np.asarray(edges, dtype=np.float64), ring).astype(np.uint8))
        image = np.asarray(canvas, dtype=np.float64)
        finish = np.asarray(finish_map)
        ring = np.asarray(edges.filter(ImageFilter.GaussianBlur(1.5)), dtype=np.float64)[..., None] / 255.0

        def noise(scale, blur):
            small = (rng.random((max(2, size // scale), max(2, size // scale))) * 255).astype(np.uint8)
            return np.asarray(Image.fromarray(small).resize((size, size), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur)),
                              dtype=np.float64)[..., None] / 255.0 - 0.5

        grain = rng.normal(0, 1, (size, size, 1))
        blotch = noise(24, 4)
        speck = noise(4, 0.6)
        brushed = np.asarray(Image.fromarray((rng.random((size, size // 16)) * 255).astype(np.uint8)).resize((size, size)),
                             dtype=np.float64)[..., None] / 255 - 0.5
        is_ = {k: (finish == v)[..., None] for k, v in finishes.items()}
        metal = image * (1 + 0.12 * blotch + 0.08 * brushed) + 4 * grain
        painted = image * (1 + 0.06 * blotch) + 2 * grain
        # chips in painted plates show the bare metal under them
        chips = (speck > 0.42)
        painted = np.where(chips, np.array([120, 122, 126]) * (1 + 0.2 * speck), painted)
        chitin = image * (1 + 0.25 * np.sin(np.linspace(0, 90, size))[:, None, None] * (0.5 + blotch)) + 3 * grain
        leather = image * (1 + 0.18 * blotch + 0.1 * speck) + 3 * grain
        plastic = image * (1 + 0.03 * blotch) + 1.5 * grain
        rust = image * (1 + 0.1 * blotch)
        rusty = np.clip((blotch + 0.5) * 1.6 - 0.4, 0, 1)
        rust = rust * (1 - 0.6 * rusty) + np.array([120, 58, 30]) * (0.6 * rusty) * (1 + 0.4 * speck)
        out = image.copy()
        for key, layer in (("metal", metal), ("painted", painted), ("chitin", chitin), ("leather", leather),
                           ("plastic", plastic), ("rust", rust)):
            out = np.where(is_[key], layer, out)
        # worn bright at the edges, then a dark line right on the edge where plates meet
        hard = is_["metal"] | is_["painted"] | is_["rust"]
        out = np.where(hard, out + ring * 70 * (0.5 + speck), out)
        out = out * (1 - 0.25 * ring)
        # scratches across the hard plates
        scratch = Image.new("L", (size, size))
        sd = ImageDraw.Draw(scratch)
        for _ in range(140):
            x, y = rng.random() * size, rng.random() * size
            a = rng.random() * math.pi
            length = 6 + rng.random() * 30
            sd.line([(x, y), (x + math.cos(a) * length, y + math.sin(a) * length)], fill=int(90 + rng.random() * 120), width=1)
        scratch = np.asarray(scratch, dtype=np.float64)[..., None] / 255.0
        out = np.where(hard, out + scratch * 55, out)
        # grime, heaviest low down
        out = out * (1 - 0.18 * np.clip(blotch + 0.3, 0, 1))
        picture = self.finish_texture(out, finish > 0)
        return picture

    def paint_glow(self):
        """The glow texture: black (nothing) except where each glow rule's pattern lights it - a fill, lines
        round the region's edge, veins, molten cracks or circuitry - plus the irises if the eyes glow."""
        size = self.size
        rng = np.random.default_rng(23)
        out = np.zeros((size, size, 3))
        for chosen, rule in self.glow_regions:
            colour = np.array(rule.get("colour", [80, 200, 255]), dtype=np.float64)
            mask = Image.new("L", (size, size))
            md = ImageDraw.Draw(mask)
            for i in chosen:
                poly = self.polygon(i)
                if len(poly) >= 3:
                    md.polygon(poly, fill=255, outline=255)
            m = np.asarray(mask, dtype=np.float64)[..., None] / 255.0
            pattern = rule.get("pattern", "fill")
            layer = Image.new("L", (size, size))
            ld = ImageDraw.Draw(layer)
            box = mask.getbbox() or (0, 0, size, size)
            x0, y0, x1, y1 = box
            width = rule.get("width", 3)
            if pattern == "fill":
                layer = mask
            elif pattern == "lines":
                inner = mask.filter(ImageFilter.MinFilter(2 * width + 1))
                layer = Image.fromarray((np.asarray(mask, dtype=np.int16) - np.asarray(inner, dtype=np.int16)).clip(0, 255).astype(np.uint8))
            elif pattern in ("veins", "cracks"):
                count = rule.get("count", 40)
                for _ in range(count):
                    x, y = x0 + rng.random() * (x1 - x0), y0 + rng.random() * (y1 - y0)
                    a = rng.random() * math.tau
                    points = [(x, y)]
                    for s in range(rule.get("steps", 14)):
                        a += rng.normal(0, 0.5 if pattern == "veins" else 0.9)
                        step = (5 + rng.random() * 8) if pattern == "veins" else (3 + rng.random() * 10)
                        x, y = x + math.cos(a) * step, y + math.sin(a) * step
                        points.append((x, y))
                        if pattern == "veins" and rng.random() < 0.15:
                            b = a + rng.choice([-1, 1]) * (0.6 + rng.random() * 0.6)
                            ld.line([(x, y), (x + math.cos(b) * 14, y + math.sin(b) * 14)], fill=180, width=max(1, width - 1))
                    ld.line(points, fill=255, width=width, joint="curve")
                if pattern == "cracks":
                    layer = layer.filter(ImageFilter.GaussianBlur(1.2))
            elif pattern == "circuit":
                count = rule.get("count", 30)
                for _ in range(count):
                    x, y = x0 + rng.random() * (x1 - x0), y0 + rng.random() * (y1 - y0)
                    points = [(x, y)]
                    horizontal = rng.random() < 0.5
                    for s in range(rng.integers(2, 6)):
                        length = 10 + rng.random() * 40
                        if horizontal:
                            x += length * rng.choice([-1, 1])
                        else:
                            y += length * rng.choice([-1, 1])
                        points.append((x, y))
                        horizontal = not horizontal
                    ld.line(points, fill=255, width=width)
                    ld.ellipse([x - width * 1.5, y - width * 1.5, x + width * 1.5, y + width * 1.5], fill=255)
            core = np.asarray(layer, dtype=np.float64)[..., None] / 255.0
            # a soft bloom round every line, baked in
            bloom = np.asarray(layer.filter(ImageFilter.GaussianBlur(width * 1.8)), dtype=np.float64)[..., None] / 255.0
            strength = rule.get("strength", 1.0)
            lit = np.clip(core + bloom * 0.6, 0, 1) * m * strength
            out = np.maximum(out, lit * colour)
        eye = getattr(self, "eye_glow", None)
        if eye is not None:
            colour = np.array(eye.get("colour", [120, 220, 255]), dtype=np.float64)
            canvas = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))
            d = ImageDraw.Draw(canvas)
            for (u0, u1, v0, v1), (fu, fv) in self.body.eye_boxes:
                r = (u1 - u0) * size / 2
                cx, cy = fu * size, (1 - fv) * size
                k = eye.get("iris", 0.42)
                d.ellipse([cx - r * k * 1.6, cy - r * k * 1.6, cx + r * k * 1.6, cy + r * k * 1.6], fill=tuple(int(c * 0.35) for c in colour))
                d.ellipse([cx - r * k, cy - r * k, cx + r * k, cy + r * k], fill=tuple(int(c) for c in colour))
                core = tuple(int(c + (255 - c) * 0.45) for c in colour)
                d.ellipse([cx - r * k * 0.4, cy - r * k * 0.4, cx + r * k * 0.4, cy + r * k * 0.4], fill=core)
            out = np.asarray(canvas, dtype=np.float64)
        return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))

    @staticmethod
    def finish_texture(out, covered):
        image = np.clip(out, 0, 255).astype(np.uint8)
        picture = Image.fromarray(image)
        # bleed past the UV islands' edges so filtering never pulls in black
        blurred = picture.filter(ImageFilter.MaxFilter(5))
        mask = Image.fromarray((covered.astype(np.uint8) * 255))
        return Image.composite(picture, blurred, mask)


def set_pixels(image, picture):
    """Puts a PIL picture into a Blender image (flipped: Blender's rows run bottom up)."""
    rgba = np.asarray(picture.convert("RGBA"), dtype=np.float32)[::-1] / 255.0
    image.scale(picture.width, picture.height)
    image.pixels.foreach_set(rgba.ravel())
    image.pack()


def get_pixels(image):
    w, h = image.size
    data = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(data)
    return data.reshape(h, w, 4)[::-1]


# ---- baked shading -------------------------------------------------------------------------------------

def bake_shading(targets, hide, samples=24, distance=0.12):
    """Ambient occlusion baked into each target's texture: creases, the gaps under plates and round the
    joints darken, so the body has depth even under the game's simple lights.
    targets: [(object, image, strength)] - strength is how dark full occlusion goes (0-1)."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = distance
    hidden = []
    for obj in hide:
        if obj is not None and not obj.hide_render:
            obj.hide_render = True
            hidden.append(obj)
    for obj, image, strength in targets:
        if obj is None or image is None:
            continue
        w, h = image.size
        ao = bpy.data.images.new(f"{obj.name}-ao", w, h)
        mat = obj.data.materials[0]
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = ao
        mat.node_tree.nodes.active = node
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.bake(type="AO", margin=8)
        occlusion = get_pixels(ao)[..., :1]
        colour = get_pixels(image)
        shaded = colour[..., :3] * (1 - strength + strength * occlusion)
        picture = Image.fromarray((np.clip(np.concatenate([shaded, colour[..., 3:]], axis=2), 0, 1) * 255).astype(np.uint8))
        set_pixels(image, picture)
        mat.node_tree.nodes.remove(node)
        bpy.data.images.remove(ao)
        log(f"shading baked into {obj.name}")
    for obj in hidden:
        obj.hide_render = False


# ---- wear and tear on the skin texture -------------------------------------------------------------------

def paint_details(spec, picture, body):
    """Over the painted body: grime up from the feet and on the hands, old scars, spattered blood, an
    android's panel seams at the joints, an alien's veins. "detail": {"grime": 0-1, "scars": count,
    "blood": 0-1, "seams": [bone parts], "veins": 0-1, "vein_colour": [r, g, b]}."""
    detail = spec.get("detail", {})
    if not detail:
        return picture
    size = picture.width
    rng = np.random.default_rng(31)
    image = np.asarray(picture.convert("RGB"), dtype=np.float64)

    def polygon(i):
        return [(body.uvs[t][0] * size, (1 - body.uvs[t][1]) * size) for t in body.faces[i][2] if t >= 0]

    def mask(value_of, blur=0):
        layer = Image.new("L", (size, size))
        d = ImageDraw.Draw(layer)
        for i in body.keep:
            value = value_of(body.info[i])
            if value > 0:
                poly = polygon(i)
                if len(poly) >= 3:
                    v = int(min(1.0, value) * 255)
                    d.polygon(poly, fill=v, outline=v)
        if blur:
            layer = layer.filter(ImageFilter.GaussianBlur(blur))
        return np.asarray(layer, dtype=np.float64)[..., None] / 255.0

    def noise(scale, blur):
        small = (rng.random((max(2, size // scale), max(2, size // scale))) * 255).astype(np.uint8)
        return np.asarray(Image.fromarray(small).resize((size, size), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur)),
                          dtype=np.float64)[..., None] / 255.0

    grime = detail.get("grime", 0.0)
    if grime:
        low = mask(lambda f: max(0.0, (0.34 - f["z"]) / 0.34) + (0.55 if "Hand" in f["part"] else 0.0), blur=6)
        dirt = np.clip(low * (0.5 + noise(20, 3)) * grime, 0, 1)
        image = image * (1 - 0.5 * dirt) + np.array([46, 36, 28]) * 0.5 * dirt

    seams = detail.get("seams")
    if seams:
        # panel lines where one bone's skin meets the next (shoulders, elbows, wrists, knees, the neck), and
        # round the face like a mask
        lines = Image.new("L", (size, size))
        d = ImageDraw.Draw(lines)
        owner = {}
        for i in body.keep:
            vs = body.faces[i][1]
            for a, b in zip(vs, vs[1:] + vs[:1]):
                owner.setdefault((min(a, b), max(a, b)), []).append(i)
        for (a, b), faces in owner.items():
            if len(faces) != 2:
                continue
            fa, fb = body.info[faces[0]], body.info[faces[1]]
            if fa["part"] == fb["part"] or not (fa["part"] in seams or fb["part"] in seams):
                continue
            for i in faces:
                vs, ts = body.faces[i][1], body.faces[i][2]
                pa, pb = ts[vs.index(a)], ts[vs.index(b)]
                if pa >= 0 and pb >= 0:
                    d.line([(body.uvs[pa][0] * size, (1 - body.uvs[pa][1]) * size),
                            (body.uvs[pb][0] * size, (1 - body.uvs[pb][1]) * size)], fill=255, width=3)
        line = np.asarray(lines.filter(ImageFilter.GaussianBlur(0.8)), dtype=np.float64)[..., None] / 255.0
        image = image * (1 - 0.6 * line)
        # and a fine highlight just beside each line, like the edge of a panel catching the light
        shine = np.asarray(lines.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1)), dtype=np.float64)[..., None] / 255.0
        image = image + np.clip(shine - line, 0, 1) * 22

    veins = detail.get("veins", 0.0)
    if veins:
        layer = Image.new("L", (size, size))
        d = ImageDraw.Draw(layer)
        skin = mask(lambda f: 1.0 if f["part"] not in ("Head",) or f["z"] < 0.9 else 0.4)
        for _ in range(int(220 * veins)):
            x, y = rng.random() * size, rng.random() * size
            if skin[int(y) % size, int(x) % size, 0] <= 0:
                continue
            a = rng.random() * math.tau
            points = [(x, y)]
            for _ in range(10):
                a += rng.normal(0, 0.45)
                x, y = x + math.cos(a) * 6, y + math.sin(a) * 6
                points.append((x, y))
            d.line(points, fill=200, width=2, joint="curve")
        vein = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.2)), dtype=np.float64)[..., None] / 255.0 * skin
        colour = np.array(detail.get("vein_colour", [70, 40, 70]), dtype=np.float64)
        image = image * (1 - 0.45 * vein) + colour * 0.45 * vein

    scars = detail.get("scars", 0)
    if scars:
        layer = Image.new("L", (size, size))
        d = ImageDraw.Draw(layer)
        torso = mask(lambda f: 1.0 if f["part"].startswith(("Spine", "Arm", "ForeArm", "Head", "Neck")) else 0.0)
        placed = 0
        tries = 0
        while placed < scars and tries < scars * 50:
            tries += 1
            x, y = rng.random() * size, rng.random() * size
            if torso[int(y), int(x), 0] <= 0:
                continue
            a = rng.random() * math.pi
            length = 14 + rng.random() * 40
            d.line([(x, y), (x + math.cos(a) * length, y + math.sin(a) * length)], fill=255, width=3)
            for k in range(int(length // 6)):
                cx = x + math.cos(a) * k * 6
                cy = y + math.sin(a) * k * 6
                d.line([(cx - math.sin(a) * 4, cy + math.cos(a) * 4), (cx + math.sin(a) * 4, cy - math.cos(a) * 4)], fill=150, width=1)
            placed += 1
        scar = np.asarray(layer.filter(ImageFilter.GaussianBlur(0.9)), dtype=np.float64)[..., None] / 255.0
        image = image * (1 - 0.35 * scar) + np.array([215, 170, 160]) * 0.35 * scar

    blood = detail.get("blood", 0.0)
    if blood:
        layer = Image.new("L", (size, size))
        d = ImageDraw.Draw(layer)
        upper = mask(lambda f: 1.0 if f["z"] > 0.45 and f["part"] not in ("Head", "Neck") else 0.0)
        for _ in range(int(60 * blood)):
            x, y = rng.random() * size, rng.random() * size
            if upper[int(y), int(x), 0] <= 0:
                continue
            for _ in range(rng.integers(3, 12)):
                dx, dy = rng.normal(0, 7, 2)
                r = 0.8 + rng.random() * 2.5
                d.ellipse([x + dx - r, y + dy - r, x + dx + r, y + dy + r], fill=int(150 + rng.random() * 105))
        spatter = np.asarray(layer.filter(ImageFilter.GaussianBlur(0.6)), dtype=np.float64)[..., None] / 255.0
        image = image * (1 - 0.7 * spatter) + np.array([70, 6, 8]) * 0.7 * spatter

    return Image.fromarray(np.clip(image, 0, 255).astype(np.uint8))
