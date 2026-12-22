using Microsoft.Xna.Framework;

namespace CherryForge.Desktop.Graphics;

// The clips are a shared library made standing up: most crouching moves, crouch blocks and crouching hit
// reactions don't have a crouching clip, and the air punches are standing punches. Played as they are, a
// fighter the fight has crouching stands up on screen (and gets hit over the top of, which looks wrong).
//
// Crouching, this drops the hips to the crouch's height and gives the legs the crouch's shape, keeping the upper
// body's motion. A kick keeps its kicking leg, bent at the knee (two-bone IK) so the foot still goes where the
// clip sends it - just never under the floor. In the air the legs tuck up the way they are halfway up a jump.
//
// tools/fit_hitboxes.py does exactly the same when it fits the hurt and hit boxes, so change both together.
internal sealed class PoseLayers
{
    // a clip already this close to the crouch's height is left as it is (metres)
    private const float CrouchDrop = 0.05f;
    // the lowest the kicking foot's ankle may go
    private const float FootFloor = 0.06f;
    private static readonly string[] KickWords = { "kick", "sweep", "stomp", "roundhouse", "knee" };

    private readonly bool _ready;
    private readonly int _hips;
    private readonly int[] _upLeg = new int[2], _leg = new int[2], _foot = new int[2], _toe = new int[2];

    private readonly Vector3[]? _crouchPositions;
    private readonly Quaternion[]? _crouchRotations;
    private readonly Matrix[] _crouchWorlds;
    private readonly Quaternion[]? _jumpRotations;
    private readonly Matrix[] _jumpWorlds;

    private readonly Matrix[] _worlds;
    private readonly Vector3[] _scratchPositions;
    private readonly Quaternion[] _scratchRotations;
    // which leg each kick clip kicks with: 0 left, 1 right, -1 not a kick
    private readonly Dictionary<FighterModel.Clip, int> _kicking = new();

    public PoseLayers(FighterModel model)
    {
        int n = model.BoneCount;
        _worlds = new Matrix[n];
        _crouchWorlds = new Matrix[n];
        _jumpWorlds = new Matrix[n];
        _scratchPositions = new Vector3[n];
        _scratchRotations = new Quaternion[n];

        int Bone(string name) => Array.IndexOf(model.BoneNames, name);
        _hips = Bone("Hips");
        string[] sides = { "Left", "Right" };
        for (int s = 0; s < 2; s++)
        {
            _upLeg[s] = Bone(sides[s] + "UpLeg");
            _leg[s] = Bone(sides[s] + "Leg");
            _foot[s] = Bone(sides[s] + "Foot");
            _toe[s] = Bone(sides[s] + "ToeBase");
        }
        _ready = _hips >= 0 && _upLeg.All(i => i >= 0) && _leg.All(i => i >= 0) && _foot.All(i => i >= 0)
                 && _upLeg.All(i => model.Parents[i] == _hips);
        if (!_ready)
            return;

        if (model.Clips.TryGetValue("crouch", out var crouch))
        {
            _crouchPositions = new Vector3[n];
            _crouchRotations = new Quaternion[n];
            model.Sample(crouch, 0f, false, _crouchPositions, _crouchRotations);
            WorldPose(model, _crouchPositions, _crouchRotations, _crouchWorlds);
        }

        if (model.Clips.TryGetValue("jump-up", out var jump))
        {
            float takeoff = jump.Marker("takeoff"), touchdown = jump.Marker("touchdown");
            float middle = takeoff >= 0f && touchdown > takeoff ? takeoff + 0.45f * (touchdown - takeoff) : jump.Length / 2f;
            var positions = new Vector3[n];
            _jumpRotations = new Quaternion[n];
            model.Sample(jump, middle, false, positions, _jumpRotations);
            WorldPose(model, positions, _jumpRotations, _jumpWorlds);
        }
    }

    // a standing clip being played crouching
    public void Crouch(FighterModel model, FighterModel.Clip clip, Vector3[] positions, Quaternion[] rotations)
    {
        if (!_ready || _crouchPositions == null || _crouchRotations == null)
            return;
        float drop = _crouchPositions[_hips].Y - positions[_hips].Y;
        if (drop > -CrouchDrop)
            return;

        WorldPose(model, positions, rotations, _worlds);
        var hipsInverse = Matrix.Transpose(Rotation(_worlds[_hips]));
        int kicking = KickingLeg(model, clip);
        positions[_hips] = new Vector3(positions[_hips].X, _crouchPositions[_hips].Y, positions[_hips].Z);

        for (int s = 0; s < 2; s++)
        {
            if (s != kicking)
            {
                // the thigh points the way the crouch's does, the rest of the leg bends as in the crouch
                rotations[_upLeg[s]] = Quaternion.CreateFromRotationMatrix(Rotation(_crouchWorlds[_upLeg[s]]) * hipsInverse);
                rotations[_leg[s]] = _crouchRotations[_leg[s]];
                rotations[_foot[s]] = _crouchRotations[_foot[s]];
                if (_toe[s] >= 0)
                    rotations[_toe[s]] = _crouchRotations[_toe[s]];
                continue;
            }

            // the kicking leg: reach for where the clip had the foot, from the lowered hip
            var hip0 = _worlds[_upLeg[s]].Translation;
            var knee0 = _worlds[_leg[s]].Translation;
            var foot0 = _worlds[_foot[s]].Translation;
            var hip = hip0 + new Vector3(0f, drop, 0f);
            var target = new Vector3(foot0.X, Math.Max(foot0.Y, FootFloor), foot0.Z);
            float thigh = Vector3.Distance(knee0, hip0);
            float shin = Vector3.Distance(foot0, knee0);
            var to = target - hip;
            float reach = to.Length();
            if (reach < 1e-4f || thigh < 1e-4f || shin < 1e-4f)
                continue;
            var direction = to / reach;
            float d = Math.Clamp(reach, Math.Abs(thigh - shin) + 1e-3f, thigh + shin - 1e-3f);
            // the knee bends the way it already was
            var pole = knee0 - hip0;
            var sideways = pole - Vector3.Dot(pole, direction) * direction;
            sideways = sideways.Length() > 1e-6f ? Vector3.Normalize(sideways) : Vector3.UnitX;
            float cos = (thigh * thigh + d * d - shin * shin) / (2f * thigh * d);
            float sin = MathF.Sqrt(Math.Max(0f, 1f - cos * cos));
            var knee = hip + thigh * (cos * direction + sin * sideways);
            var ankle = hip + d * direction;

            var thighRotation = Rotation(_worlds[_upLeg[s]]) * TurnBetween(knee0 - hip0, knee - hip);
            var shinRotation = Rotation(_worlds[_leg[s]]) * TurnBetween(foot0 - knee0, ankle - knee);
            rotations[_upLeg[s]] = Quaternion.CreateFromRotationMatrix(thighRotation * hipsInverse);
            rotations[_leg[s]] = Quaternion.CreateFromRotationMatrix(shinRotation * Matrix.Transpose(thighRotation));
        }
    }

    // a standing punch being played in the air: the legs tucked up as in the middle of a jump
    public void Air(FighterModel model, Vector3[] positions, Quaternion[] rotations)
    {
        if (!_ready || _jumpRotations == null)
            return;
        WorldPose(model, positions, rotations, _worlds);
        var hipsInverse = Matrix.Transpose(Rotation(_worlds[_hips]));
        for (int s = 0; s < 2; s++)
        {
            rotations[_upLeg[s]] = Quaternion.CreateFromRotationMatrix(Rotation(_jumpWorlds[_upLeg[s]]) * hipsInverse);
            rotations[_leg[s]] = _jumpRotations[_leg[s]];
            rotations[_foot[s]] = _jumpRotations[_foot[s]];
            if (_toe[s] >= 0)
                rotations[_toe[s]] = _jumpRotations[_toe[s]];
        }
    }

    // the foot further out in front of the hips when the kick lands
    private int KickingLeg(FighterModel model, FighterModel.Clip clip)
    {
        if (_kicking.TryGetValue(clip, out int side))
            return side;
        side = -1;
        if (KickWords.Any(w => clip.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
        {
            float at = clip.Contact > 0f ? clip.Contact : clip.Length / 2f;
            model.Sample(clip, at, false, _scratchPositions, _scratchRotations);
            WorldPose(model, _scratchPositions, _scratchRotations, _worlds);
            float hips = _worlds[_hips].Translation.X;
            side = _worlds[_foot[0]].Translation.X - hips >= _worlds[_foot[1]].Translation.X - hips ? 0 : 1;
        }
        _kicking[clip] = side;
        return side;
    }

    private static void WorldPose(FighterModel model, Vector3[] positions, Quaternion[] rotations, Matrix[] worlds)
    {
        for (int i = 0; i < model.BoneCount; i++)
        {
            var local = Matrix.CreateFromQuaternion(rotations[i]);
            local.Translation = positions[i];
            worlds[i] = model.Parents[i] < 0 ? local : local * worlds[model.Parents[i]];
        }
    }

    private static Matrix Rotation(Matrix world)
    {
        world.Translation = Vector3.Zero;
        return world;
    }

    // the turn taking direction a onto direction b (row vectors, like everything in XNA)
    private static Matrix TurnBetween(Vector3 a, Vector3 b)
    {
        a = Vector3.Normalize(a);
        b = Vector3.Normalize(b);
        var axis = Vector3.Cross(a, b);
        float sin = axis.Length();
        if (sin < 1e-6f)
            return Matrix.Identity;
        return Matrix.CreateFromAxisAngle(axis / sin, MathF.Atan2(sin, Vector3.Dot(a, b)));
    }
}
