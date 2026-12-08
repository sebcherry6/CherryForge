using CherryForge.Core.Characters;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The Survival Circuit between fights: the ladder climbing up the middle (stage 1 at the bottom, Crucible
// at the top), your fighter on the left under what the last win was worth, and who's next on the right.
public sealed class LadderScreen : IScreen
{
    private const float RowHeight = 54;
    private const float LadderX = 430;
    private const float LadderWidth = 420;

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly SurvivalRun _run;
    private readonly Character _player;
    private readonly IReadOnlyList<ScoreLine>? _lastFight;
    private readonly Action _fight;
    private readonly Action _quit;
    private long _tick;

    public LadderScreen(CherryForgeGame game, SurvivalRun run, Character player, IReadOnlyList<ScoreLine>? lastFight,
        Action fight, Action quit)
    {
        _game = game;
        _assets = game.Assets;
        _run = run;
        _player = player;
        _lastFight = lastFight;
        _fight = fight;
        _quit = quit;
    }

    public void Update(InputState input)
    {
        _tick++;
        if (_tick < 20)
            return;

        var p1 = MenuInput.ForPlayer(input, 1);
        if (input.Confirm || p1.Confirm)
        {
            _assets.Sounds.Play("hit_heavy", 0.7f);
            _fight();
        }
        else if (input.Back || p1.Back)
        {
            _quit();
        }
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var primitives = _assets.Primitives;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        int width = CherryForgeGame.CanvasWidth, height = CherryForgeGame.CanvasHeight;

        Begin(batch, SamplerState.LinearClamp);
        primitives.Rect(batch, 0, 0, width, height, ForgeColours.Obsidian);
        // the Heart's glow at the top of the ladder, getting stronger as you climb
        float climb = _run.StageIndex / (float)Math.Max(1, _run.Ladder.Count);
        for (int i = 0; i < 14; i++)
            primitives.Rect(batch, 0, i * 18, width, 18, ForgeColours.Molten * ((0.05f + climb * 0.1f) * (1 - i / 14f)));
        primitives.Rect(batch, 0, 0, width, 4, ForgeColours.Molten);

        big.DrawCentred(batch, "SURVIVAL CIRCUIT", new Vector2(width / 2f, 50), ForgeColours.Steel, 0.5f);
        small.DrawCentred(batch, $"SCORE  {_run.Score:N0}", new Vector2(width / 2f, 92), ForgeColours.Ember, 0.85f);
        if (_run.Continues > 0)
            small.DrawCentred(batch, $"continues  {_run.Continues}", new Vector2(width / 2f, 114), ForgeColours.Steel * 0.4f, 0.6f);

        DrawLadder(batch);
        DrawLastFight(batch);

        small.DrawCentred(batch, "Enter  fight        Esc  give up and keep your score",
            new Vector2(width / 2f, height - 30), ForgeColours.Steel * 0.45f, 0.72f);
        batch.End();

        // the two fighters, big, facing each other across the ladder
        DrawFighter(batch, _player, 1, new Vector2(200, height - 60), faceLeft: false);
        if (!_run.IsFinished && _assets.FindCharacter(_run.Current.Opponent) is { } next)
            DrawFighter(batch, next, _run.Current.Palette, new Vector2(width - 200, height - 60), faceLeft: true);

        Begin(batch, SamplerState.LinearClamp);
        small.DrawCentred(batch, _player.Profile.ForgeName, new Vector2(200, height - 52), ForgeColours.Molten, 0.8f);
        if (!_run.IsFinished)
        {
            var stage = _run.Current;
            var label = stage.Kind switch
            {
                SurvivalStageKind.Rival => "YOUR RIVAL",
                SurvivalStageKind.Shadow => "YOUR SHADOW",
                SurvivalStageKind.Boss => "THE BOSS",
                _ => "NEXT"
            };
            small.DrawCentred(batch, label, new Vector2(width - 200, 150), ForgeColours.Ember, 0.75f);
            small.DrawCentred(batch, Name(stage), new Vector2(width - 200, height - 52), ForgeColours.Steel, 0.8f);
        }
        batch.End();
    }

    private void DrawLadder(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        var small = _assets.SmallFont;
        float bottom = CherryForgeGame.CanvasHeight - 90;

        for (int i = 0; i < _run.Ladder.Count; i++)
        {
            var stage = _run.Ladder[i];
            float y = bottom - (i + 1) * RowHeight;
            bool done = i < _run.StageIndex;
            bool current = i == _run.StageIndex;
            bool boss = stage.Kind == SurvivalStageKind.Boss;

            var fill = current ? ForgeColours.Molten * (0.22f + 0.08f * MathF.Sin(_tick * 0.12f))
                : boss ? ForgeColours.Molten * 0.1f
                : new Color(34, 31, 32) * (done ? 0.5f : 1f);
            primitives.Rect(batch, LadderX, y, LadderWidth, RowHeight - 8, fill);
            if (current)
                primitives.Rect(batch, LadderX, y, 5, RowHeight - 8, ForgeColours.Molten);

            var text = done ? ForgeColours.Steel * 0.35f : current ? ForgeColours.Steel : ForgeColours.Steel * 0.7f;
            small.Draw(batch, boss ? "FINAL" : $"{stage.Number}", new Vector2(LadderX + 18, y + 12), text, 0.8f);
            small.Draw(batch, Name(stage), new Vector2(LadderX + 90, y + 12), text, 0.8f);

            var tag = done ? "BEATEN" : stage.Kind switch
            {
                SurvivalStageKind.Rival => "RIVAL",
                SurvivalStageKind.Shadow => "SHADOW",
                SurvivalStageKind.Boss => "BOSS",
                _ => ""
            };
            if (tag.Length > 0)
                small.DrawRightAligned(batch, tag, new Vector2(LadderX + LadderWidth - 16, y + 14),
                    done ? ForgeColours.Steel * 0.35f : ForgeColours.Ember, 0.65f);
        }
    }

    // what the fight you just won was worth
    private void DrawLastFight(SpriteBatch batch)
    {
        if (_lastFight == null)
            return;

        var small = _assets.SmallFont;
        // top left, above your fighter
        float x = 50;
        float y = 150;
        small.Draw(batch, "LAST FIGHT", new Vector2(x, y), ForgeColours.Ember, 0.7f);
        y += 30;
        foreach (var line in _lastFight)
        {
            small.Draw(batch, line.Label, new Vector2(x, y), ForgeColours.Steel * 0.7f, 0.62f);
            small.DrawRightAligned(batch, $"{line.Points:N0}", new Vector2(x + 300, y), ForgeColours.Steel, 0.62f);
            y += 22;
        }
    }

    private string Name(SurvivalStage stage) =>
        _assets.FindCharacter(stage.Opponent)?.Profile.ForgeName ?? stage.Opponent.ToUpperInvariant();

    private void DrawFighter(SpriteBatch batch, Character character, int palette, Vector2 feet, bool faceLeft)
    {
        var portrait = _assets.Portraits.PortraitImage(character);
        Begin(batch, portrait != null ? SamplerState.LinearClamp : FighterPortrait.SamplerFor(character));
        if (portrait != null)
        {
            float scale = 340f / portrait.Height;
            batch.Draw(portrait, feet, null, Color.White, 0f, new Vector2(portrait.Width / 2f, portrait.Height), scale,
                faceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
        else
        {
            _assets.Portraits.Draw(batch, character, palette, feet, 3.6f, _tick, faceLeft, Color.White);
        }
        batch.End();
    }

    private void Begin(SpriteBatch batch, SamplerState sampler) =>
        batch.Begin(samplerState: sampler, transformMatrix: _game.CanvasTransform());
}
