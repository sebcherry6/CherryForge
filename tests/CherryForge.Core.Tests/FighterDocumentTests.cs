using System.Text.Json.Nodes;
using CherryForge.Core.Air;
using CherryForge.Core.Characters;
using CherryForge.Core.Editing;

namespace CherryForge.Core.Tests;

// The hitbox editor reads and writes fighter.json through FighterDocument, so these check that
// editing a box lands in the game, and that saving doesn't lose or mangle anything else.
public class FighterDocumentTests
{
    private const string HandWritten = """
        {
          "name": "Test Fighter",
          // a note that saving will lose
          "sprites": [
            { "name": "idle-1", "file": "sprites/idle-1.png", "axis": [20, 90] },
            { "name": "idle-2", "file": "sprites/idle-2.png", "axis": [20, 90] }
          ],
          "animations": {
            "stand": {
              "hurt": [[-15, -85, 15, 0]],
              "frames": [
                { "sprite": "idle-1", "ticks": 8 },
                { "sprite": "idle-2", "ticks": 8 }
              ]
            }
          },
          "moves": {
            "iron-breaker": { "animation": "stand", "stance": "stand", "hits": [ { "frame": 1, "damage": 90 } ] }
          },
          "specials": [
            { "name": "Iron Breaker", "move": "iron-breaker", "inputs": [ { "command": "D, DF, F, x+y" } ] }
          ]
        }
        """;

    private static string WriteFighter(string json)
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-doc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), json);
        return folder;
    }

    [Fact]
    public void Saving_without_changes_gives_the_same_fighter()
    {
        // a copy of Temper's fighter.json - every kind of animation, box and move there is
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-doc-temper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.Copy(TestContent.PathTo("fighters", "temper", "fighter.json"), Path.Combine(folder, "fighter.json"));
        var before = Character.Load(Path.Combine(folder, "fighter.json"));

        FighterDocument.Load(folder).Save();
        var after = Character.Load(Path.Combine(folder, "fighter.json"));

        Assert.Equal(before.Animations.Keys.OrderBy(k => k), after.Animations.Keys.OrderBy(k => k));
        foreach (var (number, animation) in before.Animations)
        {
            var saved = after.Animations[number];
            Assert.Equal(animation.LoopStart, saved.LoopStart);
            Assert.Equal(animation.Frames.Count, saved.Frames.Count);
            for (int i = 0; i < animation.Frames.Count; i++)
            {
                var a = animation.Frames[i];
                var b = saved.Frames[i];
                Assert.Equal((a.Group, a.Number, a.Time, a.OffsetX, a.OffsetY), (b.Group, b.Number, b.Time, b.OffsetX, b.OffsetY));
                Assert.Equal(a.HurtBoxes, b.HurtBoxes);
                Assert.Equal(a.AttackBoxes, b.AttackBoxes);
            }
        }
        Assert.Equal(before.States.Keys.OrderBy(k => k), after.States.Keys.OrderBy(k => k));
        Assert.Equal(before.SpecialMoves.Select(m => m.StateNumber), after.SpecialMoves.Select(m => m.StateNumber));
    }

    [Fact]
    public void An_edited_box_shows_up_in_the_game()
    {
        var folder = WriteFighter(HandWritten);
        var document = FighterDocument.Load(folder);

        document.SetBoxes("stand", 1, BoxKind.Hit, new[] { new ClsnBox(10, -60, 70, -40) });
        document.Save();

        var stand = Character.Load(Path.Combine(folder, "fighter.json")).FindAnimation(0)!;
        Assert.Equal(new[] { new ClsnBox(10, -60, 70, -40) }, stand.Frames[1].AttackBoxes);
        Assert.Empty(stand.Frames[0].AttackBoxes);
    }

    [Fact]
    public void Frames_use_the_animation_boxes_until_they_get_their_own()
    {
        var document = FighterDocument.Load(WriteFighter(HandWritten));

        var inherited = document.Boxes("stand", 0, BoxKind.Hurt);
        Assert.True(inherited.Inherited);
        Assert.Equal(new ClsnBox(-15, -85, 15, 0), Assert.Single(inherited.Boxes));

        document.SetBoxes("stand", 0, BoxKind.Hurt, new[] { new ClsnBox(-20, -80, 20, 0) });
        Assert.False(document.Boxes("stand", 0, BoxKind.Hurt).Inherited);
        Assert.True(document.Boxes("stand", 1, BoxKind.Hurt).Inherited);

        document.InheritBoxes("stand", 0, BoxKind.Hurt);
        Assert.True(document.Boxes("stand", 0, BoxKind.Hurt).Inherited);
    }

    [Fact]
    public void An_empty_box_list_means_no_boxes_not_inherited()
    {
        var document = FighterDocument.Load(WriteFighter(HandWritten));

        document.SetBoxes("stand", 1, BoxKind.Hurt, Array.Empty<ClsnBox>());

        var boxes = document.Boxes("stand", 1, BoxKind.Hurt);
        Assert.False(boxes.Inherited);
        Assert.Empty(boxes.Boxes);
    }

    [Fact]
    public void Making_a_default_tidies_up_the_copies()
    {
        var document = FighterDocument.Load(WriteFighter(HandWritten));
        var wider = new ClsnBox(-25, -85, 25, 0);
        document.SetBoxes("stand", 0, BoxKind.Hurt, new[] { wider });
        document.SetBoxes("stand", 1, BoxKind.Hurt, new[] { wider });

        document.MakeDefault("stand", 0, BoxKind.Hurt);

        Assert.True(document.Boxes("stand", 0, BoxKind.Hurt).Inherited);
        Assert.True(document.Boxes("stand", 1, BoxKind.Hurt).Inherited);
        Assert.Equal(wider, Assert.Single(document.Boxes("stand", 1, BoxKind.Hurt).Boxes));

        // and the default sits above the frames, where a person would put it
        var json = document.ToJson();
        Assert.True(json.IndexOf("\"hurt\"", StringComparison.Ordinal) < json.IndexOf("\"frames\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Undo_puts_the_document_back()
    {
        var document = FighterDocument.Load(WriteFighter(HandWritten));
        var before = document.Snapshot();

        document.SetTicks("stand", 0, 12);
        Assert.True(document.IsDirty);
        Assert.Equal(12, document.Frame("stand", 0).Ticks);

        document.Restore(before);
        Assert.Equal(8, document.Frame("stand", 0).Ticks);
        Assert.False(document.IsDirty);
    }

    [Fact]
    public void Ticks_can_hold_forever_but_not_be_zero()
    {
        var document = FighterDocument.Load(WriteFighter(HandWritten));

        document.SetTicks("stand", 0, -1);
        Assert.Equal(-1, document.Frame("stand", 0).Ticks);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.SetTicks("stand", 0, 0));
    }

    [Fact]
    public void Saving_keeps_moves_and_specials_and_backs_up_the_original()
    {
        var folder = WriteFighter(HandWritten);
        var document = FighterDocument.Load(folder);
        Assert.True(document.HasComments);

        document.SetTicks("stand", 1, 4);
        document.Save();

        Assert.True(File.Exists(Path.Combine(folder, "fighter.json.bak")));
        var fighter = Character.Load(Path.Combine(folder, "fighter.json"));
        Assert.Equal(90, fighter.States[StandardNames.FirstFreeMove].HitDefs[0].Damage);
        Assert.Single(fighter.SpecialMoves);

        // written the way you'd type it, not "x+y"
        Assert.Contains("D, DF, F, x+y", File.ReadAllText(Path.Combine(folder, "fighter.json")));
        Assert.False(FighterDocument.Load(folder).HasComments);
    }

    [Fact]
    public void Short_things_stay_on_one_line()
    {
        var json = CompactJson.Write(JsonNode.Parse("""
            { "frames": [ { "sprite": "a", "ticks": 3, "hurt": [[-15, -85, 15, 0]] }, { "sprite": "b", "ticks": 4 } ] }
            """));

        // the whole thing fits in 110 characters, so it's one line
        Assert.Equal("{ \"frames\": [{ \"sprite\": \"a\", \"ticks\": 3, \"hurt\": [[-15, -85, 15, 0]] }, { \"sprite\": \"b\", \"ticks\": 4 }] }", json);
    }

    [Fact]
    public void Long_things_get_broken_up()
    {
        var frames = string.Join(", ", Enumerable.Range(0, 6).Select(i => $"{{ \"sprite\": \"stand-{i}\", \"ticks\": 4, \"hurt\": [[-15, -85, 15, 0]] }}"));
        var json = CompactJson.Write(JsonNode.Parse($"{{ \"frames\": [{frames}] }}"));

        // one frame per line, plus the lines for the brackets
        Assert.Equal(6 + 4, json.Split('\n').Length);
    }
}

public class BoxToolsTests
{
    private static readonly ClsnBox Body = new(-15, -85, 15, 0);

    [Fact]
    public void Finds_the_box_on_top()
    {
        var boxes = new[] { Body, new ClsnBox(-5, -60, 5, -50) };

        Assert.Equal(1, BoxTools.Find(boxes, 0, -55));
        Assert.Equal(0, BoxTools.Find(boxes, 10, -20));
        Assert.Equal(-1, BoxTools.Find(boxes, 40, -20));
    }

    [Fact]
    public void Grabs_corners_within_reach()
    {
        Assert.Equal(BoxHandle.TopLeft, BoxTools.HandleAt(Body, -14, -84, 2));
        Assert.Equal(BoxHandle.BottomRight, BoxTools.HandleAt(Body, 16, 1, 2));
        Assert.Equal(BoxHandle.Body, BoxTools.HandleAt(Body, 0, -40, 2));
        Assert.Equal(BoxHandle.None, BoxTools.HandleAt(Body, 50, -40, 2));
    }

    [Fact]
    public void Dragging_a_corner_keeps_the_opposite_one_still()
    {
        Assert.Equal(new ClsnBox(-15, -85, 30, 5), BoxTools.DragCorner(Body, BoxHandle.BottomRight, 30, 5));

        // pulled right across the other side, the box flips instead of turning inside out
        Assert.Equal(new ClsnBox(15, -85, 40, 0), BoxTools.DragCorner(Body, BoxHandle.TopLeft, 40, -85));
    }

    [Fact]
    public void Moving_shifts_every_side()
    {
        Assert.Equal(new ClsnBox(-12, -87, 18, -2), BoxTools.Move(Body, 3, -2));
    }
}
