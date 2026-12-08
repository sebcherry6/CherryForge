using CherryForge.Core.Credits;
using CherryForge.Core.Stages;
using CherryForge.Core.Story;
using CherryForge.Core.Survival;

namespace CherryForge.Core.Tests;

// The Survival Circuit endings in content/survival/survival.json, the Endings gallery, and the credits.
public class EndingsTests
{
    private static readonly Lazy<SurvivalDefinition> Definition =
        new(() => SurvivalDefinition.Load(TestContent.PathTo("survival", "survival.json")));

    private static readonly Lazy<CreditsDefinition> Credits =
        new(() => CreditsDefinition.Load(TestContent.PathTo("credits.json")));

    private static readonly string[] Launch = { "temper", "arc", "kiln", "hamon", "grind", "solder", "quench", "alloy", "flux", "anvil" };

    public static IEnumerable<object[]> LaunchFighters => Launch.Select(id => new object[] { id });

    // ---- the endings ---------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LaunchFighters))]
    public void Every_ending_has_a_title_and_tells_a_proper_story(string id)
    {
        var fighter = Definition.Value.Fighters[id];

        Assert.False(string.IsNullOrWhiteSpace(fighter.EndingTitle), $"{id} has no endingTitle");
        Assert.Equal(fighter.EndingTitle.ToUpperInvariant(), fighter.EndingTitle);
        Assert.True(fighter.Ending.Count >= 5, $"{id}'s ending is only {fighter.Ending.Count} panels");
        foreach (var panel in fighter.Ending)
        {
            Assert.False(string.IsNullOrWhiteSpace(panel.Text));
            Assert.True(File.Exists(panel.Image), $"{id}: missing picture {panel.Image}");
        }
    }

    [Theory]
    [MemberData(nameof(LaunchFighters))]
    public void Every_ending_has_two_pictures_of_its_own(string id)
    {
        // endings/<id>-1.jpg at the Heart and endings/<id>-2.jpg after, not borrowed from the story
        var own = Definition.Value.Fighters[id].Ending
            .Select(panel => Path.GetFileName(panel.Image))
            .Where(file => file.StartsWith(id + "-"))
            .Distinct()
            .ToList();
        Assert.Contains($"{id}-1.jpg", own);
        Assert.Contains($"{id}-2.jpg", own);

        // and the last panel is the one after, so the gallery card shows where they end up
        Assert.Equal($"{id}-2.jpg", Path.GetFileName(Definition.Value.Fighters[id].Ending[^1].Image));
    }

    [Fact]
    public void Every_ending_title_is_different()
    {
        var titles = Launch.Select(id => Definition.Value.Fighters[id].EndingTitle).ToList();
        Assert.Equal(titles.Count, titles.Distinct().Count());
    }

    [Fact]
    public void Crucible_going_down_has_its_own_scene()
    {
        var defeat = Definition.Value.BossDefeat;
        Assert.NotEmpty(defeat);
        Assert.All(defeat, panel => Assert.True(File.Exists(panel.Image), panel.Image));
        Assert.Contains(defeat, panel => Path.GetFileName(panel.Image) == "crucible-falls.jpg");
    }

    [Fact]
    public void The_run_hands_over_the_title_and_the_defeat_scene()
    {
        var run = SurvivalRun.Start(Definition.Value, "flux", Launch, seed: 3);
        Assert.Equal("NOOR", run.EndingTitle);
        Assert.Same(Definition.Value.BossDefeat, run.BossDefeat);
        Assert.Equal(Definition.Value.Fighters["flux"].Ending, run.Ending);
    }

    [Fact]
    public void A_file_without_titles_or_a_defeat_scene_still_loads()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "survival.json"), """
            {
              "boss": { "id": "crucible" },
              "fighters": { "temper": { "rival": "arc", "ending": [ { "text": "The end." } ] } }
            }
            """);

        var definition = SurvivalDefinition.Load(folder);
        Assert.Empty(definition.BossDefeat);
        Assert.Equal("", definition.Fighters["temper"].EndingTitle);

        var run = SurvivalRun.Start(definition, "temper", Launch, seed: 1);
        Assert.Equal("", run.EndingTitle);
        Assert.Empty(run.BossDefeat);
    }

    // ---- the gallery ---------------------------------------------------------------------------

    [Fact]
    public void The_gallery_has_every_launch_fighter_in_roster_order()
    {
        var gallery = EndingGallery.Build(Definition.Value, Launch, Array.Empty<string>());

        Assert.Equal(Launch, gallery.Select(e => e.Fighter));
        Assert.All(gallery, e => Assert.False(e.Unlocked));
        Assert.All(gallery, e => Assert.True(File.Exists(e.Picture), e.Picture));
    }

    [Fact]
    public void Clearing_the_circuit_unlocks_that_fighters_ending_and_nobody_elses()
    {
        var gallery = EndingGallery.Build(Definition.Value, Launch, new[] { "KILN", "flux" });

        Assert.Equal(new[] { "kiln", "flux" }, gallery.Where(e => e.Unlocked).Select(e => e.Fighter));
        var kiln = gallery.Single(e => e.Fighter == "kiln");
        Assert.Equal("THE FORTY", kiln.Title);
        Assert.Equal(Definition.Value.Fighters["kiln"].Ending, kiln.Panels);
    }

    [Fact]
    public void Fighters_without_an_ending_are_left_out_and_repeats_only_count_once()
    {
        // crucible is a boss, not on the roster, and has no ending of his own
        var gallery = EndingGallery.Build(Definition.Value, new[] { "arc", "crucible", "arc", "nobody" }, new[] { "arc" });

        Assert.Single(gallery);
        Assert.Equal("arc", gallery[0].Fighter);
        Assert.True(gallery[0].Unlocked);
    }

    [Fact]
    public void An_ending_without_a_title_uses_the_fighters_id_and_a_picture_from_the_end()
    {
        var panels = new[]
        {
            new ScenePanel("first.jpg", "", "One."),
            new ScenePanel("last.jpg", "", "Two."),
            new ScenePanel("", "", "Just words over black.")
        };
        var definition = Definition.Value with
        {
            Fighters = new Dictionary<string, SurvivalFighter> { ["test"] = new("arc", panels, panels) }
        };

        var entry = EndingGallery.Build(definition, new[] { "test" }, Array.Empty<string>()).Single();
        Assert.Equal("TEST", entry.Title);
        Assert.Equal("last.jpg", entry.Picture);
    }

    // ---- the credits ---------------------------------------------------------------------------

    private static readonly (string, string)[] Cast = { ("TEMPER", "Kade Vorhal"), ("FLUX", "Subject 00"), ("NEWBIE", "") };

    [Fact]
    public void The_credits_open_with_the_title_and_close_with_the_tagline()
    {
        var roll = Credits.Value.Roll(Cast);

        Assert.Equal(new CreditLine(CreditKind.Title, "CHERRYFORGE"), roll[0]);
        Assert.Equal(CreditKind.Title, roll[^1].Kind);
        Assert.Equal("Everything burns. Legends don't.", roll[^1].Text);
    }

    [Fact]
    public void The_cast_comes_from_the_roster()
    {
        var lines = Credits.Value.Roll(Cast).Where(l => l.Kind == CreditKind.Line).Select(l => l.Text).ToList();

        Assert.Contains("TEMPER  -  Kade Vorhal", lines);
        Assert.Contains("FLUX  -  Subject 00", lines);
        Assert.Contains("NEWBIE", lines); // no real name, just the forge name

        var headings = Credits.Value.Roll(Cast).Where(l => l.Kind == CreditKind.Heading).Select(l => l.Text).ToList();
        Assert.Contains("THE FIGHTERS", headings);
        Assert.Equal(headings.Count, headings.Distinct().Count());
    }

    [Fact]
    public void Every_arena_is_in_the_credits()
    {
        var lines = Credits.Value.Roll(Cast).Select(l => l.Text).ToList();
        foreach (var folder in Directory.GetDirectories(TestContent.PathTo("arenas")))
        {
            var name = ArenaDefinition.Load(Path.Combine(folder, ArenaDefinition.FileName)).Stage.DisplayName;
            Assert.Contains(name, lines);
        }
    }

    [Fact]
    public void A_bare_credits_file_still_rolls()
    {
        var file = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(file, """{ "sections": [ { "cast": true } ] }""");

        var roll = CreditsDefinition.Load(file).Roll(Cast);
        Assert.Equal("CHERRYFORGE", roll[0].Text);
        Assert.Contains(roll, l => l.Text == "TEMPER  -  Kade Vorhal");
        Assert.DoesNotContain(roll, l => l.Kind == CreditKind.Heading);
    }
}
