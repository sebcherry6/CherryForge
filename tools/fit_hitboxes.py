"""
Fits every fighter's hurtboxes and hitboxes to its 3D model, so what gets hit is what you see.

The fight still runs on flat boxes, but the boxes in fighter.json were drawn round the old 2D sprites. This
poses the 3D model (content/fighters/<id>/model/fighter.cfm) at the moment of its clip the game shows for
each frame of each animation - the same timing rules as ModelRenderer - and draws the boxes round it:

  hurt  one round the head, chest and upper arms, one round the hips and legs, and one more for any arm or
        leg reaching out past those two (a punch or kick that's out can be hit, like in any fighting game)
  hit   only on the frames that already hit (the frame data doesn't change): round the hand or foot doing
        the hitting, picked as whichever is furthest from the chest, plus the end of the forearm or shin

Frames with no hurtbox (a teleport) stay that way, and throws, being thrown and projectiles are left alone.
Specials, supers and a fighter with a weapon (Hamon's katana) keep the reach they were designed with on top of
the fitted box - those clips are often stand-ins, and that reach is part of the balance. The normals follow the
model exactly.

It also crouches the crouching moves the way the game does (see crouch_layer) and fills in the contact time of
any blow clip the exporter couldn't find one for, in the model file (see fill_contacts).
Boxes are in the fighter's own pixels, the model's metres scaled by the same number the game draws it at
(its standing height over the model's height), so the standing height comes out exactly as before.

    python tools/fit_hitboxes.py              every fighter
    python tools/fit_hitboxes.py temper arc   just these
    python tools/fit_hitboxes.py --check      say what would change without writing anything
"""
import json
import os
import struct
import sys

import numpy as np

from greybox import ROOT, compact

FIGHTERS = os.path.join(ROOT, "content", "fighters")

# ---- the model file (see FighterModel.cs for the layout) ------------------------------------------------


def read_model(path):
    data = open(path, "rb").read()
    at = [4]

    def take(fmt):
        values = struct.unpack_from("<" + fmt, data, at[0])
        at[0] += struct.calcsize("<" + fmt)
        return values

    def text():
        n, = take("i")
        s = data[at[0]:at[0] + n].decode()
        at[0] += n
        return s

    assert data[:4] == b"CFM1"
    version, = take("i")
    bones = []
    for _ in range(take("i")[0]):
        name = text()
        parent, = take("i")
        bind = np.array(take("16f")).reshape(4, 4)
        bones.append((name, parent, bind))
    positions, joints, weights, part_names = [], [], [], []
    for _ in range(take("i")[0]):
        part_names.append(text())
        take("4f")
        text()
        count, = take("i")
        raw = np.frombuffer(data, dtype=np.uint8, count=count * 52, offset=at[0]).reshape(count, 52)
        at[0] += count * 52
        floats = raw[:, :32].copy().view("<f4")
        positions.append(floats[:, :3])
        joints.append(raw[:, 32:36].astype(np.int64))
        weights.append(raw[:, 36:52].copy().view("<f4"))
        indices, = take("i")
        at[0] += indices * 2
    height, = take("f")
    clips = {}
    nb = len(bones)
    for _ in range(take("i")[0]):
        name = text()
        contact_at = at[0] + 8
        fps, frames, contact, travel = take("fiff")
        markers = {}
        if version >= 2:
            for _ in range(take("i")[0]):
                key = text()
                markers[key], = take("f")
        pose = np.zeros((frames, nb, 7))
        for b in range(nb):
            flags, = take("B")
            if flags & 1:
                pose[:, b, :3] = np.array(take(f"{frames * 3}f")).reshape(frames, 3)
            else:
                pose[:, b, :3] = take("3f")
            if flags & 2:
                q = np.array(take(f"{frames * 4}h")).reshape(frames, 4) / 32767.0
                pose[:, b, 3:] = q / np.linalg.norm(q, axis=1, keepdims=True)
            else:
                pose[:, b, 3:] = take("4f")
        clips[name] = {"fps": fps, "frames": pose, "contact": contact, "markers": markers, "contact_at": contact_at,
                       "length": (frames - 1) / fps if frames > 1 else 0.0}
    return bones, np.vstack(positions), np.vstack(joints), np.vstack(weights), height, clips, part_names


def quaternion_matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w)],
                     [2 * (x * y - z * w), 1 - 2 * (z * z + x * x), 2 * (y * z + x * w)],
                     [2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (y * y + x * x)]])


def matrix_quaternion(m):
    """the other way: XNA's Quaternion.CreateFromRotationMatrix"""
    trace = m[0, 0] + m[1, 1] + m[2, 2]
    if trace > 0:
        s = np.sqrt(trace + 1.0)
        w = s * 0.5
        s = 0.5 / s
        return np.array([(m[1, 2] - m[2, 1]) * s, (m[2, 0] - m[0, 2]) * s, (m[0, 1] - m[1, 0]) * s, w])
    if m[0, 0] >= m[1, 1] and m[0, 0] >= m[2, 2]:
        s = np.sqrt(1.0 + m[0, 0] - m[1, 1] - m[2, 2])
        half = 0.5 / s
        return np.array([0.5 * s, (m[0, 1] + m[1, 0]) * half, (m[0, 2] + m[2, 0]) * half, (m[1, 2] - m[2, 1]) * half])
    if m[1, 1] > m[2, 2]:
        s = np.sqrt(1.0 + m[1, 1] - m[0, 0] - m[2, 2])
        half = 0.5 / s
        return np.array([(m[1, 0] + m[0, 1]) * half, 0.5 * s, (m[2, 1] + m[1, 2]) * half, (m[2, 0] - m[0, 2]) * half])
    s = np.sqrt(1.0 + m[2, 2] - m[0, 0] - m[1, 1])
    half = 0.5 / s
    return np.array([(m[2, 0] + m[0, 2]) * half, (m[2, 1] + m[1, 2]) * half, 0.5 * s, (m[0, 1] - m[1, 0]) * half])


def turn_between(a, b):
    """the row-vector rotation taking direction a onto direction b (a @ R = b)"""
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    axis = np.cross(a, b)
    sin = np.linalg.norm(axis)
    cos = float(np.dot(a, b))
    if sin < 1e-6:
        return np.eye(3)
    axis /= sin
    k = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
    column = np.eye(3) + sin * k + (1 - cos) * (k @ k)
    return column.T


# ---- crouching on clips made standing up ------------------------------------------------------------------
# Most crouching moves, crouch blocks and crouching hit reactions only have a standing clip. The game
# (Graphics/PoseLayers.cs) puts them in a crouch: the hips drop to the crouch's height and the legs take the crouch's
# shape, keeping the upper body's motion. A kick keeps its kicking leg, bent at the knee (two-bone IK) so the
# foot still goes where the clip sends it, just never under the floor. This is the same thing in numpy.

CROUCH_DROP = 0.05   # metres: a clip already this close to crouch height is left alone
FOOT_FLOOR = 0.06    # the lowest the kicking foot's ankle may go


def world_of(body, frame):
    rotations, positions = [], []
    for i, (_, parent, _) in enumerate(body.bones):
        r = quaternion_matrix(frame[i][3:])
        p = frame[i][:3].copy()
        if parent >= 0:
            p = p @ rotations[parent] + positions[parent]
            r = r @ rotations[parent]
        rotations.append(r)
        positions.append(p)
    return rotations, positions


def kick_side(body, clip_name):
    """which leg a kick clip kicks with: the foot furthest forward of the hips at contact (PoseLayers.KickingLeg)"""
    if not any(k in clip_name for k in KICKS):
        return None
    clip = body.clips[clip_name]
    at = clip["contact"] if clip["contact"] > 0 else clip["length"] / 2
    _, positions = world_of(body, body.sample(clip, at, False))
    hips = positions[body.index["Hips"]][0]
    left = positions[body.index["LeftFoot"]][0] - hips
    right = positions[body.index["RightFoot"]][0] - hips
    return "Left" if left >= right else "Right"


def crouch_layer(body, frame, kicking):
    crouch = body.crouch
    if crouch is None:
        return frame
    hips = body.index["Hips"]
    drop = crouch[hips][1] - frame[hips][1]
    if drop > -CROUCH_DROP:
        return frame
    before_rotations, before_positions = world_of(body, frame)
    crouch_rotations, _ = world_of(body, crouch)
    out = frame.copy()
    out[hips][1] = crouch[hips][1]
    hips_rotation = before_rotations[hips]
    for side in ("Left", "Right"):
        up, leg, foot = (body.index[side + n] for n in ("UpLeg", "Leg", "Foot"))
        if side != kicking:
            # the thigh points the way the crouch's does, the rest of the leg as in the crouch
            out[up][3:] = matrix_quaternion(crouch_rotations[up] @ hips_rotation.T)
            for bone in (leg, foot, body.index.get(side + "ToeBase")):
                if bone is not None:
                    out[bone][3:] = crouch[bone][3:]
            continue
        # the kicking leg: reach for where the foot was, from the lowered hip
        hip0, knee0, foot0 = before_positions[up], before_positions[leg], before_positions[foot]
        hip = hip0 + np.array([0.0, drop, 0.0])
        target = foot0.copy()
        target[1] = max(target[1], FOOT_FLOOR)
        thigh = np.linalg.norm(knee0 - hip0)
        shin = np.linalg.norm(foot0 - knee0)
        to = target - hip
        reach = np.linalg.norm(to)
        direction = to / reach
        d = min(max(reach, abs(thigh - shin) + 1e-3), thigh + shin - 1e-3)
        pole = knee0 - hip0
        side_way = pole - np.dot(pole, direction) * direction
        side_way = side_way / np.linalg.norm(side_way) if np.linalg.norm(side_way) > 1e-6 else np.array([1.0, 0, 0])
        cos = (thigh * thigh + d * d - shin * shin) / (2 * thigh * d)
        sin = np.sqrt(max(0.0, 1 - cos * cos))
        knee = hip + thigh * (cos * direction + sin * side_way)
        ankle = hip + d * direction
        thigh_rotation = before_rotations[up] @ turn_between(knee0 - hip0, knee - hip)
        shin_rotation = before_rotations[leg] @ turn_between(foot0 - knee0, ankle - knee)
        out[up][3:] = matrix_quaternion(thigh_rotation @ hips_rotation.T)
        out[leg][3:] = matrix_quaternion(shin_rotation @ thigh_rotation.T)
    return out


def air_layer(body, frame):
    """a punch in the air played on a standing clip: the legs tucked up the way they are mid-jump"""
    jump = body.jump
    if jump is None:
        return frame
    hips = body.index["Hips"]
    before_rotations, _ = world_of(body, frame)
    jump_rotations, _ = world_of(body, jump)
    out = frame.copy()
    for side in ("Left", "Right"):
        up = body.index[side + "UpLeg"]
        out[up][3:] = matrix_quaternion(jump_rotations[up] @ before_rotations[hips].T)
        for bone in (side + "Leg", side + "Foot", side + "ToeBase"):
            if bone in body.index:
                out[body.index[bone]][3:] = jump[body.index[bone]][3:]
    return out


# ---- which moment of which clip the game shows (ModelRenderer's rules) -------------------------------------

NEAREST = {
    "turn": "stand", "crouch-turn": "crouch", "stand-to-crouch": "crouch", "crouch-to-stand": "stand",
    "walk-back": "walk-forward", "run": "walk-forward", "hop-back": "jump-back",
    "jump-start": "crouch", "jump-forward": "jump-up", "jump-back": "jump-up", "land": "crouch",
    "guard-crouch": "guard-stand", "guard-air": "guard-stand", "guard-hit-stand": "guard-stand",
    "guard-hit-crouch": "guard-crouch", "guard-hit-air": "guard-air",
    "hit-high-medium": "hit-high-light", "hit-high-hard": "hit-high-medium",
    "hit-low-light": "hit-high-light", "hit-low-medium": "hit-low-light", "hit-low-hard": "hit-high-hard",
    "hit-crouch-light": "hit-low-light", "hit-crouch-medium": "hit-low-medium", "hit-crouch-hard": "hit-low-hard",
    "fall": "hit-high-hard", "bounce": "fall", "lie-down": "fall", "get-up": "stand",
    "dazed": "hit-high-light", "thrown": "hit-high-hard", "intro": "taunt", "taunt": "win",
    "win": "stand", "lose-time-over": "stand", "charge": "stand",
    "crouch-jab": "crouch-punch", "crouch-punch": "jab", "crouch-light-kick": "crouch-kick",
    "crouch-kick": "sweep", "air-punch": "air-kick", "air-medium-punch": "air-punch",
    "air-heavy-punch": "air-punch", "air-medium-kick": "air-kick", "air-heavy-kick": "air-kick",
    "air-kick": "front-kick", "throw": "heavy-punch",
}

LOOPS = {"stand", "walk-forward", "walk-back", "run", "crouch", "turn", "crouch-turn"}
GUARDS = {"guard-stand", "guard-crouch", "guard-air"}
AIRS = {"jump-up", "jump-forward", "jump-back", "hop-back"}
LEADS = {"jump-start", "stand-to-crouch", "crouch-to-stand", "get-up"}
LEFT_ALONE = {"throw", "throw-back", "thrown"}

FASTEST, SLOWEST, LEAD_FASTEST, LAND_FASTEST, ACTIVE_DRIFT = 2.0, 0.5, 4.0, 3.0, 0.3


def find_clip(clips, name):
    wanted = name
    for _ in range(8):
        if wanted in clips:
            return wanted
        wanted = NEAREST.get(wanted, "")
        if not wanted:
            break
    if "kick" in name and "front-kick" in clips:
        return "front-kick"
    if "straight" in clips and not name.startswith("hit"):
        return "straight"
    return "stand" if "stand" in clips else None


# A normal (stand-x ... air-c) whose animation has no clip of its own gets one by what it is: standing,
# crouching or in the air, a punch or a kick (from its name, or else its button), light, medium or heavy
# (its button). ModelRenderer.NormalClip is the same table.
PUNCH_WORDS = ("jab", "punch", "straight", "cross", "hook", "overhand", "uppercut", "palm", "elbow", "hammer",
               "shove", "heave", "smash", "forearm", "chop", "cut", "thrust", "club")
KICK_WORDS = ("kick", "knee", "stomp", "sweep")
NORMAL_CLIPS = {
    ("stand", "punch"): ("jab", "straight", "heavy-punch"),
    ("stand", "kick"): ("front-kick", "high-kick", "roundhouse"),
    ("crouch", "punch"): ("crouch-jab", "jab", "rising-punch"),
    ("crouch", "kick"): ("crouch-light-kick", "front-kick", "sweep"),
    ("air", "punch"): ("jab", "straight", "heavy-punch"),
    ("air", "kick"): ("air-kick", "air-medium-kick", "air-heavy-kick"),
}
# a word in the name that has a clip of its own, whatever the slot
NAMED_CLIPS = (("uppercut", "rising-punch"), ("hammer", "club"), ("smash", "club"), ("stomp", "stomp-kick"),
               ("sweep", "sweep"), ("knee", "breaker"))
# a clip there's a better one for
PREFER = {"low-sweep": "sweep"}


def normal_clip(clips, name, slot):
    """slot is the move's name, e.g. "crouch-b"; None if the animation isn't a normal's"""
    if slot is None:
        return None
    stance, button = slot.split("-")
    kind = ("punch" if any(w in name for w in PUNCH_WORDS) else "kick" if any(w in name for w in KICK_WORDS)
            else "punch" if button in "xyz" else "kick")
    for word, clip in NAMED_CLIPS:
        if word in name and clip in clips:
            if stance == "air" and word == "knee":
                return "air-kick" if "air-kick" in clips else clip
            if stance == "crouch" and word == "stomp" and "low-stomp" in clips:
                return "low-stomp"
            return clip
    clip = NORMAL_CLIPS[(stance, kind)]["xyzabc".index(button) % 3]
    return clip if clip in clips else None


def clip_for(clips, name, slot=None):
    if name in clips:
        better = PREFER.get(name)
        return better if better in clips else name
    return normal_clip(clips, name, slot) or find_clip(clips, name)


def marker(clip, name):
    return clip["markers"].get(name, -1.0)


def clip_end(clip):
    end = marker(clip, "out")
    return end if end > 0 else clip["length"]


def fight_clock(frames, shot_frame, shot):
    length, strike, active_end, hitting, forever = 0, -1, -1, False, False
    for i, frame in enumerate(frames):
        boxes = bool(frame.get("hit"))
        if strike < 0 and (boxes or i == shot_frame):
            strike, hitting = length, boxes
        elif hitting and not boxes:
            active_end, hitting = length, False
        forever |= frame["ticks"] < 0
        length += max(frame["ticks"], 0)
    if hitting:
        active_end = length
    if strike >= 0 and active_end < 0:
        active_end = strike
    if shot and shot.get("hits", 1) > 1 and strike >= 0:
        recovery = max(frames[-1]["ticks"], 0)
        life = int(shot.get("life", 0))
        last = strike + life if forever else min(strike + life, length - recovery)
        active_end = max(active_end, last)
    return (-1 if forever else length), strike, active_end


def strike_time(clip, ticks, length, strike, active_end):
    contact = clip["contact"]
    begin = min(contact, max(max(0.0, marker(clip, "in")), contact - FASTEST * strike / 60))
    if ticks <= strike:
        return begin + (contact - begin) * ticks / strike if strike > 0 else contact
    t = contact + (min(ticks, active_end) - strike) / 60 * ACTIVE_DRIFT
    if ticks > active_end:
        rate = (min(max((clip_end(clip) - t) / ((length - active_end) / 60), SLOWEST), FASTEST)
                if length > active_end else 1.0)
        t += (ticks - active_end) / 60 * rate
    return min(t, clip["length"])


def default_time(clip, ticks, length):
    start = max(0.0, marker(clip, "in"))
    span = max(clip_end(clip) - start, 0.0)
    rate = min(max(span / (length / 60), SLOWEST), FASTEST) if length > 0 else 1.0
    return min(start + ticks / 60 * rate, clip["length"])


def moments(name, clip, frames, index, length, strike, active_end):
    """the clip times (seconds) frame `index` of animation `name` shows - a few across the frame"""
    first = sum(max(f["ticks"], 0) for f in frames[:index])
    ticks = frames[index]["ticks"]
    span = [first] if ticks <= 1 else [first, first + ticks // 2, first + ticks - 1]
    if ticks < 0:
        span = [first, first + 20]
    progress = lambda t: min(max(t / length, 0.0), 1.0) if length > 0 else 1.0

    if name in LOOPS or (name in GUARDS and marker(clip, "hold") < 0):
        return list(np.linspace(0, clip["length"], 12))
    if name in GUARDS:
        hold = marker(clip, "hold")
        return list(np.linspace(0, hold, 6))
    # in the air the clip follows the flight, so frame i of n shows that part of the way through it
    share = lambda a, b: list(np.linspace(a + (b - a) * index / len(frames), a + (b - a) * (index + 1) / len(frames), 4))
    takeoff, touchdown = marker(clip, "takeoff"), marker(clip, "touchdown")
    if name in AIRS and 0 <= takeoff < touchdown:
        return share(takeoff, touchdown)
    fall, down = marker(clip, "fall"), marker(clip, "down")
    if name == "fall" and 0 <= fall < down:
        return share(fall, down)
    if name == "bounce" and down >= 0:
        return [min(down + t / 60, clip["length"]) for t in span]
    if name == "lie-down" and down >= 0:
        return [clip["length"]]
    if name in LEADS:
        end = takeoff if name == "jump-start" and takeoff > 0 else clip_end(clip)
        start = min(end, max(max(0.0, marker(clip, "in")), end - LEAD_FASTEST * max(length, 1) / 60))
        return [start + (end - start) * progress(t) for t in span]
    if name == "land":
        # it starts from wherever the jump left off - near the clip's start is close enough
        start = 0.0
        end = max(start, min(clip_end(clip), start + LAND_FASTEST * max(length, 1) / 60))
        return [start + (end - start) * progress(t) for t in span]
    if strike >= 0 and 0 < clip["contact"] < clip["length"]:
        return [strike_time(clip, t, length, strike, active_end) for t in span]
    return [default_time(clip, t, length) for t in span]


# ---- posing and the boxes -------------------------------------------------------------------------------

def region_of(bone):
    side = "L" if bone.startswith("Left") else "R" if bone.startswith("Right") else ""
    part = bone[4:] if side == "L" else bone[5:] if side == "R" else bone
    if part in ("Head", "Neck"):
        return "head"
    if part in ("Spine", "Spine1", "Spine2", "Shoulder"):
        return "chest"
    if part == "Hips":
        return "hips"
    if part == "Arm":
        return "upperarm"
    if part == "ForeArm":
        return "forearm" + side
    if part.startswith("Hand"):
        return "hand" + side
    if part == "UpLeg":
        return "thigh"
    if part == "Leg":
        return "shin" + side
    if part in ("Foot", "ToeBase"):
        return "foot" + side
    return "chest"


class Body:
    def __init__(self, path):
        self.bones, self.points, self.joints, self.weights, self.height, self.clips, parts = read_model(path)
        # a fighter with a blade or a baton has reach the model doesn't show (it's held upright in the punch clips)
        self.armed = any(p.startswith(("Katana", "Baton", "Lance")) for p in parts)
        self.names = [b[0] for b in self.bones]
        dominant = self.joints[np.arange(len(self.joints)), np.argmax(self.weights, axis=1)]
        regions = [region_of(self.names[j]) for j in dominant]
        self.masks = {r: np.array([x == r for x in regions]) for r in set(regions)}
        self.homogeneous = np.c_[self.points, np.ones(len(self.points))]
        self.index = {name: i for i, name in enumerate(self.names)}
        self.crouch = self.sample(self.clips["crouch"], 0.0, False) if "crouch" in self.clips else None
        jump = self.clips.get("jump-up")
        self.jump = None
        if jump is not None:
            takeoff, touchdown = marker(jump, "takeoff"), marker(jump, "touchdown")
            middle = takeoff + 0.45 * (touchdown - takeoff) if 0 <= takeoff < touchdown else jump["length"] / 2
            self.jump = self.sample(jump, middle, False)

    def sample(self, clip, seconds, loop):
        frames = clip["frames"]
        n = len(frames)
        f = seconds * clip["fps"]
        f = f % max(n - 1, 1) if loop else min(max(f, 0.0), n - 1)
        a = int(f)
        b = min(a + 1, n - 1)
        u = f - a
        out = frames[a].copy()
        out[:, :3] = frames[a][:, :3] * (1 - u) + frames[b][:, :3] * u
        qa, qb = frames[a][:, 3:], frames[b][:, 3:].copy()
        qb[np.sum(qa * qb, axis=1) < 0] *= -1
        q = qa * (1 - u) + qb * u
        out[:, 3:] = q / np.linalg.norm(q, axis=1, keepdims=True)
        return out

    def pose(self, frame):
        """the skinned vertices and each bone's position, in metres"""
        worlds = []
        for i, (_, parent, _) in enumerate(self.bones):
            local = np.eye(4)
            local[:3, :3] = quaternion_matrix(frame[i][3:])
            local[3, :3] = frame[i][:3]
            worlds.append(local if parent < 0 else local @ worlds[parent])
        skin = np.array([self.bones[i][2] @ worlds[i] for i in range(len(self.bones))])
        out = np.zeros((len(self.points), 3))
        for c in range(4):
            m = skin[self.joints[:, c]]
            out += self.weights[:, c:c + 1] * np.einsum("ni,nij->nj", self.homogeneous, m)[:, :3]
        return out, {self.names[i]: worlds[i][3, :3] for i in range(len(worlds))}


def bounds(points):
    return [points[:, 0].min(), points[:, 1].min(), points[:, 0].max(), points[:, 1].max()]


def union(a, b):
    return [min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3])]


def to_box(b, scale, pad=0.0):
    # metres (x forward, y up) to the fight's pixels (x forward, y down)
    left, bottom, right, top = b
    return [int(round(left * scale - pad)), int(round(-top * scale - pad)),
            int(round(right * scale + pad)), int(round(-bottom * scale + pad))]


# how far a limb has to stick out past the body before it gets a box of its own, in pixels
REACH_OUT = 18
# hurtboxes sit a touch inside the silhouette, hitboxes a touch outside it
HURT_INSET = 3
HIT_PAD = 6


KICKS = ("kick", "sweep", "stomp", "roundhouse", "knee")
PUNCHES = ("jab", "punch", "straight", "uppercut", "elbow", "palm", "club")


def boxes_for(body, poses, scale, hitting, kind="hand"):
    """hurt and hit boxes covering every pose in `poses` (one fight frame)"""
    parts = {}
    hands, feet = {}, {}
    for vertices, joints in poses:
        def grab(*regions):
            mask = np.zeros(len(vertices), dtype=bool)
            for r in regions:
                if r in body.masks:
                    mask |= body.masks[r]
            return vertices[mask][:, :2] if mask.any() else None

        groups = {
            "upper": grab("head", "chest", "upperarm"),
            "lower": grab("hips", "thigh"),
            "armL": grab("forearmL", "handL"), "armR": grab("forearmR", "handR"),
            "legL": grab("shinL", "footL"), "legR": grab("shinR", "footR"),
        }
        for key, points in groups.items():
            if points is not None:
                b = bounds(points)
                parts[key] = union(parts[key], b) if key in parts else b

        if hitting:
            chest = joints.get("Spine2", joints.get("Spine1"))[:2]
            hips = joints["Hips"][:2]
            floor = vertices[:, 1].min()
            for side in "LR":
                for limb, end, near in (("hand", "Hand", "forearm"), ("foot", "Foot", "shin")):
                    bone = ("Left" if side == "L" else "Right") + end
                    tip = grab(limb + side)
                    root = grab(near + side)
                    if tip is None or bone not in joints:
                        continue
                    # the end of the forearm or shin, the part nearest the hand or foot
                    if root is not None:
                        joint = joints[bone][:2]
                        reach = 0.12 if limb == "hand" else 0.2
                        root = root[np.linalg.norm(root - joint, axis=1) < reach]
                        tip = np.vstack([tip, root]) if len(root) else tip
                    centre = tip.mean(axis=0)
                    if limb == "hand":
                        # the arm that's out: furthest from the chest
                        score = np.linalg.norm(centre - chest)
                    else:
                        # the leg that's out: forward and off the floor, not the one standing on it
                        score = (centre[0] - hips[0]) + 0.5 * (centre[1] - floor)
                    key = limb + side
                    store = hands if limb == "hand" else feet
                    best = store.get(key)
                    b = bounds(tip)
                    store[key] = (max(score, best[0]) if best else score, union(best[1], b) if best else b,
                                  max(centre[1] - floor, best[2]) if best else centre[1] - floor)

    upper, lower = parts["upper"], parts["lower"]
    core = union(upper, lower)
    hurt_metres = [upper, lower]
    for limb, joins in (("armL", "upper"), ("armR", "upper"), ("legL", "lower"), ("legR", "lower")):
        if limb not in parts:
            continue
        b = parts[limb]
        out = max(core[0] - b[0], b[2] - core[2], core[1] - b[1], b[3] - core[3]) * scale
        if out > REACH_OUT:
            hurt_metres.append(b)
        elif joins == "upper":
            hurt_metres[0] = union(hurt_metres[0], b)
        else:
            hurt_metres[1] = union(hurt_metres[1], b)
    hurt = [to_box(b, scale, -HURT_INSET) for b in hurt_metres]

    # the hand or foot doing the hitting (see striking_with): whichever of the two is furthest out
    hit = None
    if hitting:
        best_hand = max(hands.values(), key=lambda c: c[0]) if hands else None
        best_foot = max(feet.values(), key=lambda c: c[0]) if feet else None
        chosen = (best_foot or best_hand) if kind == "foot" else (best_hand or best_foot)
        if chosen:
            hit = [to_box(chosen[1], scale, HIT_PAD)]
    return hurt, hit


# ---- contact times ---------------------------------------------------------------------------------------
# The game lines a blow's clip up so the fist or foot is fully out on the fight's first hitting frame, using
# the clip's contact time from the model file. The exporter couldn't find one for some clips (sweeps, the
# crouching jab and light kick, Breaker's palm...), so those swung on the wrong beat. This finds it the same
# way the hitboxes pick what's hitting - the moment the fist or foot doing it is furthest out - and writes it
# into the model file.

def striking_with(body, clip_name):
    """'hand' or 'foot': what a blow clip hits with. Most say so in their name; for the rest (specials), it's
    whichever of the hands or feet moves furthest from where it started - Breaker's clip is a knee, say"""
    if any(k in clip_name for k in KICKS):
        return "foot"
    if any(k in clip_name for k in PUNCHES):
        return "hand"
    clip = body.clips[clip_name]
    start = max(0.0, marker(clip, "in"))
    rest = world_of(body, body.sample(clip, start, False))[1]
    hips0 = rest[body.index["Hips"]]
    moved = {"hand": 0.0, "foot": 0.0}
    for t in np.arange(start, clip_end(clip), 2.0 / clip["fps"]):
        positions = world_of(body, body.sample(clip, t, False))[1]
        hips = positions[body.index["Hips"]]
        for kind, end in (("hand", "Hand"), ("foot", "Foot")):
            for side in ("Left", "Right"):
                i = body.index[side + end]
                moved[kind] = max(moved[kind], np.linalg.norm((positions[i] - hips) - (rest[i] - hips0)))
    return "foot" if moved["foot"] > moved["hand"] else "hand"


def extension(body, kind, frame):
    _, positions = world_of(body, frame)
    at = lambda name: positions[body.index[name]]
    chest = at("Spine2") if "Spine2" in body.index else at("Spine1")
    hips = at("Hips")
    if kind == "hand":
        # a punch is at full stretch when the fist's furthest from the chest
        return max(np.linalg.norm((at(s + "Hand") - chest)[:2]) for s in ("Left", "Right"))
    # a kick when the foot's furthest out in front
    return max(at(s + "Foot")[0] - hips[0] for s in ("Left", "Right"))


def fill_contacts(model_path, body, clip_names):
    data = None
    for name in sorted(clip_names):
        clip = body.clips[name]
        if clip["contact"] > 0:
            continue
        start = max(0.0, marker(clip, "in"))
        end = clip_end(clip)
        times = np.arange(start, end, 1.0 / clip["fps"])
        if len(times) < 2:
            continue
        kind = striking_with(body, name)
        best = max(times, key=lambda t: extension(body, kind, body.sample(clip, t, False)))
        # not right at the very start or end, where there's no wind-up or follow-through to show
        best = float(min(max(best, start + 2.0 / clip["fps"]), end - 2.0 / clip["fps"]))
        clip["contact"] = best
        if data is None:
            data = bytearray(open(model_path, "rb").read())
        struct.pack_into("<f", data, clip["contact_at"], best)
        print(f"    {name}: contact at {best:.2f}s")
    return data


# ---- a whole fighter --------------------------------------------------------------------------------------

class Plan:
    """what the game does with each of a fighter's animations: which clip, crouched or tucked up, and when"""

    def __init__(self, fighter, body):
        self.fighter, self.body = fighter, body
        moves = fighter["moves"]
        animations = fighter["animations"]

        # the game sizes the model so its full height is the standing hurtbox's top (ModelRenderer.Prepare)
        stand = animations["stand"]
        self.sprite_height = max(-box[1] for frame in stand["frames"]
                                 for box in frame.get("hurt", stand.get("hurt", [])))
        self.scale = self.sprite_height / body.height

        # which animations a move plays, and the frame its projectile leaves on
        self.shots, self.projectile_animations = {}, set()
        for move in moves.values():
            shot = move.get("projectile")
            if shot:
                if shot.get("animation"):
                    self.projectile_animations.add(shot["animation"])
                self.shots.setdefault(move.get("animation"), shot)

        # which normal plays each animation (stand-x ... air-c), for picking its clip; these follow the model
        # exactly, everything else keeps its designed reach as well
        self.slots = {}
        for key, move in moves.items():
            parts = key.split("-")
            if len(parts) == 2 and parts[0] in ("stand", "crouch", "air") and parts[1] in tuple("xyzabc"):
                self.slots.setdefault(move.get("animation"), key)
        self.in_air = {m.get("animation") for m in moves.values() if m.get("stance") == "air"}

        # animations the fight plays crouching (ModelRenderer crouches the model for them, see crouch_layer)
        self.crouching = {m.get("animation") for m in moves.values() if m.get("stance") == "crouch"}
        self.crouching |= {"guard-crouch", "guard-hit-crouch", "hit-crouch-light", "hit-crouch-medium",
                           "hit-crouch-hard"}
        self._kinds = {}

    def clip_name(self, name):
        return clip_for(self.body.clips, name, self.slots.get(name))

    def kind(self, clip_name):
        if clip_name not in self._kinds:
            self._kinds[clip_name] = striking_with(self.body, clip_name)
        return self._kinds[clip_name]

    def poses(self, name, index):
        """the clip and the poses (skinned) frame `index` of animation `name` shows"""
        body = self.body
        clip_name = self.clip_name(name)
        clip = body.clips[clip_name]
        frames = self.fighter["animations"][name]["frames"]
        shot = self.shots.get(name)
        length, strike, active_end = fight_clock(frames, (shot["frame"] - 1) if shot else -1, shot)
        loop = name in LOOPS or (name in GUARDS and marker(clip, "hold") < 0)
        seconds = moments(name, clip, frames, index, length, strike, active_end)
        samples = [body.sample(clip, s, loop) for s in seconds]
        if name in self.crouching:
            kicking = kick_side(body, clip_name)
            samples = [crouch_layer(body, f, kicking) for f in samples]
        elif name in self.in_air and not clip_name.startswith("air"):
            samples = [air_layer(body, f) for f in samples]
        poses = [body.pose(f) for f in samples]
        if loop and len(poses) > 2:
            # a stance or a walk cycle: the boxes of its most typical moment, not all of them at once (a walk
            # would cover a whole stride)
            core = np.array([boxes_for(body, [p], self.scale, False)[0][:2] for p in poses], dtype=float)
            middle = np.median(core, axis=0)
            poses = [poses[int(np.argmin(np.abs(core - middle).sum(axis=(1, 2))))]]
        return clip_name, poses


def fit(fighter_id, write):
    folder = os.path.join(FIGHTERS, fighter_id)
    model_path = os.path.join(folder, "model", "fighter.cfm")
    json_path = os.path.join(folder, "fighter.json")
    if not os.path.exists(model_path):
        print(f"{fighter_id}: no 3D model, skipped")
        return
    with open(json_path, encoding="utf-8") as f:
        fighter = json.load(f)
    body = Body(model_path)
    plan = Plan(fighter, body)
    animations = fighter["animations"]

    # the clips the fight's blows play, so each has its contact time
    blows = {plan.clip_name(m["animation"]) for m in fighter["moves"].values()
             if m.get("hits") and m.get("animation") in animations}
    patched = fill_contacts(model_path, body, {b for b in blows if b})
    if patched is not None and write:
        with open(model_path, "wb") as f:
            f.write(patched)

    changed = 0
    reach = {}
    for name, animation in animations.items():
        if name in LEFT_ALONE or name in plan.projectile_animations or plan.clip_name(name) is None:
            continue
        for index, frame in enumerate(animation["frames"]):
            had_hurt = frame.get("hurt", animation.get("hurt"))
            hitting = bool(frame.get("hit"))
            if not had_hurt and not hitting:
                continue
            clip_name, poses = plan.poses(name, index)
            hurt, hit = boxes_for(body, poses, plan.scale, hitting, plan.kind(clip_name) if hitting else "hand")
            if name == "stand":
                # keep the standing height exactly, it's what the game sizes the model by
                hurt[0][1] = -plan.sprite_height
            if had_hurt and "hurt" in frame and frame["hurt"] != hurt:
                frame["hurt"] = hurt
                changed += 1
            if hitting and hit and (body.armed or name not in plan.slots):
                # a weapon's reach, and a special's, stays what it was designed to be on top of where the hand or
                # foot really is: the special clips are stand-ins as often as not, and their reach is balance
                every = hit + frame["hit"]
                hit = [[min(b[0] for b in every), min(b[1] for b in every),
                        max(b[2] for b in every), max(b[3] for b in every)]]
            if hitting and hit and frame["hit"] != hit:
                old = max(b[2] for b in frame["hit"])
                reach[f"{name}#{index + 1}"] = (old, max(b[2] for b in hit))
                frame["hit"] = hit
                changed += 1

    print(f"{fighter_id}: {changed} frames refitted, {plan.scale:.1f} px a metre")
    for key, (old, new) in sorted(reach.items(), key=lambda kv: kv[1][1] - kv[1][0]):
        if abs(new - old) >= 30:
            print(f"    {key}: reach {old} -> {new}")
    if write:
        with open(json_path, "w", encoding="utf-8") as f:
            f.write(compact(fighter) + "\n")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    write = "--check" not in sys.argv
    ids = args or sorted(d for d in os.listdir(FIGHTERS) if os.path.isdir(os.path.join(FIGHTERS, d)))
    for fighter_id in ids:
        fit(fighter_id, write)


if __name__ == "__main__":
    main()
