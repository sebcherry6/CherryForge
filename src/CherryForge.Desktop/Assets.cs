using CherryForge.Core.Characters;
using CherryForge.Core.Sff;
using CherryForge.Core.Stages;
using CherryForge.Core.Credits;
using CherryForge.Core.Story;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Audio;
using CherryForge.Desktop.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop;

// An arena is either one of ours (arena.json and hand-drawn layers) or a classic MUGEN stage (test content).
// Id is its folder (or .def) name, which is how the story refers to it.
public sealed record Arena(string Id, StageDefinition Stage, SffFile? Sprites = null, ArenaDefinition? Native = null);

// Everything loaded once at start-up and shared between screens.
public sealed class Assets : IDisposable
{
    public required ContentLibrary Content { get; init; }
    public required Primitives Primitives { get; init; }
    public required SpriteTextureCache Sprites { get; init; }
    // Barlow Condensed for everything small, Metal Mania for the big loud stuff, and Inter - the WebCherry
    // brand font - for the studio's own name
    public required BitmapFont SmallFont { get; init; }
    public required BitmapFont BigFont { get; init; }
    // the big font again in brushed chrome (ComicText swaps it in for titles)
    public required BitmapFont MetalFont { get; init; }
    public required BitmapFont BrandFont { get; init; }
    public required BitmapFont BrandSmallFont { get; init; }
    public required SoundBank Sounds { get; init; }
    public required MusicPlayer Music { get; init; }
    public required WorldView World { get; init; }
    public required StageRenderer StageRenderer { get; init; }
    public required FighterRenderer FighterRenderer { get; init; }
    public required ArenaRenderer ArenaRenderer { get; init; }
    public required SceneRenderer SceneRenderer { get; init; }
    // fighters drawn as 3D models in the arena (content/fighters/<id>/model), where they have one
    public required ModelRenderer Models { get; init; }
    public required ComicUi Comic { get; init; }
    // the 3D gunmetal panels of the HUD and menus
    public required MetalUi Metal { get; init; }
    public required FilmGrade Grade { get; init; }
    public required Bloom Bloom { get; init; }
    public required IReadOnlyList<Character> Characters { get; init; }

    // the character select grid: the launch roster in order (locked where a fighter isn't made yet), then the rest
    public required IReadOnlyList<RosterEntry> Roster { get; init; }

    // the Combat Lab's grid: the same, plus the story-only fighters on the end
    public required IReadOnlyList<RosterEntry> LabRoster { get; init; }
    public required FighterPortrait Portraits { get; init; }

    // The Protocol, if content/story/story.json is there
    public StoryDefinition? Story { get; init; }

    // The Survival Circuit, if content/survival/survival.json is there
    public SurvivalDefinition? Survival { get; init; }

    // the credits, if content/credits.json is there
    public CreditsDefinition? Credits { get; init; }

    public Character? FindCharacter(string id) =>
        Characters.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    // the arena with this id, or the first one if it's missing
    public int FindArena(string id) =>
        Math.Max(0, Arenas.ToList().FindIndex(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)));
    public required IReadOnlyList<Arena> Arenas { get; init; }

    public static Assets Load(GraphicsDevice device)
    {
        var content = ContentLibrary.Find();
        var cache = new SpriteTextureCache(device);

        var characters = content.CharacterPaths().Select(Character.Load).ToList();
        if (characters.Count == 0)
            throw new InvalidDataException($"No fighters found in {content.Root}/fighters.");

        // our arenas first, then the MUGEN stages. Those were made for a 320-wide screen, so they're
        // told the screen is 426 wide - their backgrounds centre on it, and the fighters can use all of it
        // recipes are run (or loaded from the cache) here, so the first launch takes a moment longer
        var recipes = new RecipeCache();
        var arenas = content.ArenaPaths()
            .Select(ArenaDefinition.Load)
            .Select(native => WithRecipes(native, recipes))
            .OrderBy(native => native.Order)
            .Select(native => new Arena(Path.GetFileName(Path.GetDirectoryName(native.Stage.DefPath)!), native.Stage, Native: native))
            .Concat(content.StagePaths()
                .Select(StageDefinition.Load)
                .Where(stage => File.Exists(stage.SpriteFile))
                .Select(stage => new Arena(Path.GetFileNameWithoutExtension(stage.DefPath), stage with { LocalWidth = WorldView.Width },
                    SffFile.Load(stage.SpriteFile))))
            .ToList();
        if (arenas.Count == 0)
            throw new InvalidDataException($"No arenas found in {content.Root}/arenas or {content.Root}/stages.");

        var world = new WorldView(device);
        var primitives = new Primitives(device);

        var assets = new Assets
        {
            Content = content,
            Primitives = primitives,
            Sprites = cache,
            SmallFont = BitmapFont.Load(device, content.FontPath("rajdhani-bold-24")),
            BigFont = BitmapFont.Load(device, content.FontPath("orbitron-black-64")),
            MetalFont = BitmapFont.Load(device, content.FontPath("orbitron-metal-64")),
            BrandFont = BitmapFont.Load(device, content.FontPath("inter-display-bold-64")),
            BrandSmallFont = BitmapFont.Load(device, content.FontPath("inter-bold-20")),
            // shared effects, plus any fighter's own in content/fighters/<id>/sounds
            Sounds = SoundBank.Load(content.SoundFolder,
                characters.Select(c => (c.Id, Path.Combine(content.FightersFolder, c.Id, "sounds")))),
            Music = new MusicPlayer(content.MusicFolder),
            World = world,
            StageRenderer = new StageRenderer(cache),
            FighterRenderer = new FighterRenderer(cache, world, new RigLibrary(device, content.RigsFolder, content.FightersFolder), new RigComposer(device)),
            ArenaRenderer = new ArenaRenderer(cache, primitives),
            SceneRenderer = new SceneRenderer(device, cache),
            Models = new ModelRenderer(device, content.FightersFolder),
            Comic = new ComicUi(device),
            Metal = new MetalUi(device),
            Grade = new FilmGrade(device),
            Bloom = new Bloom(device),
            Characters = characters,
            Roster = CherryForge.Core.Characters.Roster.Arrange(content.RosterFile, characters),
            LabRoster = CherryForge.Core.Characters.Roster.Arrange(content.RosterFile, characters, includeNpcs: true),
            Portraits = new FighterPortrait(cache),
            Story = File.Exists(content.StoryFile) ? StoryDefinition.Load(content.StoryFile) : null,
            Survival = File.Exists(content.SurvivalFile) ? SurvivalDefinition.Load(content.SurvivalFile) : null,
            Credits = File.Exists(content.CreditsFile) ? CreditsDefinition.Load(content.CreditsFile) : null,
            Arenas = arenas
        };
        // big titles come out in chrome
        ComicText.UseChrome(assets.BigFont, assets.MetalFont);
        return assets;
    }

    // layer 0 = behind the fighters, 1 = in front, whichever kind of arena it is
    public void DrawArena(SpriteBatch batch, Arena arena, int layer, float cameraX, float cameraY, long tick, Matrix transform)
    {
        // an arena built in 3D draws its scene first, behind its own flat layers
        if (layer == 0 && arena.Native?.Scene != null)
            SceneRenderer.Draw(arena.Native, cameraX, cameraY, tick);

        if (arena.Native != null)
            ArenaRenderer.Draw(batch, arena.Native, front: layer == 1, cameraX, cameraY, tick, transform);
        else if (arena.Sprites != null)
            StageRenderer.DrawLayer(batch, arena.Stage, arena.Sprites, layer, cameraX, cameraY, tick, transform);
    }

    public void Dispose()
    {
        Primitives.Dispose();
        Sprites.Dispose();
        SmallFont.Dispose();
        BigFont.Dispose();
        MetalFont.Dispose();
        BrandFont.Dispose();
        BrandSmallFont.Dispose();
        Sounds.Dispose();
        Music.Dispose();
        World.Dispose();
        SceneRenderer.Dispose();
        Models.Dispose();
        Grade.Dispose();
        Bloom.Dispose();
        Comic.Dispose();
        Metal.Dispose();
    }

    // an arena's .recipe.json layers and scene textures, swapped for their cached PNGs
    private static ArenaDefinition WithRecipes(ArenaDefinition arena, RecipeCache recipes)
    {
        var layers = arena.Layers.Select(layer => layer with { Image = recipes.Resolve(layer.Image) }).ToList();
        var scene = arena.Scene;
        if (scene != null)
        {
            var materials = scene.Materials.ToDictionary(m => m.Key, m => m.Value with { Texture = recipes.Resolve(m.Value.Texture) },
                StringComparer.OrdinalIgnoreCase);
            scene = scene with { Materials = materials };
        }
        return arena with { Layers = layers, Scene = scene };
    }
}
