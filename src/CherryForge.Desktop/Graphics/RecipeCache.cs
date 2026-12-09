using CherryForge.Core.Import;
using CherryForge.Core.Recipes;

namespace CherryForge.Desktop.Graphics;

// Turns .recipe.json files into PNGs the first time they're needed and keeps them in a cache folder
// (%LocalAppData%\CherryForge\cache on Windows). The file name carries the recipe's hash, so changing a
// recipe makes a fresh image and an unchanged one is just loaded.
public sealed class RecipeCache
{
    private readonly string _folder;

    public RecipeCache(string? folder = null)
    {
        _folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CherryForge", "cache", "recipes");
    }

    // a PNG path for this image: the path itself if it's already a picture, or the recipe's cached render
    // ("" if the recipe is broken - whatever uses it just doesn't draw)
    public string Resolve(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.EndsWith(Recipe.Extension, StringComparison.OrdinalIgnoreCase))
            return path;

        try
        {
            var recipe = Recipe.Load(path);
            var name = Path.GetFileName(path)[..^Recipe.Extension.Length];
            var cached = Path.Combine(_folder, $"{name}-{recipe.Hash}.png");
            if (!File.Exists(cached))
            {
                Directory.CreateDirectory(_folder);
                var image = recipe.Render();
                // written to a temporary name first, so a crash halfway never leaves half a PNG in the cache
                var temporary = cached + ".tmp";
                PngWriter.Write(temporary, image.Width, image.Height, image.ToRgba());
                File.Move(temporary, cached, overwrite: true);
            }
            return cached;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException
                                      or System.Text.Json.JsonException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return "";
        }
    }
}
