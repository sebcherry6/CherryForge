using CherryForge.Core.Sff;

namespace CherryForge.Core.Characters;

// Where a character's pictures come from. Animation frames point at a sprite by (group, number),
// and this turns that into something the game can draw - either a sprite inside a MUGEN SFF file,
// or a PNG on disk for CherryForge's own fighters. The fight simulation never needs these.
public interface ICharacterSprites
{
    CharacterSprite? Find(int group, int number);
}

// The axis is the sprite's anchor point (usually between the feet), measured from its top-left.
public abstract record CharacterSprite(int AxisX, int AxisY);

// a hand-drawn frame saved as its own PNG
public sealed record ImageSprite(string FilePath, int AxisX, int AxisY) : CharacterSprite(AxisX, AxisY);

// a sprite inside a MUGEN SFF file, drawn with one of the character's palettes
public sealed record SffCharacterSprite(SffSpriteSet Owner, SffSprite Sprite) : CharacterSprite(Sprite.AxisX, Sprite.AxisY)
{
    public SffPalette PaletteFor(int paletteNumber) => Owner.PaletteFor(Sprite, paletteNumber);
}

// PNG frames for a CherryForge fighter, numbered in the order fighter.json lists them (group 0)
public sealed class ImageSpriteSet : ICharacterSprites
{
    private readonly IReadOnlyList<ImageSprite> _sprites;

    public ImageSpriteSet(IReadOnlyList<ImageSprite> sprites) => _sprites = sprites;

    public CharacterSprite? Find(int group, int number) =>
        group == 0 && number >= 0 && number < _sprites.Count ? _sprites[number] : null;
}

// a MUGEN character's SFF file
public sealed class SffSpriteSet : ICharacterSprites
{
    private readonly int _sharedPaletteIndex;

    public SffFile File { get; }

    public SffSpriteSet(SffFile file)
    {
        File = file;
        _sharedPaletteIndex = file.PaletteIndexOf(1, 1);
    }

    public CharacterSprite? Find(int group, int number) =>
        File.Find(group, number) is SffSprite sprite ? new SffCharacterSprite(this, sprite) : null;

    // Character sprites are drawn with the palette the player picked (1,1 / 1,2 ...), so P2 can be
    // a different colour. Sprites with their own palette (portraits etc) keep theirs.
    public SffPalette PaletteFor(SffSprite sprite, int paletteNumber)
    {
        if (sprite.PaletteIndex == _sharedPaletteIndex && File.FindPalette(1, paletteNumber) is SffPalette chosen)
            return chosen;
        return File.GetPalette(sprite);
    }
}
