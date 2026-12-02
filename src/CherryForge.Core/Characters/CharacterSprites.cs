namespace CherryForge.Core.Characters;

// Where a character's pictures come from. Animation frames point at a sprite by (group, number),
// and this turns that into something the game can draw - a hand-drawn PNG on disk.
// The fight simulation never needs these.
public interface ICharacterSprites
{
    CharacterSprite? Find(int group, int number);
}

// The axis is the sprite's anchor point (usually between the feet), measured from its top-left.
public abstract record CharacterSprite(int AxisX, int AxisY);

// a hand-drawn frame saved as its own PNG
public sealed record ImageSprite(string FilePath, int AxisX, int AxisY) : CharacterSprite(AxisX, AxisY);

// PNG frames for a CherryForge fighter, numbered in the order fighter.json lists them (group 0)
public sealed class ImageSpriteSet : ICharacterSprites
{
    private readonly IReadOnlyList<ImageSprite> _sprites;

    public ImageSpriteSet(IReadOnlyList<ImageSprite> sprites) => _sprites = sprites;

    public CharacterSprite? Find(int group, int number) =>
        group == 0 && number >= 0 && number < _sprites.Count ? _sprites[number] : null;
}
