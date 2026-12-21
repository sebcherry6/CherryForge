using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CherryForge.Desktop.Graphics;

// A fighter's 3D model: content/fighters/<id>/model/fighter.cfm, made by tools/export_fighter_model.py.
//
// The file, little-endian (strings are an int byte count then UTF-8):
//   "CFM1", int version (2)
//   int bones;  per bone: string name, int parent (-1 for the root), 16 floats inverse bind matrix
//   int parts;  per part: string name, 4 floats colour (linear), string texture file ("" for none),
//               int vertices; per vertex: 3 position, 3 normal, 2 uv, 4 bytes bone index, 4 floats weight
//               int indices; ushort each
//   float height (metres, feet to the top of the head)
//   int clips;  per clip: string name, float fps, int frames, float contact (seconds, -1 for none),
//               float travel (m/s a walk covers, 0 for none),
//               int markers; per marker: string name, float seconds (see Clip.Marker),
//               then bone by bone: byte flags (1 = the position moves, 2 = the rotation moves),
//                 the position: 3 floats, or 3 floats every frame if it moves,
//                 the rotation: 4 floats (x y z w), or 4 shorts every frame if it moves (divide by 32767)
//
// Everything is in the game's axes - x the way the fighter faces, y up, z towards the camera - in metres.
// Positions and rotations are each bone against its parent, so two clips can be blended bone by bone.
// Most bones only ever turn, and fingers often don't even do that, which is what keeps the file small.
public sealed class FighterModel : IDisposable
{
    private const int Version = 2;

    public sealed class Clip
    {
        public required string Name { get; init; }
        public float Fps { get; init; }
        public int Frames { get; init; }
        // when its punch or kick is at full reach, seconds in - -1 if it isn't a blow
        public float Contact { get; init; }
        // how fast it carries the body along before it was pinned in place, m/s - 0 if it doesn't walk
        public float Travel { get; init; }
        public required IReadOnlyDictionary<string, float> Markers { get; init; }
        public required Vector3[] Positions { get; init; }
        public required Quaternion[] Rotations { get; init; }

        public float Length => Frames > 1 ? (Frames - 1) / Fps : 0f;

        // A moment the exporter found in the clip, in seconds, or -1 if it hasn't got one:
        //   in, out             where it starts and stops really moving
        //   takeoff, touchdown  the feet leaving the floor and landing again
        //   fall, down          last upright, and first lying flat for good (knockdowns)
        public float Marker(string name) => Markers.TryGetValue(name, out var seconds) ? seconds : -1f;
    }

    public sealed class Part : IDisposable
    {
        public required VertexBuffer Vertices { get; init; }
        public required IndexBuffer Indices { get; init; }
        public required Vector3 Colour { get; init; }
        public Texture2D? Texture { get; init; }
        // what the part's made of, from its name: a part called Glow... gives off its own light (eyes, seams,
        // visors - drawn added on, so black in its texture is see-through), Armour... and Prop... are metal and
        // catch the light
        public PartKind Kind { get; init; }

        public void Dispose()
        {
            Vertices.Dispose();
            Indices.Dispose();
            Texture?.Dispose();
        }
    }

    // what the skinned shader wants per vertex: where, which way it faces, texture, and four bones with weights
    private struct SkinnedVertex : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector2 TextureCoordinate;
        public Byte4 BlendIndices;
        public Vector4 BlendWeights;

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(32, VertexElementFormat.Byte4, VertexElementUsage.BlendIndices, 0),
            new VertexElement(36, VertexElementFormat.Vector4, VertexElementUsage.BlendWeight, 0));

        VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    public int BoneCount => Parents.Length;
    public string[] BoneNames { get; private init; } = Array.Empty<string>();
    public int[] Parents { get; private init; } = Array.Empty<int>();
    public Matrix[] InverseBind { get; private init; } = Array.Empty<Matrix>();
    public IReadOnlyList<Part> Parts { get; private init; } = Array.Empty<Part>();
    public float Height { get; private init; }
    public IReadOnlyDictionary<string, Clip> Clips { get; private init; } = new Dictionary<string, Clip>();

    // null if it's missing, not a model file or an older version - the fighter just stays a sprite
    public enum PartKind { Skin, Metal, Glow }

    private static PartKind KindOf(string name) =>
        name.StartsWith("Glow", StringComparison.OrdinalIgnoreCase) ? PartKind.Glow
        : name.StartsWith("Armour", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Prop", StringComparison.OrdinalIgnoreCase)
          || name.StartsWith("Bits", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Katana", StringComparison.OrdinalIgnoreCase)
          || name.StartsWith("Baton", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Lance", StringComparison.OrdinalIgnoreCase)
            ? PartKind.Metal
            : PartKind.Skin;

    public static FighterModel? Load(GraphicsDevice device, string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            // a few MB: one read off the disk, then parsed from memory
            using var reader = new BinaryReader(new MemoryStream(File.ReadAllBytes(path)), Encoding.UTF8);
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "CFM1" || reader.ReadInt32() != Version)
                return null;

            string Text() => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            Vector3 ReadVector3() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

            int boneCount = reader.ReadInt32();
            var names = new string[boneCount];
            var parents = new int[boneCount];
            var inverseBind = new Matrix[boneCount];
            for (int i = 0; i < boneCount; i++)
            {
                names[i] = Text();
                parents[i] = reader.ReadInt32();
                var m = new float[16];
                for (int k = 0; k < 16; k++)
                    m[k] = reader.ReadSingle();
                inverseBind[i] = new Matrix(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7],
                                            m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
            }

            var folder = Path.GetDirectoryName(path) ?? "";
            int partCount = reader.ReadInt32();
            var parts = new List<Part>(partCount);
            for (int p = 0; p < partCount; p++)
            {
                var partName = Text();
                var colour = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var textureFile = Text();

                int vertexCount = reader.ReadInt32();
                var vertices = new SkinnedVertex[vertexCount];
                for (int v = 0; v < vertexCount; v++)
                {
                    vertices[v].Position = ReadVector3();
                    vertices[v].Normal = ReadVector3();
                    vertices[v].TextureCoordinate = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    vertices[v].BlendIndices = new Byte4(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                    vertices[v].BlendWeights = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }
                int indexCount = reader.ReadInt32();
                var indices = new ushort[indexCount];
                for (int i = 0; i < indexCount; i++)
                    indices[i] = reader.ReadUInt16();

                var vertexBuffer = new VertexBuffer(device, SkinnedVertex.Declaration, vertexCount, BufferUsage.WriteOnly);
                vertexBuffer.SetData(vertices);
                var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, indexCount, BufferUsage.WriteOnly);
                indexBuffer.SetData(indices);

                var texturePath = textureFile.Length > 0 ? Path.Combine(folder, textureFile) : null;
                parts.Add(new Part
                {
                    Vertices = vertexBuffer,
                    Indices = indexBuffer,
                    // the file's colours are linear (Blender's); the shader works in screen colours
                    Colour = new Vector3(MathF.Pow(colour.X, 1 / 2.2f), MathF.Pow(colour.Y, 1 / 2.2f), MathF.Pow(colour.Z, 1 / 2.2f)),
                    Texture = texturePath != null && File.Exists(texturePath) ? TextureLoader.LoadPng(device, texturePath) : null,
                    Kind = KindOf(partName)
                });
            }

            float height = reader.ReadSingle();

            int clipCount = reader.ReadInt32();
            var clips = new Dictionary<string, Clip>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < clipCount; c++)
            {
                var name = Text();
                float fps = reader.ReadSingle();
                int frames = reader.ReadInt32();
                float contact = reader.ReadSingle();
                float travel = reader.ReadSingle();

                int markerCount = reader.ReadInt32();
                var markers = new Dictionary<string, float>(markerCount, StringComparer.OrdinalIgnoreCase);
                for (int k = 0; k < markerCount; k++)
                {
                    var key = Text();
                    markers[key] = reader.ReadSingle();
                }

                // stored bone by bone, kept frame by frame (a whole pose sits together for sampling)
                var positions = new Vector3[frames * boneCount];
                var rotations = new Quaternion[frames * boneCount];
                for (int bone = 0; bone < boneCount; bone++)
                {
                    int flags = reader.ReadByte();
                    if ((flags & 1) != 0)
                    {
                        for (int f = 0; f < frames; f++)
                            positions[f * boneCount + bone] = ReadVector3();
                    }
                    else
                    {
                        var still = ReadVector3();
                        for (int f = 0; f < frames; f++)
                            positions[f * boneCount + bone] = still;
                    }

                    if ((flags & 2) != 0)
                    {
                        for (int f = 0; f < frames; f++)
                        {
                            var q = new Quaternion(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
                            q.Normalize();
                            rotations[f * boneCount + bone] = q;
                        }
                    }
                    else
                    {
                        var still = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                        for (int f = 0; f < frames; f++)
                            rotations[f * boneCount + bone] = still;
                    }
                }

                clips[name] = new Clip
                {
                    Name = name, Fps = fps, Frames = frames, Contact = contact, Travel = travel, Markers = markers,
                    Positions = positions, Rotations = rotations
                };
            }

            return new FighterModel
            {
                BoneNames = names, Parents = parents, InverseBind = inverseBind,
                Parts = parts, Height = height, Clips = clips
            };
        }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // a clip's pose at a time, bone against parent, smoothly between its baked frames
    public void Sample(Clip clip, float seconds, bool loop, Vector3[] positions, Quaternion[] rotations)
    {
        int bones = BoneCount;
        if (clip.Frames <= 1)
        {
            Array.Copy(clip.Positions, positions, bones);
            Array.Copy(clip.Rotations, rotations, bones);
            return;
        }

        float frame = seconds * clip.Fps;
        // a looping clip's last frame is its first again, so it wraps one short
        frame = loop ? Mod(frame, clip.Frames - 1) : Math.Clamp(frame, 0f, clip.Frames - 1);
        int a = Math.Min((int)frame, clip.Frames - 1);
        int b = Math.Min(a + 1, clip.Frames - 1);
        float t = frame - a;
        int from = a * bones, to = b * bones;
        for (int i = 0; i < bones; i++)
        {
            positions[i] = Vector3.Lerp(clip.Positions[from + i], clip.Positions[to + i], t);
            rotations[i] = Quaternion.Slerp(clip.Rotations[from + i], clip.Rotations[to + i], t);
        }
    }

    // bone-against-parent pose -> the matrices the skinned shader takes
    public void Skin(Vector3[] positions, Quaternion[] rotations, Matrix[] worlds, Matrix[] skin)
    {
        for (int i = 0; i < BoneCount; i++)
        {
            var local = Matrix.CreateFromQuaternion(rotations[i]);
            local.Translation = positions[i];
            worlds[i] = Parents[i] < 0 ? local : local * worlds[Parents[i]];
            skin[i] = InverseBind[i] * worlds[i];
        }
    }

    private static float Mod(float value, float length) => length <= 0 ? 0 : ((value % length) + length) % length;

    public void Dispose()
    {
        foreach (var part in Parts)
            part.Dispose();
    }
}
