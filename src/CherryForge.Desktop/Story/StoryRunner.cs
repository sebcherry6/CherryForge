using CherryForge.Core.Fight;
using CherryForge.Core.Story;
using CherryForge.Desktop.Screens;

namespace CherryForge.Desktop.Story;

// Plays The Protocol: each chapter's title card, then its scenes and fights in order.
// Win a fight and the story moves on; lose and you can try it again (a gauntlet starts over).
public sealed class StoryRunner
{
    private readonly CherryForgeGame _game;
    private readonly StoryDefinition _story;
    private int _chapter;
    private int _step;
    private GauntletRun? _fight;

    public StoryRunner(CherryForgeGame game, StoryDefinition story)
    {
        _game = game;
        _story = story;
    }

    private StoryChapter Chapter => _story.Chapters[_chapter];

    public void Begin(int chapter = 0)
    {
        _chapter = Math.Clamp(chapter, 0, _story.Chapters.Count - 1);
        _step = 0;
        Show(withTitleCard: true);
    }

    private void Show(bool withTitleCard = false)
    {
        if (_chapter >= _story.Chapters.Count)
        {
            _game.ShowScreen(new SceneScreen(_game, Array.Empty<ScenePanel>(),
                ("TO BE CONTINUED", "The next chapter is on its way"), _game.ShowMainMenu));
            return;
        }

        if (_step >= Chapter.Steps.Count)
        {
            _game.FinishedStoryChapter(_chapter);
            _chapter++;
            _step = 0;
            Show(withTitleCard: true);
            return;
        }

        var card = withTitleCard ? (Chapter.Title, Chapter.Subtitle) : ((string, string)?)null;
        switch (Chapter.Steps[_step])
        {
            case SceneStep scene:
                _game.ShowScreen(new SceneScreen(_game, scene.Panels, card, NextStep));
                break;

            case FightStep fight when card != null:
                // a chapter that starts with a fight still gets its title card first
                _game.ShowScreen(new SceneScreen(_game, Array.Empty<ScenePanel>(), card, () => StartFight(fight)));
                break;

            case FightStep fight:
                StartFight(fight);
                break;
        }
    }

    private void NextStep()
    {
        _step++;
        _fight = null;
        Show();
    }

    private void StartFight(FightStep step)
    {
        _fight ??= new GauntletRun(step);
        var assets = _game.Assets;
        var player = assets.FindCharacter(Chapter.Fighter);
        var opponent = assets.FindCharacter(_fight.Opponent);
        if (player == null || opponent == null)
        {
            // a fighter the story needs is missing - say so rather than crash
            var missing = player == null ? Chapter.Fighter : _fight.Opponent;
            _game.ShowScreen(new SceneScreen(_game,
                new[] { new ScenePanel("", "", $"This chapter needs the fighter \"{missing}\", which isn't in content/fighters.") },
                null, _game.ShowMainMenu));
            return;
        }

        int arena = assets.FindArena(step.Arena);
        var setup = new MatchSetup(GameMode.VsCpu, player, opponent) { P2Colours = step.Palette };
        var title = step.IsGauntlet ? $"{step.Title}   {_fight.OpponentIndex + 1} / {step.Opponents.Count}" : step.Title;
        var story = new StoryFight(_fight.Rules, step.BlockChance, title, match => FightOver(step, match));

        _game.ShowScreen(new FightScreen(_game, setup, assets.Arenas[arena], arena, story));
    }

    private void FightOver(FightStep step, Match match)
    {
        if (match.MatchWinner != match.P1)
        {
            _game.ShowScreen(new DefeatScreen(_game,
                retry: () =>
                {
                    _fight!.Restart();
                    StartFight(step);
                },
                quit: _game.ShowMainMenu));
            return;
        }

        if (_fight!.Won(match.P1.Life, match.P1.MaxLife))
            NextStep();
        else
            StartFight(step);
    }
}
