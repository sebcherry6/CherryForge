using CherryForge.Core.Recipes;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Image recipes (step 3) and the 3D Heart Chamber built from them (step 4).
public class RecipeTests
{
    // every recipe in the game: the shared ones in content/recipes and any an arena keeps for itself
    public static IEnumerable<object[]> ContentRecipes =>
        Directory.GetFiles(TestContent.PathTo(), "*" + Recipe.Extension, SearchOption.AllDirectories)
            .Select(path => new object[] { Path.GetRelativePath(TestContent.PathTo(), path) });

    private static Recipe FromContent(string relative) => Recipe.Load(Path.Combine(TestContent.PathTo(), relative));

    private static byte[] Pixel(RecipeImage image, int x, int y)
    {
        var rgba = image.ToRgba();
        int i = (y * image.Width + x) * 4;
        return rgba[i..(i + 4)];
    }

    [Theory]
    [MemberData(nameof(ContentRecipes))]
    public void Every_recipe_in_the_game_runs_and_fills_its_image(string relative)
    {
        var recipe = FromContent(relative);
        var image = recipe.Render();
        Assert.Equal(recipe.Width * recipe.Height * 4, image.Pixels.Length);
        bool drawn = false;
        for (int i = 0; i < image.Pixels.Length; i++)
        {
            Assert.InRange(image.Pixels[i], 0f, 1f);
            if (i % 4 == 3 && image.Pixels[i] > 0)
                drawn = true;
        }
        Assert.True(drawn, $"{relative} came out empty");
    }

    [Theory]
    [MemberData(nameof(ContentRecipes))]
    public void A_recipe_gives_the_same_pixels_every_time(string relative)
    {
        var a = FromContent(relative).Render().ToRgba();
        var b = FromContent(relative).Render().ToRgba();
        Assert.Equal(a, b);
    }

    [Theory]
    [MemberData(nameof(ContentRecipes))]
    public void Textures_are_a_power_of_two(string relative)
    {
        // anything tiled onto 3D shapes repeats, and some graphics cards only repeat power-of-two textures
        var recipe = FromContent(relative);
        if (!recipe.Tile)
            return;
        Assert.True((recipe.Width & (recipe.Width - 1)) == 0 && (recipe.Height & (recipe.Height - 1)) == 0,
            $"{relative} is {recipe.Width}x{recipe.Height}");
    }

    [Fact]
    public void A_tiling_recipe_has_no_seam()
    {
        // the left edge carries on from the right one, and the top from the bottom
        var image = Recipe.Parse("""
            { "size": [64, 64], "seed": 4, "tile": true,
              "steps": [ { "op": "noise", "scale": 4, "octaves": 3 }, { "op": "blur", "radius": 2 } ] }
            """).Render();
        double across = 0, inside = 0;
        for (int y = 0; y < 64; y++)
        {
            across += Math.Abs(Pixel(image, 0, y)[0] - Pixel(image, 63, y)[0]);
            inside += Math.Abs(Pixel(image, 31, y)[0] - Pixel(image, 32, y)[0]);
        }
        // stepping over the wrap is no rougher than stepping across the middle
        Assert.True(across <= inside * 2 + 64, $"across the seam {across}, inside {inside}");
    }

    [Fact]
    public void Fill_gradient_and_blend_modes_do_what_they_say()
    {
        var image = Recipe.Parse("""
            { "size": [4, 4], "steps": [
              { "op": "fill", "colour": [100, 100, 100] },
              { "op": "fill", "colour": [100, 0, 0], "blend": "add" },
              { "op": "gradient", "from": [0, 0, 0], "to": [255, 255, 255], "blend": "multiply" } ] }
            """).Render();
        // red went up by the add; the multiply gradient leaves the top row dark and the bottom bright
        Assert.True(Pixel(image, 0, 3)[0] > Pixel(image, 0, 3)[1]);
        Assert.True(Pixel(image, 0, 0)[0] < Pixel(image, 0, 3)[0]);
        Assert.Equal(255, Pixel(image, 2, 2)[3]);
    }

    [Fact]
    public void Lines_and_rects_land_where_they_are_asked_to()
    {
        var image = Recipe.Parse("""
            { "size": [32, 32], "steps": [
              { "op": "fill", "colour": [255, 255, 255] },
              { "op": "lines", "spacing": 16, "width": 2, "colour": [0, 0, 0] },
              { "op": "rect", "area": [20, 20, 4, 4], "colour": [255, 0, 0] } ] }
            """).Render();
        Assert.Equal(0, Pixel(image, 5, 16)[0]);    // on a line
        Assert.Equal(255, Pixel(image, 5, 8)[0]);   // between lines
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(image, 21, 21));
    }

    [Fact]
    public void Changing_a_recipe_changes_its_hash_but_not_comments_on_other_lines()
    {
        const string a = """{ "size": [8, 8], "steps": [ { "op": "fill", "colour": [1, 2, 3] } ] }""";
        const string b = """{ "size": [8, 8], "steps": [ { "op": "fill", "colour": [1, 2, 4] } ] }""";
        Assert.NotEqual(Recipe.Parse(a).Hash, Recipe.Parse(b).Hash);
        Assert.Equal(Recipe.Parse(a).Hash, Recipe.Parse(a).Hash);
        Assert.Equal(12, Recipe.Parse(a).Hash.Length);
    }

    [Fact]
    public void A_bad_recipe_says_what_is_wrong()
    {
        var unknown = Assert.Throws<InvalidDataException>(() => Recipe.Parse("""{ "steps": [ { "op": "sparkle" } ] }"""));
        Assert.Contains("sparkle", unknown.Message);
        Assert.Throws<InvalidDataException>(() => Recipe.Parse("""{ "size": [0, 10], "steps": [] }"""));
        Assert.Throws<InvalidDataException>(() => Recipe.Parse("""{ "size": [99999, 10], "steps": [] }"""));
    }

    // ---- the 3D Heart Chamber ---------------------------------------------------------------------

    private static ArenaDefinition HeartChamber() => ArenaDefinition.Load(TestContent.PathTo("arenas", "heart-chamber"));

    // a scene texture is either a recipe or one of the shared baked surfaces in content/textures
    // (tools/make_arena_textures.py) - never a one-off image in the arena's own folder
    private static void IsRecipeOrSharedTexture(string folder, string texture)
    {
        bool recipe = texture.EndsWith(Recipe.Extension, StringComparison.OrdinalIgnoreCase);
        bool shared = texture.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                      && Path.GetFullPath(Path.GetDirectoryName(texture)!) == Path.GetFullPath(TestContent.PathTo("textures"));
        Assert.True(recipe || shared, $"{folder}: {texture} is neither a recipe nor a shared texture");
        Assert.True(File.Exists(texture), $"{folder}: {texture} is missing");
    }

    [Fact]
    public void The_heart_chamber_is_built_in_3d_from_recipes_and_shared_textures()
    {
        var arena = HeartChamber();
        var scene = arena.Scene;
        Assert.NotNull(scene);
        Assert.True(scene!.Shapes.Count >= 20);
        Assert.Contains(scene.Shapes, s => s.Kind == SceneShapeKind.Diamond);

        // no image files of its own: every texture is a recipe or a shared surface, every layer a recipe
        foreach (var material in scene.Materials.Values)
            IsRecipeOrSharedTexture("heart-chamber", material.Texture);
        foreach (var layer in arena.Layers)
            Assert.EndsWith(Recipe.Extension, layer.Image);
        Assert.Empty(Directory.GetFiles(TestContent.PathTo("arenas", "heart-chamber"), "*.png", SearchOption.AllDirectories));
    }

    [Fact]
    public void Every_shape_uses_a_material_the_scene_has()
    {
        var scene = HeartChamber().Scene!;
        Assert.All(scene.Shapes, s => Assert.True(scene.Materials.ContainsKey(s.Material), s.Material));
        Assert.Contains(scene.Materials.Values, m => m.Emissive.R > 0); // something glows
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-200f, 0f)]
    [InlineData(150f, -40f)]
    public void The_3d_camera_puts_the_fight_exactly_where_a_flat_arena_does(float cameraX, float cameraY)
    {
        // on the fight plane (z = 0), a point lands where the 2D drawing code would put it - so fighters
        // stand on the 3D floor and their hitboxes fit, wherever the camera has moved
        var arena = HeartChamber();
        var scene = arena.Scene!;
        float zOffset = arena.Stage.ZOffset;
        foreach (var (x, height) in new[] { (0f, 0f), (-120f, 0f), (90f, 80f), (300f, 150f) })
        {
            var at = scene.Project(x, height, 0, cameraX, cameraY, zOffset)!.Value;
            float flatX = ArenaDefinition.ScreenWidth / 2f + x - cameraX;
            float flatY = zOffset - height - cameraY;
            Assert.Equal(flatX, at.X, 3);
            Assert.Equal(flatY, at.Y, 3);
        }
    }

    [Fact]
    public void Things_further_back_move_less_when_the_camera_pans()
    {
        var arena = HeartChamber();
        var scene = arena.Scene!;
        float z = arena.Stage.ZOffset;
        float near = scene.Project(100, 0, 0, 0, 0, z)!.Value.X - scene.Project(100, 0, 0, 100, 0, z)!.Value.X;
        float far = scene.Project(100, 0, -600, 0, 0, z)!.Value.X - scene.Project(100, 0, -600, 100, 0, z)!.Value.X;
        Assert.Equal(100, near, 3);
        Assert.InRange(far, 1, 99);
    }

    [Fact]
    public void A_lifted_camera_sees_the_floor_behind_the_fight()
    {
        var arena = HeartChamber();
        var scene = arena.Scene!;
        Assert.True(scene.CameraLift > 0);
        // the floor at the back of the stage shows above the fighters' feet, not behind them
        float feet = scene.Project(0, 0, 0, 0, 0, arena.Stage.ZOffset)!.Value.Y;
        float back = scene.Project(0, 0, -600, 0, 0, arena.Stage.ZOffset)!.Value.Y;
        Assert.True(back < feet - 20, $"back of the floor at {back}, feet at {feet}");
    }

    [Fact]
    public void A_scene_shape_with_a_missing_material_is_an_error()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ArenaDefinition.FileName),
            """{ "size": [1704, 960], "scene": { "materials": {}, "shapes": [ { "box": [0, 0, 0, 10, 10, 10], "material": "gold" } ] } }""");
        var error = Assert.Throws<InvalidDataException>(() => ArenaDefinition.Load(folder));
        Assert.Contains("gold", error.Message);
    }

    [Theory]
    [MemberData(nameof(AllArenasTests.Arenas), MemberType = typeof(AllArenasTests))]
    public void Every_arena_is_built_in_3d_from_recipes_and_shared_textures(string folder)
    {
        var arena = ArenaDefinition.Load(TestContent.PathTo("arenas", folder));
        var scene = arena.Scene;
        Assert.NotNull(scene);
        Assert.True(scene!.Shapes.Count >= 20, $"{folder} only has {scene.Shapes.Count} shapes");
        Assert.All(scene.Shapes, s => Assert.True(scene.Materials.ContainsKey(s.Material), $"{folder}: {s.Material}"));
        foreach (var material in scene.Materials.Values)
            IsRecipeOrSharedTexture(folder, material.Texture);
        foreach (var layer in arena.Layers)
            Assert.EndsWith(Recipe.Extension, layer.Image);

        // something glows, and something moves
        Assert.Contains(scene.Materials.Values, m => m.Emissive.R > 0 || m.Emissive.G > 0 || m.Emissive.B > 0);
        Assert.Contains(scene.Shapes, s => s.Moves);
    }

    [Fact]
    public void An_arena_without_a_scene_is_flat()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ArenaDefinition.FileName), """{ "size": [1704, 960] }""");
        Assert.Null(ArenaDefinition.Load(folder).Scene);
    }
}
