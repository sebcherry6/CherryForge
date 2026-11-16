# ‹●› CherryForge

**A 2D fighting game engine by WebCherry.**

CherryForge is written in C# on MonoGame and plays M.U.G.E.N content. It's built from scratch
using the published MUGEN docs - none of Elecbyte's engine code is included.

Right now you can pick an arena, then fight Kung Fu Man against Kung Fu Man: against the CPU,
against a friend, or watch two CPUs go at it. Rounds, timer, guarding, specials, knockdowns,
hit sparks, sounds and the three-bar Forge Meter all work.

## What you need

- .NET 10 SDK (`global.json` pins it, so older SDKs won't pick the project up)
- Visual Studio 2022 17.14+ / Visual Studio 2026, Rider, or just the command line

Check your SDK with:

```
dotnet --version
```

It should print 10.0.something.

## Running the game

### Visual Studio

1. Open `CherryForge.slnx`.
2. In Solution Explorer, right-click **CherryForge.Desktop** and pick **Set as Startup Project**.
3. Press F5.

Step 2 matters. `CherryForge.Core` is a class library, so if Visual Studio still has it as the
startup project you'll get *"A project with an Output Type of Class Library cannot be started directly"*.
Visual Studio remembers that choice per machine, so set it once and you're done.

### Command line

```
dotnet run --project src/CherryForge.Desktop
```

The `content` folder (characters, stages, fonts, sounds) is copied next to the exe on every build.

## Controls

On the arena select screen: **Left/Right** picks the arena, **Up/Down** picks the mode, **Enter** starts.

| | Player 1 | Player 2 | Gamepad |
| --- | --- | --- | --- |
| Move | W A S D | Arrow keys | D-pad or left stick |
| Punches (x y z) | U I O | NumPad 4 5 6 | X, Y, right bumper |
| Kicks (a b c) | J K L | NumPad 1 2 3 | A, B, left bumper |
| Start (taunt) | Space | NumPad 0 | Start |

Hold **back** (away from your opponent) to block. Hold **down-back** to block low.

During a fight:

| Key | What it does |
| --- | --- |
| F1 | Show collision boxes and each fighter's state |
| P | Pause |
| F5 | Restart the match |
| Esc | Back to arena select |
| F11 | Fullscreen |

### Kung Fu Man's moves

These come straight out of his `kfm.cmd` file - CherryForge reads the special moves from it.

| Input (facing right) | Move |
| --- | --- |
| ↓ ↘ → + punch | Kung Fu Palm |
| → ↓ ↘ + punch | Kung Fu Upper |
| ↓ ↙ ← + punch | Kung Fu Blow |
| ↓ ↘ → + kick | Kung Fu Zankou |
| → → + kick | Kung Fu Knee (first part only for now) |
| → → / ← ← | Run / hop back |
| Both punches or both kicks on a special | Fast version, costs a third of the power bar |

If a normal attack connects, you can cancel it into a special - even if you enter the motion
during the little freeze when the hit lands.

The two hypers (Triple Kung Fu Palm and Smash Kung Fu Upper) need a full power level and come out,
but only play their opening state - they chain into more states with `ChangeState`, which isn't run yet.

## What's in the box

| Content | Where | Notes |
| --- | --- | --- |
| Kung Fu Man | `content/chars/kfm` | Elecbyte's sample character, for testing |
| Mountainside Temple | `content/stages/kfm.def` | Elecbyte sample stage |
| Training Room | `content/stages/stage0.def` | Elecbyte sample stage |
| Cherry Rooftop | `content/stages/cherry-rooftop.def` | Original WebCherry arena |
| Forge Core | `content/stages/forge-core.def` | Original WebCherry arena |
| HUD fonts | `content/fonts` | Baked from Inter (WebCherry brand font) |
| Sound effects | `content/sounds` | Original, synthesised placeholders |

The two WebCherry arenas are genuine MUGEN files (SFF v2 + stage DEF), so they load through
exactly the same code as the Elecbyte ones.

Kung Fu Man and the Elecbyte stages are licensed Creative Commons non-commercial.
They're fine for testing, but don't include them in anything you sell.

## Adding your own characters and stages

- **Stages:** drop the `.def` and `.sff` into `content/stages`. They show up on the select screen.
- **Characters:** make a folder in `content/chars` and name the `.def` after the folder,
  e.g. `content/chars/ryu/ryu.def`. Player 1 gets the first character (by folder name), player 2 the second.

For now, stick to MUGEN 1.0 content at 320x240 that uses SFF v2 sprites. See the limits below.

## Project layout

```
content/                   characters, stages, fonts and sounds
src/CherryForge.Core       the engine - file readers and the fight simulation, no graphics code
  Numerics/                  Fix, the fixed-point number type
  Fight/                     fighters, matches, snapshots, CPU
src/CherryForge.Desktop    the game (MonoGame): screens, rendering, HUD, input, sound
src/CherryForge.Viewer     sprite browser for checking SFF files
src/Shared                 WebCherry brand colours, shared by the game and the viewer
tests/CherryForge.Core.Tests
```

`CherryForge.Core` doesn't know MonoGame exists. That keeps the fight logic testable on its own
(the tests run whole matches without opening a window) and ready for online play.

### Built for online play

The fight simulation is deterministic: the same inputs always produce exactly the same fight,
on any machine. That's what rollback netcode needs, and it works like this:

- **Fixed-point maths.** All gameplay numbers (positions, speeds, gravity, friction, hit boxes, camera)
  use `Fix` from `src/CherryForge.Core/Numerics`, a 16.16 fixed-point number. Floats can round differently
  between CPUs and browsers; `Fix` can't. Values read from files are converted to `Fix` once, and only
  the renderers turn them back into floats for drawing.
- **Save and restore.** `Match.Save()` captures the whole fight in an immutable `MatchSnapshot`, and
  `Match.Restore()` puts it back exactly. Rollback saves one every tick, and when a late input arrives
  it restores an older snapshot and replays.
- **Checksums.** `Match.Checksum()` fingerprints the fight state. Two players compare these to catch a desync.

If you add anything to `Fighter` or `Match` that changes during a fight, add it to `Save`, `Restore` and
the checksum too (`Fighter.Snapshot.cs` and `Match.cs`). Otherwise rollback will quietly put things back wrong,
and the rollback tests are there to catch exactly that.

### How a fight works

1. `Character.Load` reads the character's DEF, SFF, AIR, CNS and CMD files.
2. `Match.Tick` runs 60 times a second with both players' inputs.
3. Each `Fighter` turns input into movement, normals (MUGEN's standard state numbers: 200 = standing x,
   400 = crouching x, 600 = air x...) and specials (from the CMD's `[Statedef -1]`).
4. Attacks use the character's own HitDefs (damage, hit stun, push back, guard flags) and the
   Clsn boxes from the AIR file.
5. The game draws the result and plays sounds and sparks for the match's events.

## Running the tests

```
dotnet test
```

The tests use the real files in `content/`. They cover the file readers and play actual fights
tick by tick - a jab doing 23 damage, blocking, the Kung Fu Palm coming out of a quarter circle,
and two CPUs playing a whole match.

The rollback tests prove the online foundations: two matches fed the same inputs stay identical
every tick for 3000 ticks, restoring a snapshot and replaying lands on the same result, and
correcting a late input by rolling back matches a game that had the input on time.

## The sprite viewer

```
dotnet run --project src/CherryForge.Viewer -- path/to/file.sff
```

With no path it opens Kung Fu Man. Left/Right flips through sprites, Esc quits.

## Look and feel

CherryForge follows the WebCherry brand used across all my apps:

| | |
| --- | --- |
| Background | `#101115` |
| Primary accent | `#E33255` |
| Secondary accent | `#FF5575` |
| Text | `#E8E9EF` |
| Fonts | Space Grotesk (headings), Inter (body), JetBrains Mono (technical) |

The colours live in `src/Shared/BrandColours.cs`. The HUD uses Inter for now.

## What's supported so far

| Feature | Status |
| --- | --- |
| SFF v2 sprites (RLE8, LZ5), linked sprites, palettes | Done |
| SFF v1 (old WinMUGEN characters), RLE5, PNG sprites | Not yet |
| AIR animations, loops, flips, Clsn1/Clsn2 boxes | Done |
| CNS constants (life, speeds, gravity, sizes) | Done |
| CNS states: anim, type, physics, velset, poweradd | Done |
| CNS HitDef, PosAdd, VelSet on `Time = 0` / `AnimElem = N` triggers | Done |
| Full CNS trigger language and other state controllers | Not yet - this is the next big job |
| common1.cns (MUGEN's shared states) | Built-in C# versions of stand, walk, crouch, jump, guard, get hit, fall, get up |
| CMD special moves (motions, double taps, button combos) | Done |
| CMD hold (`/`), any-direction (`$`) and strict-order (`>`) symbols | Not yet |
| Stage normal and parallax elements, tiling, transparency | Done |
| Animated stage elements and BG controllers | Not yet |
| Projectiles, helpers, throws, supers' screen effects | Not yet |
| Character sounds (SND) and music | Not yet - placeholder sound effects for now |
| Stages and characters at resolutions other than 320x240 | Not yet |
