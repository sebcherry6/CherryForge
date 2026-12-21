using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws an arena's 3D scene (arena.json "scene") into the world target, before the 2D layers and fighters.
// Plain MonoGame BasicEffect - textured, lit by the arena's lights, fogged - so no shader has to be built.
// The camera matches the flat arenas exactly at the fight plane, so fighters stand on the 3D floor.
public sealed class SceneRenderer : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly SpriteTextureCache _cache;
    private readonly BasicEffect _effect;
    private readonly Dictionary<ArenaScene, Built> _built = new();

    // The scene turned into vertex buffers: one per material for everything that stands still, and one per
    // moving shape (so it can be swung, spun or bobbed with a matrix). Materials whose texture scrolls keep
    // their vertices, and get their texture coordinates slid along every frame.
    private sealed class Mesh
    {
        public required SceneMaterial Material;
        public required VertexBuffer Buffer;
        public required VertexPositionNormalTexture[] Vertices;
        public SceneShape? Shape;                      // set for a moving shape
        public VertexPositionNormalTexture[]? Scrolled; // reused every frame for scrolling materials
    }

    private sealed class Built
    {
        public readonly List<Mesh> Meshes = new();
    }

    public SceneRenderer(GraphicsDevice device, SpriteTextureCache cache)
    {
        _device = device;
        _cache = cache;
        _effect = new BasicEffect(device)
        {
            LightingEnabled = true,
            PreferPerPixelLighting = true,
            SpecularPower = 24
        };
    }

    public void Draw(ArenaDefinition arena, float cameraX, float cameraY, long tick)
    {
        var scene = arena.Scene;
        if (scene == null)
            return;
        if (!_built.TryGetValue(scene, out var built))
        {
            built = Build(scene);
            _built[scene] = built;
        }

        _device.Clear(new Color(scene.Background.R, scene.Background.G, scene.Background.B));
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.BlendState = BlendState.Opaque;
        _device.SamplerStates[0] = SamplerState.LinearWrap;

        var (view, projection) = CameraFor(arena.Stage, arena, cameraX, cameraY);
        _effect.View = view;
        _effect.Projection = projection;

        _effect.FogEnabled = scene.FogEnd > scene.FogStart;
        _effect.FogColor = new Vector3(scene.FogColour.R, scene.FogColour.G, scene.FogColour.B) / 255f;
        _effect.FogStart = scene.FogStart;
        _effect.FogEnd = scene.FogEnd;
        ApplyLights(_effect, arena, tick);

        float seconds = tick / 60f;
        foreach (var mesh in built.Meshes)
        {
            Scroll(mesh, seconds);
            DrawBuffer(mesh.Material, mesh.Buffer, mesh.Shape == null ? Matrix.Identity : MotionOf(mesh.Shape, seconds), tick);
        }

        _device.SetVertexBuffer(null);
    }

    // a moving shape's matrix: spun and swung round the point it hangs from, then raised or lowered
    private static Matrix MotionOf(SceneShape shape, float seconds)
    {
        var (spin, swing, rise) = shape.Motion(seconds);
        var pivot = new Vector3(shape.X, shape.Top, shape.Z);
        return Matrix.CreateTranslation(-pivot)
               * Matrix.CreateRotationY(MathHelper.ToRadians(spin))
               * Matrix.CreateRotationZ(MathHelper.ToRadians(swing))
               * Matrix.CreateTranslation(pivot + new Vector3(0, rise, 0));
    }

    // slides a scrolling material's texture along
    private static void Scroll(Mesh mesh, float seconds)
    {
        var (u, v) = mesh.Material.Scroll;
        if ((u == 0 && v == 0) || mesh.Buffer is not DynamicVertexBuffer dynamic)
            return;
        var shift = new Vector2(u * seconds % 1f, v * seconds % 1f);
        var moved = mesh.Scrolled ??= new VertexPositionNormalTexture[mesh.Vertices.Length];
        for (int i = 0; i < moved.Length; i++)
        {
            var vertex = mesh.Vertices[i];
            moved[i] = new VertexPositionNormalTexture(vertex.Position, vertex.Normal, vertex.TextureCoordinate + shift);
        }
        dynamic.SetData(moved, 0, moved.Length, SetDataOptions.Discard);
    }

    private void DrawBuffer(SceneMaterial material, VertexBuffer buffer, Matrix world, long tick)
    {
        _effect.World = world;
        var texture = material.Texture.Length > 0 ? _cache.GetImage(material.Texture) : null;
        _effect.TextureEnabled = texture != null;
        _effect.Texture = texture;
        _effect.DiffuseColor = new Vector3(material.Tint.R, material.Tint.G, material.Tint.B);
        float glow = material.Pulse <= 0 ? 1 : 1 - material.Pulse * (0.5f + 0.5f * MathF.Sin(tick * 0.05f));
        _effect.EmissiveColor = new Vector3(material.Emissive.R, material.Emissive.G, material.Emissive.B) * glow;
        _effect.SpecularColor = Vector3.Zero;

        _device.SetVertexBuffer(buffer);
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _device.DrawPrimitives(PrimitiveType.TriangleList, 0, buffer.VertexCount / 3);
        }
    }

    // The camera for the fight in 3D - the arena's scene, and the 3D fighters standing in it. Looking straight
    // ahead from Eye, with the lens shifted so the screen shows the fight plane from Height - 120 to
    // Height + 120 - exactly what a flat arena shows - however high the camera really is. An arena without a
    // scene gets a plain camera at a middling distance, so 3D fighters still stand where its sprites would.
    public static (Matrix View, Matrix Projection) CameraFor(StageDefinition stage, ArenaDefinition? arena, float cameraX, float cameraY)
    {
        var camera = arena?.Scene is { } scene
            ? scene.Camera(cameraX, cameraY, stage.ZOffset)
            : PlainCamera(cameraX, cameraY, stage.ZOffset);
        var eye = new Vector3(camera.X, camera.Eye, camera.Distance);
        var view = Matrix.CreateLookAt(eye, new Vector3(camera.X, camera.Eye, 0), Vector3.Up);
        const float near = 2f;
        float k = near / camera.Distance;
        float halfWidth = ArenaDefinition.ScreenWidth / 2f, halfHeight = ArenaDefinition.ScreenHeight / 2f;
        float below = camera.Height - halfHeight - camera.Eye, above = camera.Height + halfHeight - camera.Eye;
        return (view, Matrix.CreatePerspectiveOffCenter(-halfWidth * k, halfWidth * k, below * k, above * k, near, 20000f));
    }

    private static (float X, float Height, float Eye, float Distance) PlainCamera(float cameraX, float cameraY, float zOffset)
    {
        float height = zOffset - cameraY - ArenaDefinition.ScreenHeight / 2f;
        return (cameraX, height, height, 400f);
    }

    // the arena's first three lights, as lights shining in from where they are towards the middle of the stage
    public static void ApplyLights(IEffectLights effect, ArenaDefinition arena, long tick)
    {
        var a = arena.Ambient;
        effect.AmbientLightColor = new Vector3(a.R, a.G, a.B) / 255f * 0.55f;
        var slots = new[] { effect.DirectionalLight0, effect.DirectionalLight1, effect.DirectionalLight2 };
        for (int i = 0; i < slots.Length; i++)
        {
            if (i >= arena.Lights.Count)
            {
                slots[i].Enabled = false;
                continue;
            }
            var light = arena.Lights[i];
            var from = new Vector3(light.X, -light.Y, 120);
            var direction = new Vector3(0, 40, -200) - from;
            if (direction.LengthSquared() < 1)
                direction = -Vector3.UnitY;
            direction.Normalize();
            slots[i].Enabled = true;
            slots[i].Direction = direction;
            slots[i].DiffuseColor = new Vector3(light.R, light.G, light.B) / 255f * ArenaDefinition.Brightness(light, tick, i) * 1.3f;
            slots[i].SpecularColor = Vector3.Zero;
        }
    }

    // ---- turning shapes into triangles -------------------------------------------------------------

    private Built Build(ArenaScene scene)
    {
        var built = new Built();
        var still = new Dictionary<string, List<VertexPositionNormalTexture>>();
        foreach (var shape in scene.Shapes)
        {
            var material = scene.Materials[shape.Material];
            var list = new List<VertexPositionNormalTexture>();
            Shape(list, shape, material.Tile);
            if (shape.Moves)
            {
                built.Meshes.Add(MeshOf(material, list, shape));
                continue;
            }
            if (!still.TryGetValue(material.Name, out var all))
                still[material.Name] = all = new List<VertexPositionNormalTexture>();
            all.AddRange(list);
        }
        foreach (var (name, list) in still)
            if (list.Count > 0)
                built.Meshes.Add(MeshOf(scene.Materials[name], list, null));
        return built;
    }

    private static void Shape(List<VertexPositionNormalTexture> v, SceneShape shape, float tile)
    {
        switch (shape.Kind)
        {
            case SceneShapeKind.Box: Box(v, shape, tile); break;
            case SceneShapeKind.Cylinder: Cylinder(v, shape, tile); break;
            case SceneShapeKind.Plane: Plane(v, shape, tile); break;
            case SceneShapeKind.Diamond: Diamond(v, shape); break;
        }
    }

    private Mesh MeshOf(SceneMaterial material, List<VertexPositionNormalTexture> list, SceneShape? shape)
    {
        var vertices = list.ToArray();
        bool scrolls = material.Scroll.U != 0 || material.Scroll.V != 0;
        VertexBuffer buffer = scrolls
            ? new DynamicVertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly)
            : new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
        buffer.SetData(vertices);
        return new Mesh { Material = material, Buffer = buffer, Vertices = vertices, Shape = shape };
    }

    // two triangles; uv = how the texture lies across it
    private static void Quad(List<VertexPositionNormalTexture> v, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        v.Add(new(a, normal, ua));
        v.Add(new(b, normal, ub));
        v.Add(new(c, normal, uc));
        v.Add(new(a, normal, ua));
        v.Add(new(c, normal, uc));
        v.Add(new(d, normal, ud));
    }

    private static void Box(List<VertexPositionNormalTexture> v, SceneShape s, float tile)
    {
        float hx = s.SizeX / 2, hz = s.SizeZ / 2, y0 = s.Y, y1 = s.Y + s.SizeY;
        var turn = Matrix.CreateRotationY(MathHelper.ToRadians(s.Rotation));
        var at = new Vector3(s.X, 0, s.Z);
        Vector3 P(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), turn) + at;
        Vector3 N(float x, float y, float z) => Vector3.TransformNormal(new Vector3(x, y, z), turn);
        // texture laid on in the box's own space, offset by where it is so neighbouring boxes don't match exactly
        Vector2 T(float u, float w) => new((u + s.X) / tile, -w / tile);

        Quad(v, P(-hx, y0, hz), P(hx, y0, hz), P(hx, y1, hz), P(-hx, y1, hz), N(0, 0, 1), T(-hx, y0), T(hx, y0), T(hx, y1), T(-hx, y1));
        Quad(v, P(hx, y0, -hz), P(-hx, y0, -hz), P(-hx, y1, -hz), P(hx, y1, -hz), N(0, 0, -1), T(hx, y0), T(-hx, y0), T(-hx, y1), T(hx, y1));
        Quad(v, P(hx, y0, hz), P(hx, y0, -hz), P(hx, y1, -hz), P(hx, y1, hz), N(1, 0, 0), T(hz, y0), T(-hz, y0), T(-hz, y1), T(hz, y1));
        Quad(v, P(-hx, y0, -hz), P(-hx, y0, hz), P(-hx, y1, hz), P(-hx, y1, -hz), N(-1, 0, 0), T(-hz, y0), T(hz, y0), T(hz, y1), T(-hz, y1));
        Quad(v, P(-hx, y1, hz), P(hx, y1, hz), P(hx, y1, -hz), P(-hx, y1, -hz), N(0, 1, 0), T(-hx, hz), T(hx, hz), T(hx, -hz), T(-hx, -hz));
        Quad(v, P(-hx, y0, -hz), P(hx, y0, -hz), P(hx, y0, hz), P(-hx, y0, hz), N(0, -1, 0), T(-hx, -hz), T(hx, -hz), T(hx, hz), T(-hx, hz));
    }

    private static void Plane(List<VertexPositionNormalTexture> v, SceneShape s, float tile)
    {
        float hx = s.SizeX / 2, hz = s.SizeZ / 2;
        var turn = Matrix.CreateRotationY(MathHelper.ToRadians(s.Rotation));
        var at = new Vector3(s.X, s.Y, s.Z);
        Vector3 P(float x, float z) => Vector3.Transform(new Vector3(x, 0, z), turn) + at;
        Vector2 T(float x, float z) => new((x + s.X) / tile, (z + s.Z) / tile);
        Quad(v, P(-hx, hz), P(hx, hz), P(hx, -hz), P(-hx, -hz), Vector3.Up, T(-hx, hz), T(hx, hz), T(hx, -hz), T(-hx, -hz));
    }

    private static void Cylinder(List<VertexPositionNormalTexture> v, SceneShape s, float tile)
    {
        int sides = Math.Max(3, s.Sides);
        float r = s.SizeX, length = s.SizeY;
        float around = 2 * MathF.PI * r;

        // built standing up (y from 0 to length) round the origin, then laid along its axis
        Matrix place = s.Axis switch
        {
            'x' => Matrix.CreateTranslation(0, -length / 2, 0) * Matrix.CreateRotationZ(-MathHelper.PiOver2) * Matrix.CreateTranslation(s.X, s.Y, s.Z),
            'z' => Matrix.CreateTranslation(0, -length / 2, 0) * Matrix.CreateRotationX(MathHelper.PiOver2) * Matrix.CreateTranslation(s.X, s.Y, s.Z),
            _ => Matrix.CreateTranslation(s.X, s.Y, s.Z)
        };
        Vector3 P(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), place);
        Vector3 N(float x, float y, float z) => Vector3.Normalize(Vector3.TransformNormal(new Vector3(x, y, z), place));

        for (int i = 0; i < sides; i++)
        {
            float a0 = i * MathF.Tau / sides, a1 = (i + 1) * MathF.Tau / sides;
            float x0 = MathF.Cos(a0) * r, z0 = MathF.Sin(a0) * r, x1 = MathF.Cos(a1) * r, z1 = MathF.Sin(a1) * r;
            float u0 = i / (float)sides * around / tile, u1 = (i + 1) / (float)sides * around / tile;
            var mid = N(MathF.Cos((a0 + a1) / 2), 0, MathF.Sin((a0 + a1) / 2));
            Quad(v, P(x0, 0, z0), P(x1, 0, z1), P(x1, length, z1), P(x0, length, z0), mid,
                new(u0, 0), new(u1, 0), new(u1, -length / tile), new(u0, -length / tile));

            // the two ends
            var top = N(0, 1, 0);
            v.Add(new(P(0, length, 0), top, new(0.5f, 0.5f)));
            v.Add(new(P(x0, length, z0), top, new(0.5f + x0 / tile, 0.5f + z0 / tile)));
            v.Add(new(P(x1, length, z1), top, new(0.5f + x1 / tile, 0.5f + z1 / tile)));
            var bottom = N(0, -1, 0);
            v.Add(new(P(0, 0, 0), bottom, new(0.5f, 0.5f)));
            v.Add(new(P(x1, 0, z1), bottom, new(0.5f + x1 / tile, 0.5f + z1 / tile)));
            v.Add(new(P(x0, 0, z0), bottom, new(0.5f + x0 / tile, 0.5f + z0 / tile)));
        }
    }

    // an eight-sided gem round its middle
    private static void Diamond(List<VertexPositionNormalTexture> v, SceneShape s)
    {
        float r = s.SizeX, h = s.SizeY;
        var at = new Vector3(s.X, s.Y, s.Z);
        var top = at + new Vector3(0, h, 0);
        var bottom = at + new Vector3(0, -h, 0);
        var ring = Enumerable.Range(0, 4).Select(i =>
        {
            float a = MathHelper.ToRadians(s.Rotation) + i * MathF.PI / 2;
            return at + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r);
        }).ToArray();

        for (int i = 0; i < 4; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % 4];
            foreach (var tip in new[] { top, bottom })
            {
                var normal = Vector3.Normalize(Vector3.Cross(b - a, tip - a));
                if (Vector3.Dot(normal, (a + b + tip) / 3 - at) < 0)
                    normal = -normal;
                v.Add(new(a, normal, new(0, 1)));
                v.Add(new(b, normal, new(1, 1)));
                v.Add(new(tip, normal, new(0.5f, 0)));
            }
        }
    }

    public void Dispose()
    {
        foreach (var built in _built.Values)
            foreach (var mesh in built.Meshes)
                mesh.Buffer.Dispose();
        _effect.Dispose();
    }
}
