using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using CherryForge.Desktop.Settings;
using CherryForge.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// Your online record and the leaderboard. Every online fight adds a win or a loss; Quick Match fights also
// move your rating. The leaderboard is Epic's - with a room server there's only your own record.
public sealed class RankingsScreen : IScreen
{
    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly IScreen _back;
    private readonly IRankings? _rankings;
    private Task<IReadOnlyList<LeaderboardEntry>>? _fetch;
    private IReadOnlyList<LeaderboardEntry> _top = Array.Empty<LeaderboardEntry>();
    private string _status;
    private long _tick;

    public RankingsScreen(CherryForgeGame game, IRoomService service, IScreen back)
    {
        _game = game;
        _assets = game.Assets;
        _back = back;
        _rankings = service.Rankings;
        if (_rankings == null)
            _status = "THE LEADERBOARD IS ON EPIC ONLINE - SWITCH THE NETWORK TO SEE IT";
        else
        {
            _status = "FETCHING THE LEADERBOARD";
            var name = string.IsNullOrWhiteSpace(game.Settings.PlayerName) ? "Fighter" : game.Settings.PlayerName;
            var rankings = _rankings;
            _fetch = Task.Run(() => rankings.TopAsync(name, new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token));
        }
    }

    public void Update(InputState input)
    {
        _tick++;
        if (input.Back || input.Confirm)
        {
            _game.ShowScreen(_back);
            return;
        }
        if (_fetch is not { IsCompleted: true } fetch)
            return;
        _fetch = null;
        if (fetch.IsCompletedSuccessfully)
        {
            _top = fetch.Result;
            _status = _top.Count == 0 ? "NOBODY'S ON THE LEADERBOARD YET - PLAY A QUICK MATCH" : "";
        }
        else
            _status = fetch.Exception?.GetBaseException() is RoomException e ? e.Message.ToUpperInvariant() : "COULDN'T FETCH THE LEADERBOARD";
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var comic = _assets.Comic;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var canvas = _game.CanvasTransform();
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        var settings = _game.Settings;

        comic.Begin(canvas);
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), ForgeColours.Obsidian);
        comic.SpeedLines(new Vector2(w / 2, 80), 200, 1100, 56, _tick * 0.001f, ForgeColours.Blood * 0.3f);
        comic.Panel(w / 2 - 230, 30, 460, 66, 14, new Color(30, 10, 12), border: 3, shadow: 7);
        comic.Panel(60, 130, 360, 220, 12, new Color(22, 16, 20), border: 3, shadow: 6);
        comic.Panel(460, 130, w - 520, h - 210, 12, new Color(22, 16, 20), border: 3, shadow: 6);
        for (int i = 0; i < _top.Count; i++)
            if (_top[i].Me)
                comic.Panel(476, 164 + i * 22, w - 552, 22, 4, ForgeColours.Blood, border: 1, shadow: 2);
        comic.Panel(32, h - 44, w - 64, 26, 6, new Color(14, 8, 10) * 0.95f, border: 2, shadow: 3);
        comic.Flush();

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        ComicText.Extruded(batch, big, "RANKINGS", new Vector2(w / 2, 62), ForgeColours.Steel, new Color(110, 6, 12), 0.62f, depth: 5, ink: 3);

        // your record
        ComicText.Inked(batch, small, "YOUR RECORD", new Vector2(240, 160), ForgeColours.Steel * 0.8f, 0.9f);
        ComicText.Extruded(batch, big, settings.OnlineRating.ToString(), new Vector2(240, 220), Color.White, new Color(110, 6, 12), 0.7f, depth: 5, ink: 3);
        ComicText.Inked(batch, small, "RATING", new Vector2(240, 262), ForgeColours.Steel * 0.8f, 0.8f);
        int fights = settings.OnlineWins + settings.OnlineLosses;
        string percent = fights == 0 ? "-" : $"{100 * settings.OnlineWins / fights}%";
        ComicText.Inked(batch, small, $"{settings.OnlineWins} WINS   {settings.OnlineLosses} LOSSES   {percent}", new Vector2(240, 300), Color.White, 0.95f);
        ComicText.Inked(batch, small, "Every online fight counts.", new Vector2(240, 384), ForgeColours.Steel * 0.7f, 0.8f);
        ComicText.Inked(batch, small, "Quick Match fights move your rating.", new Vector2(240, 408), ForgeColours.Steel * 0.7f, 0.8f);

        // the leaderboard
        ComicText.InkedLeft(batch, small, "TOP FIGHTERS", new Vector2(480, 140), ForgeColours.Steel * 0.8f, 0.85f, 1f);
        if (_status.Length > 0)
            ComicText.Inked(batch, small, _status + (_fetch != null ? new string('.', (int)(_tick / 15 % 4)) : ""),
                new Vector2((460 + w - 60) / 2, 300), ForgeColours.Steel, 0.9f);
        for (int i = 0; i < _top.Count; i++)
        {
            var entry = _top[i];
            float y = 166 + i * 22;
            if (y > h - 100)
                break;
            var colour = entry.Me ? Color.White : ForgeColours.Steel;
            ComicText.InkedLeft(batch, small, $"{entry.Rank}.", new Vector2(490, y), colour, 0.8f, 1f);
            ComicText.InkedLeft(batch, small, entry.Name + (entry.Me ? "  (YOU)" : ""), new Vector2(540, y), colour, 0.8f, 1f);
            ComicText.InkedLeft(batch, small, entry.Rating.ToString(), new Vector2(w - 160, y), colour, 0.8f, 1f);
        }
        small.DrawCentred(batch, "Esc or Enter to go back", new Vector2(w / 2, h - 31), ForgeColours.Steel * 0.6f, 0.75f);
        batch.End();
    }
}
