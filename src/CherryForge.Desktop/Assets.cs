using CherryForge.Core.Characters;
using CherryForge.Core.Sff;
using CherryForge.Core.Stages;
using CherryForge.Desktop.Audio;
using CherryForge.Desktop.Graphics;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop;

public sealed record Arena(StageDefinition Stage, SffFile Sprites);

// Everything loaded once at start-up and shared between screens.
public sealed class Assets : IDisposable
{
    public required ContentLibrary Content { get; init; }
    public required Primitives Primitives { get; init; }
    public required SpriteTextureCache Sprites { get; init; }
    public required BitmapFont SmallFont { get; init; }
    public required BitmapFont BigFont { get; init; }
    public required SoundBank Sounds { get; init; }
    public required WorldView World { get; init; }
    public required StageRenderer StageRenderer { get; init; }
    public required FighterRenderer FighterRenderer { get; init; }
    public required IReadOnlyList<Character> Characters { get; init; }
    public required IReadOnlyList<Arena> Arenas { get; init; }

    public static Assets Load(GraphicsDevice device)
    {
        var content = ContentLibrary.Find();
        var cache = new SpriteTextureCache(device);

        var characters = content.CharacterPaths().Select(Character.Load).ToList();
        if (characters.Count == 0)
            throw new InvalidDataException($"No characters found in {content.Root}/chars.");

        var arenas = content.StagePaths()
            .Select(StageDefinition.Load)
            .Where(stage => File.Exists(stage.SpriteFile))
            .Select(stage => new Arena(stage, SffFile.Load(stage.SpriteFile)))
            .ToList();
        if (arenas.Count == 0)
            throw new InvalidDataException($"No stages found in {content.Root}/stages.");

        var world = new WorldView(device);

        return new Assets
        {
            Content = content,
            Primitives = new Primitives(device),
            Sprites = cache,
            SmallFont = BitmapFont.Load(device, content.FontPath("inter-bold-20")),
            BigFont = BitmapFont.Load(device, content.FontPath("inter-display-bold-64")),
            Sounds = SoundBank.Load(content.SoundFolder),
            World = world,
            StageRenderer = new StageRenderer(cache),
            FighterRenderer = new FighterRenderer(cache, world),
            Characters = characters,
            Arenas = arenas
        };
    }

    public void Dispose()
    {
        Primitives.Dispose();
        Sprites.Dispose();
        SmallFont.Dispose();
        BigFont.Dispose();
        Sounds.Dispose();
        World.Dispose();
    }
}
