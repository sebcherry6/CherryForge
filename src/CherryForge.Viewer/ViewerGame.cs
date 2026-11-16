using CherryForge.Branding;
using CherryForge.Core.Sff;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Viewer;

// CherryForge sprite viewer - quick browser to check the SFF loader works.
// Left/Right to flip through sprites, Esc to quit.
public sealed class ViewerGame : Game
{
    private const float Scale = 2f;

    private readonly GraphicsDeviceManager _graphics;
    private readonly string _sffPath;

    private SpriteBatch _spriteBatch = null!;
    private Texture2D _pixel = null!;
    private SffFile _sff = null!;
    private Texture2D? _spriteTexture;
    private int _index;
    private KeyboardState _previousKeys;

    public ViewerGame(string sffPath)
    {
        _sffPath = sffPath;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 640,
            PreferredBackBufferHeight = 480
        };
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);

        // 1x1 white texture for drawing lines, outlines and the axis marker
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });

        _sff = SffFile.Load(_sffPath);
        ShowSprite(0);
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();

        if (keys.IsKeyDown(Keys.Escape))
            Exit();
        if (WasPressed(keys, Keys.Right))
            ShowSprite(_index + 1);
        if (WasPressed(keys, Keys.Left))
            ShowSprite(_index - 1);

        _previousKeys = keys;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(BrandColours.Background);

        var viewport = GraphicsDevice.Viewport;
        var ground = new Vector2(viewport.Width / 2f, viewport.Height * 0.8f);

        // point sampling keeps the pixel art sharp when scaled up
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        // thin accent bar along the top, same as the other WebCherry apps
        _spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, 3), BrandColours.PrimaryAccent);

        // faint ground line
        _spriteBatch.Draw(_pixel, new Rectangle(0, (int)ground.Y, viewport.Width, 1), BrandColours.Text * 0.2f);

        if (_spriteTexture != null)
        {
            // using the axis as the origin puts the sprite's anchor point exactly on the ground spot,
            // which is how MUGEN lines characters up
            var sprite = _sff.Sprites[_index];
            var origin = new Vector2(sprite.AxisX, sprite.AxisY);
            _spriteBatch.Draw(_spriteTexture, ground, null, Color.White, 0f, origin, Scale, SpriteEffects.None, 0f);

            // outline the sprite's full image area - handy for spotting bad axis values
            var bounds = new Rectangle(
                (int)(ground.X - sprite.AxisX * Scale),
                (int)(ground.Y - sprite.AxisY * Scale),
                (int)(sprite.Width * Scale),
                (int)(sprite.Height * Scale));
            DrawOutline(bounds, BrandColours.SecondaryAccent * 0.4f);
        }

        // cherry dot = where the axis should land
        _spriteBatch.Draw(_pixel, new Rectangle((int)ground.X - 2, (int)ground.Y - 2, 5, 5), BrandColours.PrimaryAccent);

        _spriteBatch.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _spriteTexture?.Dispose();
        _pixel.Dispose();
        base.UnloadContent();
    }

    private void DrawOutline(Rectangle area, Color colour)
    {
        _spriteBatch.Draw(_pixel, new Rectangle(area.Left, area.Top, area.Width, 1), colour);
        _spriteBatch.Draw(_pixel, new Rectangle(area.Left, area.Bottom - 1, area.Width, 1), colour);
        _spriteBatch.Draw(_pixel, new Rectangle(area.Left, area.Top, 1, area.Height), colour);
        _spriteBatch.Draw(_pixel, new Rectangle(area.Right - 1, area.Top, 1, area.Height), colour);
    }

    private bool WasPressed(KeyboardState keys, Keys key) =>
        keys.IsKeyDown(key) && _previousKeys.IsKeyUp(key);

    private void ShowSprite(int index)
    {
        int count = _sff.Sprites.Count;
        _index = (index % count + count) % count; // wraps round in both directions

        var sprite = _sff.Sprites[_index];
        _spriteTexture?.Dispose();
        _spriteTexture = SpriteTextureFactory.Create(GraphicsDevice, _sff, sprite);

        Window.Title = $"CherryForge \u2039\u25CF\u203A  Sprite {sprite.Group},{sprite.Number}  |  {_index + 1}/{count}  |  {sprite.Width}x{sprite.Height}  |  {sprite.Format}";
    }
}
