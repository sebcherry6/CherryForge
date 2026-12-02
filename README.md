# CHERRYFORGE

**Forged in fire. Proven in combat.**

*WebCherry presents* CherryForge, a dark, brutal 2D fighting game for PC.

Caldera, 2096. The corporation Cindrex owns the city, its private army and the Heart: a crimson
crystal that can push the human body far past its limits. Every year Cindrex invites ten fighters
to the Forge, an illegal underground tournament. The prize is one wish.

The Forge is really a test of who can survive the Heart, and the winner isn't meant to leave alive.

> CherryForge is in early development. The engine, the fight system and the menus work; the
> fighters below are being drawn now. Until they arrive you fight with a test character.

## The fighters

| Forge name | Fighter | Style |
| --- | --- | --- |
| **TEMPER** | Kade Vorhal, former Cindrex security | Balanced martial arts |
| **ARC** | Tess Okoro, street racer | Fast rushdown |
| **KILN** | Otto Brennan, survived the fire | Heavyweight wall |
| **HAMON** | Sayo Mibu, weapons specialist | Precision blade |
| **GRIND** | Dez Malloy, fallen champion | Brawling boxer |
| **SOLDER** | Ilya Fen, hacker | Traps and tricks |
| **QUENCH** | Silvan Roth, Cindrex's champion | Counter kickboxing |
| **ALLOY** | Maren Holt, ex-soldier | Mixed martial arts |
| **FLUX** | Subject 00 | Unknown |
| **ANVIL** | Abel Dane, Cindrex's experiment | Heavy grappler |

And waiting at the end of the story: **CRUCIBLE**.

## Game modes

| Mode | What it is | Status |
| --- | --- | --- |
| Grudge Match | You against the CPU, or against a friend on the same PC | Playable |
| Combat Lab | Training: practise combos with hitboxes and frame data shown | Coming |
| The Protocol | The story campaign | Prologue playable |
| Survival Circuit | Arcade ladder | Coming |
| Live Fire | Online rooms against other players | Coming |
| The Ladder | Ranked online play and leaderboards | Coming |
| Forge Trials | Tournaments you create and run yourself | Coming |

## Arenas

**The Forge Floor** is the first arena: the tournament's main stage deep inside the Cindrex tower,
with the crimson Heart hanging in its cage over a channel of molten metal. More arenas follow.

## Playing

Press **Enter** on the title, pick a mode from the main menu, choose your fighters, then the arena.
**F11** switches to fullscreen.

On the fighter select screen, in **Grudge Match** you pick your fighter and then your opponent. With
**2 players** you both pick at the same time: P1 with WASD and U (J to go back), P2 with the arrows and
NumPad 4 (NumPad 1 to go back). The whole launch roster is on the grid - fighters that aren't finished
yet are locked.

| | Player 1 | Player 2 | Gamepad |
| --- | --- | --- | --- |
| Move | W A S D | Arrow keys | D-pad or left stick |
| Punches | U I O | NumPad 4 5 6 | X, Y, right bumper |
| Kicks | J K L | NumPad 1 2 3 | A, B, left bumper |
| Forge | H | NumPad 8 | Either trigger |
| Taunt | Space | NumPad 0 | Start |

Hold **back** (away from your opponent) to block, and **down-back** to block low.

During a fight:

| Key | What it does |
| --- | --- |
| P | Pause |
| F5 | Restart the match |
| F1 | Show hitboxes |
| Esc | Back to the menu |

### The Forge Meter

The three bars under your health are the Forge Meter. They fill as you attack, land hits and take
damage. Specials are free, Forge Arts cost one bar and Heartfires cost all three.

When the meter can pay for one, it burns orange and says what's ready. Press **Forge** to fire it:
your Heartfire with a full meter, otherwise your Forge Art. It works in the middle of a combo too -
land a normal, then press Forge. Every fighter also has a motion input for both, if you'd rather.

### Meltdowns

Win the match with a KO and your opponent gets back up, dazed. **STRIKE WHILE IT'S HOT** appears and
you have three seconds to enter your fighter's Meltdown. Miss it and they just drop.

### Settings

On the menu, **G** switches gore on or off. With gore off, the most graphic Meltdown frames are
replaced with clean versions. It only changes what you see, so it's safe to play online against
someone with a different setting.

### Temper (greybox)

Temper is playable as a greybox: a stand-in made of simple shapes, with his real timing, hitboxes
and moves. His hand-drawn frames replace it one at a time. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ ↘ → + punch | Breaker (rushing palm, knocks down) | Free |
| ↓ ↙ ← + punch, or Forge | White Heat (three strikes, Forge Art) | 1 bar |
| ↓ ↙ ← + middle punch | Redline (counter stance: get hit during it and he strikes back) | Free |
| ↓ ↓ + middle punch | Overdrive (faster and 15% more damage for 6 seconds) | Free |
| ↓ ↘ → ↓ ↘ → + punch, or Forge | Protocol Breach (Heartfire) | 3 bars |
| → ↓ → + punch, in the Meltdown window | Tempered (Meltdown) | Free |
| → → / ← ← | Dash / hop back | Free |

### The test character

Kung Fu Man is a sample character from Elecbyte used to test the engine. He'll be removed once
Temper is finished.

| Input (facing right) | Move |
| --- | --- |
| ↓ ↘ → + punch | Kung Fu Palm |
| → ↓ ↘ + punch | Kung Fu Upper |
| ↓ ↙ ← + punch | Kung Fu Blow |
| ↓ ↘ → + kick | Kung Fu Zankou |
| → → / ← ← | Run / hop back |

## Building it yourself

There's no download yet. With the [.NET 10 SDK](https://dotnet.microsoft.com/download) installed,
run this from the project folder:

```
dotnet run --project src/CherryForge.Desktop
```

## Mods

Fighters are a folder of hand-drawn PNG frames plus a `fighter.json`.
[docs/fighter-format.md](docs/fighter-format.md) explains the format, and the hitbox editor lets you
draw each frame's hurt and hit boxes with the mouse instead of typing numbers:

```
dotnet run --project src/CherryForge.Editor -- content/fighters/<your fighter>
```

Arenas are a folder of hand-drawn PNG layers plus an `arena.json` - see
[docs/arena-format.md](docs/arena-format.md).

## Credits

CherryForge is made by WebCherry. Kung Fu Man and two of the test stages are Elecbyte's sample
content, licensed Creative Commons non-commercial, and are only here for testing.
