using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Screens;
using CherryForge.Desktop.Story;

namespace CherryForge.Desktop.Survival;

// Plays one climb of the Survival Circuit: the ladder, each fight (with the rival's and the boss's
// scenes before theirs), a continue when you lose, and at the top Crucible going down, your fighter's
// ending, the credits and the score.
public sealed class SurvivalRunner
{
    private readonly CherryForgeGame _game;
    private readonly Character _player;
    private readonly SurvivalRun _run;

    public SurvivalRunner(CherryForgeGame game, SurvivalDefinition definition, Character player)
    {
        _game = game;
        _player = player;

        // anyone on the launch roster can come up, in a different order every climb
        var roster = game.Assets.Roster.Where(e => e.Character != null).Select(e => e.Character!.Id).ToList();
        _run = SurvivalRun.Start(definition, player.Id, roster, Environment.TickCount);
    }

    public void Begin() => ShowLadder(null);

    private void ShowLadder(IReadOnlyList<ScoreLine>? lastFight) =>
        _game.ShowScreen(new LadderScreen(_game, _run, _player, lastFight, StartStage, () => Finish(cleared: false)));

    // the rival, your shadow and the boss get a scene first; everyone else you just fight
    private void StartStage()
    {
        var stage = _run.Current;
        if (stage.Scene.Count > 0)
            _game.ShowScreen(new SceneScreen(_game, stage.Scene, (StageCard(stage), OpponentName(stage)), Fight));
        else
            Fight();
    }

    private static string StageCard(SurvivalStage stage) => stage.Kind switch
    {
        SurvivalStageKind.Rival => $"STAGE {stage.Number}  -  RIVAL",
        SurvivalStageKind.Shadow => $"STAGE {stage.Number}  -  SHADOW",
        SurvivalStageKind.Boss => "FINAL STAGE",
        _ => $"STAGE {stage.Number}"
    };

    private string OpponentName(SurvivalStage stage) =>
        _game.Assets.FindCharacter(stage.Opponent)?.Profile.ForgeName ?? stage.Opponent.ToUpperInvariant();

    private void Fight()
    {
        var stage = _run.Current;
        var assets = _game.Assets;
        var opponent = assets.FindCharacter(stage.Opponent);
        if (opponent == null)
        {
            // a fighter the ladder needs is missing - say so rather than crash
            _game.ShowScreen(new SceneScreen(_game,
                new[] { new Core.Story.ScenePanel("", "", $"The Survival Circuit needs the fighter \"{stage.Opponent}\", which isn't in content/fighters.") },
                null, _game.ShowMainMenu));
            return;
        }

        int arena = assets.FindArena(stage.Arena);
        var setup = new MatchSetup(GameMode.VsCpu, _player, opponent) { P2Colours = stage.Palette };
        var title = $"{StageCard(stage)}   {_run.Ladder.Count - stage.Number} TO GO";
        if (stage.Kind == SurvivalStageKind.Boss)
            title = "FINAL STAGE";
        var fight = new StoryFight(_run.Rules, stage.BlockChance, title, FightOver) { QuitLabel = "QUIT THE CIRCUIT" };

        _game.ShowScreen(new FightScreen(_game, setup, assets.Arenas[arena], arena, fight));
    }

    private void FightOver(Match match)
    {
        if (match.MatchWinner != match.P1)
        {
            // a continue costs half the score; giving up keeps what you've got
            _game.ShowScreen(new DefeatScreen(_game,
                retry: () =>
                {
                    _run.Continue();
                    Fight();
                },
                quit: () => Finish(cleared: false),
                retryLabel: "continue (half your score)"));
            return;
        }

        var lines = _run.Won(match);
        if (!_run.IsFinished)
        {
            ShowLadder(lines);
            return;
        }

        // the top. Saved straight away, so the ending is unlocked even if the game's closed during the credits.
        bool best = _game.Settings.RecordSurvival(_player.Id, _run.Score, cleared: true);
        void Results() => _game.ShowScreen(new SurvivalResultsScreen(_game, _run, _player, cleared: true, best));
        void Credits() => _game.ShowScreen(new CreditsScreen(_game, Results));

        var name = _player.Profile.ForgeName;
        var title = _run.EndingTitle.Length > 0 ? _run.EndingTitle : "CIRCUIT CLEARED";
        void Ending() => _game.ShowScreen(new SceneScreen(_game, _run.Ending, (title, $"{name}'S ENDING"), Credits));

        // Crucible going down is the same for everyone, then your own ending
        if (_run.BossDefeat.Count > 0)
            _game.ShowScreen(new SceneScreen(_game, _run.BossDefeat, null, Ending));
        else
            Ending();
    }

    private void Finish(bool cleared)
    {
        bool best = _game.Settings.RecordSurvival(_player.Id, _run.Score, cleared);
        _game.ShowScreen(new SurvivalResultsScreen(_game, _run, _player, cleared, best));
    }
}
