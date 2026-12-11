# The fighter.json format

Every CherryForge fighter is a folder with one `fighter.json` and its hand-drawn frames:

```
content/fighters/temper/
  fighter.json
  sprites/
    stand-1.png
    stand-2.png
    iron-breaker-1.png
    ...
```

Draw each frame as its own PNG (any size, full colour, transparent background) in Aseprite,
Krita, Photoshop or anything else. `fighter.json` then says how the frames animate, where the
hitboxes are, and what every move does. The game picks up any folder in `content/fighters`
the next time you build.

Comments (`//`) and trailing commas are allowed, so you can leave notes while you work.

## Coordinates

Everything is in pixels, measured from the fighter's position - the point between the feet,
on the floor. **x goes forward** (the way the fighter faces), **y goes down**, so anything above
the floor has a negative y. A box from `[-15, -85]` to `[15, 0]` covers a body 30 wide and 85 tall.

## Drawing size

`localSize` is the screen size the fighter was drawn for. Everything in the file - stats, sprite
axes, boxes, offsets, hit pushes and steps - is in that size's pixels, and the game scales it to fit.

- **Hand-drawn fighters: `[1280, 960]`.** A fighter about 340 pixels tall at this size fills the
  screen the way the others do, and its frames reach the screen at full detail. Use this for every
  CherryForge fighter so they all match.
- **Low-resolution fighters: `[320, 240]`**, for quick sketches and tests.

The fight works the same at any size: a fighter made at 1280x960 with every number four times
bigger fights exactly like the same fighter at 320x240.

The examples below use classic 320x240 numbers because they're shorter to read. At 1280x960,
multiply every distance, speed and box by 4 (a walk speed of 2.4 becomes 9.6).

## The whole file

```jsonc
{
  "format": "cherryforge-fighter",
  "version": 1,
  "name": "Temper",
  "displayName": "Temper",
  "author": "WebCherry",
  "localSize": [1280, 960],

  "stats": { ... },
  "sprites": [ ... ],
  "animations": { ... },
  "moves": { ... },
  "specials": [ ... ]
}
```

## profile

Who the fighter is, shown on the character select screen. Everything is optional.

```jsonc
"profile": {
  "forgeName": "TEMPER",            // the big name on the select screen
  "realName": "Kade Vorhal",
  "style": "Balanced martial arts",
  "bio": "Former Cindrex security officer...",
  "portrait": "portrait.png"        // a painted portrait; leave it out to show the fighter's standing animation
}
```

The fighter's folder name is its id - put the same id in `content/roster.json` to give it its place
on the select screen grid.

## stats

How the fighter moves. Speeds are pixels per tick (60 ticks a second). Anything you leave out
uses a sensible default.

```jsonc
"stats": {
  "life": 1000,
  "power": 3000,          // Forge Meter size - 1000 per bar
  "attack": 100,          // damage dealt, as a percentage
  "defence": 100,         // damage taken is divided by this, as a percentage
  "groundBack": 15,       // body width behind the axis, for pushing
  "groundFront": 16,      // body width in front of the axis
  "height": 60,           // jump higher than this to pass over the opponent
  "walkForward": 2.4,
  "walkBack": -2.2,
  "runForward": 4.6,
  "runBack": [-4.5, -3.8], // the hop back: x and y speed
  "jumpUp": -8.4,
  "jumpForward": 2.5,
  "jumpBack": -2.55,
  "gravity": 0.44,
  "standFriction": 0.85,
  "crouchFriction": 0.82
}
```

## sprites

Every frame image, with its axis - the pixel in the image that sits on the fighter's position
(usually between the feet). Draw all frames with the feet in the same spot and the axis can stay the same.

```jsonc
"sprites": [
  { "name": "stand-1", "file": "sprites/stand-1.png", "axis": [40, 120] },
  { "name": "stand-2", "file": "sprites/stand-2.png", "axis": [40, 120] }
]
```

## animations

Each animation is a list of frames. `ticks` is how long a frame shows (60 = one second).
A frame with `"ticks": -1` holds forever. When the last frame ends, the animation goes back
to `loopStart` (0 = the first frame).

```jsonc
"stand": {
  "loopStart": 0,
  "hurt": [[-15, -85, 15, 0]],          // used by every frame that doesn't list its own
  "frames": [
    { "sprite": "stand-1", "ticks": 10 },
    { "sprite": "stand-2", "ticks": 10, "offset": [0, -1] }
  ]
},
"iron-breaker": {
  "frames": [
    { "sprite": "iron-breaker-1", "ticks": 3, "hurt": [[-15, -85, 15, 0]] },
    { "sprite": "iron-breaker-2", "ticks": 4, "hurt": [[-15, -85, 20, 0]], "hit": [[20, -70, 75, -55]] },
    { "sprite": "iron-breaker-3", "ticks": 8, "hurt": [[-15, -85, 15, 0]] }
  ]
}
```

| Frame key | What it does |
| --- | --- |
| `sprite` | Which image to show. Leave it out for an empty frame. |
| `clean` | A toned-down image shown instead when the player turns gore off. Same size and axis as `sprite`, so the frame's timing and boxes don't change. |
| `ticks` | How long the frame shows. |
| `offset` | Nudges the image `[x, y]` pixels without moving the fighter. |
| `flip` | `"H"`, `"V"` or `"HV"` to mirror the image. |
| `hurt` | Boxes where the fighter can be hit, `[left, top, right, bottom]`. |
| `hit` | Boxes that hit the opponent. They only count while a move's hit is active. |

You don't have to type the boxes. The hitbox editor shows each frame and lets you draw them with
the mouse: `dotnet run --project src/CherryForge.Editor -- content/fighters/<name>`.

### Animation names the engine looks for

The game plays these on its own - walking, jumping, getting hit and so on. A fighter should have
all of them; anything missing falls back to `stand`.

| Group | Names |
| --- | --- |
| Standing | `stand`, `turn`, `stand-to-crouch`, `crouch`, `crouch-to-stand`, `crouch-turn` |
| Moving | `walk-forward`, `walk-back`, `run`, `hop-back` |
| Jumping | `jump-start`, `jump-up`, `jump-forward`, `jump-back`, `land` |
| Blocking | `guard-stand`, `guard-crouch`, `guard-air`, `guard-hit-stand`, `guard-hit-crouch`, `guard-hit-air` |
| Getting hit | `hit-high-light`, `hit-high-medium`, `hit-high-hard`, `hit-low-light`, `hit-low-medium`, `hit-low-hard`, `hit-crouch-light`, `hit-crouch-medium`, `hit-crouch-hard` |
| Knockdowns | `fall`, `bounce`, `lie-down`, `get-up` |
| Meltdowns | `dazed` (swaying on their feet, waiting to be finished off) |
| Ki | `charge` (powering up while Forge + down is held - crouching if it's missing) |
| Round | `intro`, `win`, `lose-time-over`, `taunt` |

Any other name (`iron-breaker`, `execution-protocol`...) is yours to use for moves.

## moves

A move says which animation to play, how the fighter moves during it, and what it hits.

```jsonc
"iron-breaker": {
  "animation": "iron-breaker",
  "stance": "stand",            // stand, crouch or air
  "physics": "stand",           // stand/crouch = slows down on the floor, air = falls, none = keeps its speed
  "velocity": [0, 0],           // speed when the move starts (leave out to keep the current speed)
  "power": 50,                  // Forge Meter gained (or spent, if negative) when it starts
  "hits": [
    {
      "frame": 2,               // switches on when this frame starts, stays on until it connects
      "damage": 90,
      "chip": 5,                // damage when blocked
      "guard": "MA",            // H = block standing, L = block crouching, M = either, A = in the air, "" = unblockable
      "canHit": "MAF",          // what it can hit: H/L/M as above, A = airborne, F = falling, D = lying down
      "pause": [12, 12],        // hit freeze for the attacker and the defender, in ticks
      "height": "high",         // high, low or trip
      "strength": "hard",       // light, medium, hard or up - picks the hit reaction animation
      "hitTime": 17,            // ticks the defender is stunned
      "slideTime": 12,          // ticks the defender slides back
      "groundVelocity": [-6, 0],// defender's push on the ground (negative x = away from the attacker)
      "airVelocity": [-3, -4],  // defender's push if hit in the air
      "knockdown": true,
      "wallBounce": true        // a knockdown that bounces off the edge of the screen, once, back towards you
    }
  ],
  "steps": [
    { "frame": 2, "move": [20, null] },     // jump 20 pixels forward when frame 2 starts
    { "frame": 3, "velocity": [4, null] }   // set the speed; null = leave that part alone
  ]
}
```

A big `move` on one frame is a **teleport** - Flux's Phase Step is `{ "frame": 2, "move": [240, null] }`.
Give that frame `"hurt": []` and nothing can hit the fighter while they're gone.

### Special abilities

A few more keys a move can have, for the things that make a fighter more than their attacks:

```jsonc
"white-heat": {
  ...
  "superPause": 20            // the whole fight freezes this many ticks as the move starts (Forge Arts, Heartfires)
},
"overdrive": {
  ...
  "buff": { "ticks": 360, "speed": 120, "damage": 115, "defence": 100 }   // percentages, 100 = normal
},
"redline": {
  ...
  "counter": { "frames": [2, 2], "move": "redline-strike" }   // hit during these frames = do this move instead
},
"bulwark": {
  ...
  "armour": { "frames": [1, 3], "hits": 1 }   // soaks up one hit on frames 1-3 and keeps going
}
```

| Key | What it does |
| --- | --- |
| `superPause` | Freezes both fighters and the clock, darkens the arena and lights up the fighter using it. Players can still enter inputs during it. |
| `buff` | A boost for `ticks` ticks: `speed` (walking, running, jumping across), `damage` dealt, `defence` (damage taken is divided by it). The fighter glows while it runs. Using the move again restarts it. |
| `finish` | Makes the move a Meltdown's killing blow: `{ "frame": 3, "effect": "shatter", "range": 190 }`. When the move reaches `frame` the loser is destroyed with `effect` - `shatter` (cools and breaks apart), `melt` (sinks into a molten puddle) or `burn` (chars and crumbles into embers). `range` is how far in front of them the fighter is placed when the Meltdown starts. With gore off, the effect becomes a white flash and a fade. |
| `counter` | A counter stance. If an attack lands while the move is on those frames, the fighter takes no damage and goes straight into the counter move. |
| `armour` | While the move is on `frames` (first and last), it soaks up `hits` hits (default 1): they still do their damage, but the fighter doesn't flinch and the move carries on. Any hit after that knocks them out of it as normal, and so does a hit that would KO them. |

### Move names for normals

Normal attacks are found by name, so naming a move like this binds it to a button:

| | x | y | z | a | b | c |
| --- | --- | --- | --- | --- | --- | --- |
| Standing | `stand-x` | `stand-y` | `stand-z` | `stand-a` | `stand-b` | `stand-c` |
| Crouching | `crouch-x` | `crouch-y` | `crouch-z` | `crouch-a` | `crouch-b` | `crouch-c` |
| In the air | `air-x` | `air-y` | `air-z` | `air-a` | `air-b` | `air-c` |

`taunt` plays when start is pressed. Specials, Forge Arts, Heartfires and Meltdowns use any
other name and get their input from `specials`.

Give a fighter all 18. Players have light, medium and heavy punch on x / y / z and the same kicks on
a / b / c, and a button that does nothing feels broken. Light should be quick, heavy slow and
harder-hitting (the tests check heavy out-damages light), and crouching heavy kick is usually a
sweep (`"height": "trip"`).

### Projectiles

A move can fire a projectile on one of its frames. The projectile has its own animation (in the
same file - its frames' `hit` boxes are what hit) and one hit, written like an entry in `hits`:

```jsonc
"stun-round": {
  "animation": "stun-shot", "stance": "stand", "physics": "stand", "velocity": [0, 0],
  "projectile": {
    "frame": 3,                     // fires when this frame of the move starts
    "animation": "stun-round-bolt", // what it looks like in flight (loops)
    "offset": [230, -296],          // where it appears, from the fighter's axis (x forward)
    "velocity": [22, 0],            // pixels per tick, forward is +x
    "life": 110,                    // ticks before it fizzles out
    "hit": { "damage": 45, "guard": "MA", "pause": [8, 10], "strength": "medium", "chip": 5 }
  }
}
```

Each fighter can have one on screen at a time - while it's out, the special that fires it just
doesn't come out. It disappears when it hits, is blocked, meets the other fighter's projectile, flies
off the screen or runs out of `life`. Holding back blocks it like any attack.

A projectile with `"velocity": [0, 0]` stays where it appears - a **trap**. Solder's Spark Mine sits on
the floor in front of him (`"offset": [190, -10]`) for `"life": 300` ticks and trips whoever walks into
it. Anyone near a trap, on either side, can hold back to block it.

### Ki blasts and beams

A projectile doesn't need an animation. Give it `energy` instead and the game draws it as a glow in that
colour, with a `box` (in the fighter's pixels, round where it is, x forward) for what it hits:

```jsonc
"ki-beam": {
  "animation": "ki-beam", "stance": "stand", "physics": "stand", "velocity": [0, 0], "superPause": 14,
  "projectile": {
    "frame": 3, "offset": [210, -300], "velocity": [24, 0], "life": 70,
    "energy": { "colour": [90, 200, 255], "size": 50, "kind": "beam",    // "orb" or "beam"
                "gather": [-11, -194] },  // where it builds up between the hands before it's thrown
    "box": [-70, -50, 70, 50],
    "hits": 6, "every": 5,          // six hits, one every five ticks while it's touching them
    "hit": { "damage": 36, "chip": 6, "guard": "MA", "pause": [3, 5], "strength": "hard", "knockdown": true }
  }
}
```

Set the `offset` to where the palms are on the firing frame, so it comes straight out of the hands.
An `orb` is a ball that flies on its own. A `beam` stays joined to the hands that fired it - it follows
them, and the moment its owner is hit or the move ends, it's gone - and everything from there to its head
is solid, so anyone it passes through stays in it and keeps getting hit. Only the
last of its `hits` knocks them down. When two projectiles meet, each loses one hit - two blasts cancel
out, but a beam pushes straight through a blast and keeps going.

Ki moves cost ki rather than Forge Meter: put `"ki": 1000` (one bar of the four) on the special.

### Cinematics

A Heartfire or a Meltdown can be a `cinematic`: once the Heartfire's first hit lands (or the Meltdown
starts) the fight stops, the camera closes in, the HUD gets out of the way and the two fighters play out a
script, beat by beat. Nobody can do anything until it's over. A Heartfire ends with the victim launched; a
Meltdown ends with its `finish` effect.

```jsonc
"protocol-breach": {
  ...
  "cinematic": {
    "launch": [-14, -15],
    "beats": [
      { "ticks": 29, "attacker": "heavy-punch", "victim": "hit-high-hard", "gap": 95, "damage": 26,
        "fx": ["blackout", "flash", "zoom"], "zoom": 1.35 },
      { "ticks": 14, "attacker": "jump-up", "victim": "fall", "gap": 60, "lift": 300, "attackerLift": 270,
        "glide": 12, "fx": ["speedlines"] },
      ...
    ]
  }
}
```

| Beat key | What it does |
| --- | --- |
| `ticks` | How long the beat lasts. |
| `attacker`, `victim` | Animations to play from the start (leave one out to carry on). The victim's should be standard names - `hit-high-hard`, `fall`, `bounce`, `thrown`, `dazed`. |
| `gap` | How far apart they end up, in the attacker's pixels. The attacker gives ground rather than push the victim through a wall. |
| `lift`, `attackerLift` | How high off the floor each one ends up. |
| `glide` | Ticks to get into place (default 4). |
| `damage` | Taken by the victim as the beat starts. Nothing can KO until the last beat. |
| `fx` | What happens on screen: `flash`, `shake`, `impact` (an inverted frame), `xray` (the screen goes red and a bone cracks), `slam` (a shockwave on the floor), `energy` (an explosion of light), `blood`, `blackout` (the arena drops into darkness), `speedlines`, `zoom`. Purely for show. |
| `zoom` | How close the camera gets (1 = normal). |

`launch` is how the victim's sent flying at the end of a Heartfire, like a hit's velocity.
`tools/add_ki_and_cinematics.py` builds both from a fighter's own moves.

### Throws

`throw` is light punch + light kick together (x + a), and `throw-back` the same while holding back.
A throw move needs a `grab`:

```jsonc
"throw": {
  "animation": "throw", "stance": "stand", "physics": "stand", "velocity": [0, 0],
  "grab": {
    "frame": 2,               // the grab happens when this frame starts
    "range": 260,             // how far it reaches, centre to centre, in the fighter's pixels
    "damage": 110,
    "velocity": [-22, -26],   // how they're thrown, like a hit's velocity (negative x = away from you)
    "behind": false,          // true = over the shoulder, they land behind you
    "escape": true            // false = a command grab: it can't be broken
  }
}
```

Anyone in reach who's on the ground and not being hit or blocking a hit is caught. They're held in
front of the thrower and get 12 ticks to escape (light punch + light kick); then they're thrown and
land like a knockdown. Make the throw animation hold its pulling-in pose for at least that long.

A `grab` works on any move, not just `throw` and `throw-back` - put one on a special and you've got a
**command grab** (Kiln's Kiln Lock). Give it `"escape": false` so it can't be broken, and a bit more
`range` and `damage` than a throw to make up for having to do the motion.
While someone's held they show their `thrown` animation; without one they use a hit reaction.

## specials

Which input does which move. Listed in priority order - put Heartfires first, then enhanced (EX)
specials, then Forge Arts, then everything else, so a long input isn't read as a shorter special
inside it, and an EX's two buttons aren't read as a Forge Art that uses one of them on the same motion.

CherryForge's own fighters use **arrows only** - `D, F` (down, then forward) rather than `D, DF, F` -
so players never have to press two directions at once. Steps only have to happen in order, with
anything allowed in between, so rolling through the diagonal still works.

```jsonc
"specials": [
  { "name": "Execution Protocol", "move": "execution-protocol", "power": 3000,
    "inputs": [ { "command": "D, F, D, F, x", "time": 20 } ] },
  { "name": "Iron Breaker", "move": "iron-breaker",
    "inputs": [ { "command": "D, F, x", "time": 15 } ] },
  { "name": "Dash", "move": "move-100", "inputs": [ { "command": "F, F", "time": 10 } ] }
]
```

| Key | What it does |
| --- | --- |
| `move` | The move to start. `move-100` and `move-105` are the built-in run and hop back. |
| `inputs` | One or more ways to do it. `command` uses the classic fighting-game notation: `D`, `DF`, `F`, `DB`, `B`, `U`, `UF`, `UB` for directions (relative to facing), `a b c x y z s` for buttons, `x+y` for buttons together, and `forge` for the Forge button (put `{ "command": "forge", "time": 1 }` on your Forge Art and Heartfire - the button fires whichever the meter can pay for, so list the Heartfire first). `time` is how many ticks the whole input can take. |
| `power` | Forge Meter needed (1000 = one bar). |
| `air` | `true` if it's done in the air. |
| `meltdown` | `true` for the fighter's Meltdown. It only works in the "STRIKE WHILE IT'S HOT" window after winning the match. |
| `note` | A short line about the move, shown next to it in the move list ("Armoured charge - takes a hit and keeps going"). |
| `enhanced` | `true` for an enhanced (EX) version of a special: same motion with two buttons (`"D, F, x+y"`), `"power": 1000`, and its own move (usually the plain move with more damage, a `superPause` of about 8 for the flash, and an extra effect). List it before the plain version and before any Forge Art on the same motion. If the second button comes a tick or two after the first, the plain special that started is swapped for it. |

With **simple inputs** on (a player setting), Forge + forward / back / down does the first free
special whose motion ends that way, so give each direction's main special its motion's last step
accordingly. The move list works the shortcuts out by itself.

### Combos

`"combos"` lists combos the pause menu's move list suggests:

```jsonc
"combos": [
  { "name": "Low into palm", "steps": ["crouch-a", "Breaker"], "note": "Cancel the low kick into Breaker as it hits" }
]
```

Steps are move names (`crouch-a`), special names (`Breaker`) or `forge` for the Forge button.
