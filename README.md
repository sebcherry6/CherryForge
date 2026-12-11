<div align="center">

<img src="docs/readme/banner.svg" alt="WebCherry presents CherryForge - Forged in fire. Proven in combat." width="100%">

<br>

![Platform](https://img.shields.io/badge/platform-PC-E33255?style=for-the-badge&labelColor=101115)
![Status](https://img.shields.io/badge/status-early%20development-FF5575?style=for-the-badge&labelColor=101115)
![Made with](https://img.shields.io/badge/made%20with-C%23%20%C2%B7%20MonoGame-E8E9EF?style=for-the-badge&labelColor=101115)

**A dark, brutal, hand-drawn 2D fighting game for PC.**

</div>

<br>

<img src="docs/readme/header-story.svg" alt="The story" width="100%">

> **Caldera, 2096.** The corporation Cindrex owns the city, its private army and the Heart: a crimson
> crystal that can push the human body far past its limits. Every year Cindrex invites ten fighters
> to the Forge, an illegal underground tournament. The prize is one wish.
>
> The Forge is really a test of who can survive the Heart, and the winner isn't meant to leave alive.

The fights happen all over Caldera: **The Forge Floor**, the tournament's main stage deep inside the
Cindrex tower, with the crimson Heart hanging in its cage over a channel of molten metal - and the
rooftop above it, the slag pits, the labs below, the fight clubs and the foundries the city forgot.

> [!NOTE]
> CherryForge is in early development. The engine, the fight system, the menus and the first two
> chapters of the story work. Every fighter now has a body and their own outfit in an inked, dark
> cartoon style, built from placeholder parts while the final artwork is drawn.

<br>

<img src="docs/readme/header-fighters.svg" alt="The fighters" width="100%">

<img src="docs/readme/fighters.svg" alt="The fighters: Temper (Kade Vorhal, balanced martial arts, playable), Arc (Tess Okoro, fast rushdown, playable), Kiln (Otto Brennan, heavyweight wall, playable), Hamon (Sayo Mibu, precision blade, playable), Grind (Dez Malloy, brawling boxer, playable), Solder (Ilya Fen, traps and tricks, playable), Quench (Silvan Roth, counter kickboxing, playable), Alloy (Maren Holt, mixed martial arts, playable), Flux (Subject 00, unknown, playable), Anvil (Abel Dane, heavy grappler, playable). Waiting at the top of the Survival Circuit: Crucible, the boss." width="100%">

<br>

<img src="docs/readme/header-modes.svg" alt="Game modes" width="100%">

<img src="docs/readme/modes.svg" alt="Game modes: Grudge Match (playable), Combat Lab (playable), The Protocol (prologue and chapter 1 playable), Survival Circuit (playable), Live Fire, The Ladder and Forge Trials (coming)." width="100%">

<br>

<img src="docs/readme/header-playing.svg" alt="How to play" width="100%">

Press **Enter** on the title, pick a mode from the main menu, choose your fighters, then the arena.
**F11** switches to fullscreen. On **The Protocol**, Left and Right pick the chapter - every chapter
you finish opens the next one.

In **Grudge Match** you pick your fighter and then your opponent. With **2 players** you both pick at
the same time: P1 with WASD and U (J to go back), P2 with the arrows and NumPad 4 (NumPad 1 to go
back). The whole launch roster is on the grid - fighters that aren't finished yet are locked.

| | Player 1 | Player 2 | Gamepad |
| --- | --- | --- | --- |
| **Move** | W A S D | Arrow keys | D-pad or left stick |
| **Punches** | U I O | NumPad 4 5 6 | X, Y, right bumper |
| **Kicks** | J K L | NumPad 1 2 3 | A, B, left bumper |
| **Forge** | H | NumPad 8 | Either trigger |
| **Taunt** | Space | NumPad 0 | Start |
| **Throw** | U + J | NumPad 4 + NumPad 1 | X + A |

Hold **back** (away from your opponent) to block, and **down-back** to block low.

Every fighter has **three punches** (light, medium, heavy - U I O) and **three kicks** (J K L), and
each one does something different standing, crouching (hold down) and in the air. Light is fast and
safe, heavy is slow and hits hardest - most fighters' crouching heavy kick is a sweep that knocks
them off their feet.

Special moves only use the four directions. **↓ →** means press down, then forward - you never need
to hold two directions at once. Rolling through the corner still works if that's how you play.
In the move list, LP / MP / HP are the three punches and LK / MK / HK the three kicks.

### The move list

Pause (**Esc**, **P** or the pad's Back button) and choose **MOVE LIST** to see everything your
fighter can do: specials, Forge Arts and Heartfire with what they cost, their Meltdown, throws,
blocking, and a few combos to try. Left and Right switch to your opponent's list. Button names are
LP / MP / HP for light, medium and heavy punch and LK / MK / HK for kicks; the keys for them are
at the bottom of the list.

### Throws

Blocking doesn't stop a throw. Get up close and press **light punch + light kick** together to grab
your opponent; hold **back** as well to throw them behind you. You can't throw someone who's in the
air, or who's busy being hit or blocking a hit.

When you're grabbed, press **light punch + light kick** straight away to break free - you have about
a fifth of a second. Too slow and you're on the floor.

Some fighters also have a **command grab**, a special move that grabs - Kiln's **Kiln Lock** is the
first, and Anvil has two. Those can't be broken: the only way out is not to be standing next to them
when it comes. Alloy's **Double Leg** takedown is the exception - it grabs from further away than a
throw, but you can break it like one.

| During a fight | |
| --- | --- |
| **Esc** or **P** | Pause: resume, **move list**, restart or quit |
| **F5** | Restart the match |
| **F1** | Show hitboxes |
| **F4** | Arena lighting on the fighters on or off |

### Ki

Under the Forge Meter is your **ki bar**: four bars of it, in your fighter's own colour. Fighting doesn't
fill it - you have to stop and power up. Hold **↓ + Forge** and your fighter crouches, screams and burns,
and the bar climbs. You can't block while you're doing it, so do it from a distance.

| Input | Move | Ki |
| --- | --- | --- |
| ↓ → + Forge | **Ki Blast** - a ball of ki from both hands | 1 bar |
| ↓ ← → + Forge | **Ki Beam** - a beam that keeps hitting everything in its path, and knocks them down at the end | 3 bars |

Every fighter has both, in their own colour. The ki builds up between your hands before it's thrown, and
a beam pours out of them for as long as you hold the pose - get hit and it cuts off. Two blasts that meet cancel out; a beam goes straight
through a blast. With simple inputs on, **Forge + ↑** fires the biggest one you can pay for, and holding
**Forge + ↓** after the down special powers you up.

### The Forge Meter

The three bars under your health are the Forge Meter. They fill as you attack, land hits and take
damage. Specials are free, **Forge Arts** cost one bar and **Heartfires** cost all three.

When the meter can pay for one, it burns orange and says what's ready. Press **Forge** to fire it:
your Heartfire with a full meter, otherwise your Forge Art. It works in the middle of a combo too -
land a normal, then press Forge. Every fighter also has a motion input for both, if you'd rather.

### Enhanced specials

Do a special with **two punches** instead of one (for example ↓ → + **LP + MP**) and, if you have
a bar of meter, you get its **enhanced** version: a flash, more damage and an extra trick - Temper's
Breaker EX and Arc's Live Wire EX bounce them off the wall, Grind's Body Shop EX finishes with a
knockdown, and Kiln's Bulwark EX shrugs off two hits instead of one. If the second
punch comes a moment late it still counts. The move list shows which specials have one.

### Simple inputs

New to fighting games? Turn **P1 INPUTS** (or **P2 INPUTS**) to **SIMPLE** in the main menu. Then
**Forge + a direction** does your specials without the motions: Forge + forward, Forge + back or
Forge + down. Forge on its own still fires your Forge moves when the meter's ready. The move list
shows each fighter's shortcuts.

### Difficulty

**DIFFICULTY** in the main menu sets how good the CPU is, everywhere it fights - Grudge Match,
Watch and the story:

- **Easy** - slow to react and hardly ever blocks.
- **Normal** - blocks about half the time.
- **Hard** - blocks most things, breaks throws, punishes your misses, knocks you out of the air and
  turns its hits into combos.

Whatever the level, the CPU fights with its fighter's own moves - Kiln throws bricks from range,
Anvil goes for his grabs up close, Flux teleports - and spends a bar on an EX special now and then.

The controls are forgiving too: a button pressed just before your move or hit reaction ends still
comes out the moment you're free.

### Projectiles

Some moves fire something across the screen - Kiln's **Firebrick**, Hamon's **Wind Cut**, Solder's
**Tin Spit** and the Cindrex Enforcers' **Stun Round**.
Block it by holding back, jump it, or duck under it if it's flying high. Each fighter can only have
one on screen at a time, and two that meet in the middle cancel each other out.

### Overheat

Drop below 30% health and you **overheat** until the end of the round: your hits do 15% more damage
and your Forge Meter fills half as fast again. Your health bar runs white-hot so your opponent knows
it. It happens once a round, so don't waste it.

### Wall bounces

Some big hits, like Grind's **Haymaker**, send the opponent flying. If they reach the edge of the
screen they bounce off it and come back towards you - straight into your next attack.

### Traps

Solder's **Spark Mine** stays on the floor in front of him for five seconds. Step on it and it trips
you - jump over it, block it low (down-back) or hit it with a projectile of your own to set it off.
While his mine is down he can't use his Tin Spit.

### Armour

Some of Kiln's and Anvil's moves are **armoured**. Hit him while one is starting and he takes the damage but
doesn't flinch - the move keeps coming. The move list says which moves have it. Most armour only
takes one hit, so two quick hits break through it, and it won't save him from the hit that would
knock him out. Throws and blocking beat it too.

### Heartfires and Meltdowns play out in full

Land a Heartfire and the fight stops. The camera closes in, black bars come down, the arena drops into
darkness and your fighter takes them apart - a string of their own strikes, a launch, an air smash, a slam
into the floor and a point-blank blast of ki - with impact frames, X-ray bone breaks and, with gore on, a
lot of blood. Nobody can do anything until it's over.

Meltdowns are worse. They play out the same way before the finish itself.

### Meltdowns

Win the match with a KO and your opponent gets back up, dazed. **STRIKE WHILE IT'S HOT** appears and
you have three seconds to enter your fighter's Meltdown. Miss it and they just drop.

### Survival Circuit

Pick a fighter and climb. Eight fights, each best of three:

1. **Five opponents** off the roster, in a different order every climb
2. **Your rival** - every fighter has one, and they've got something to say first
3. **Your shadow** - your own fighter, in their other colours, who knows every move you know
4. **Crucible** - the boss. More life than anyone, armour on his heavy attacks, a grab you can't
   break and a ball of the Heart's fire. Nobody has ever got past him

The CPU blocks more the higher you climb, on top of the difficulty setting. Lose and you can
**continue** from the same fight, but it costs half your score. Beat Crucible and you see your
fighter's own ending, then the credits.

Every win scores:

| | Points |
| --- | --- |
| Clearing the stage | 1,000 x the stage number |
| Life left | 2 for every point of health |
| Time left | 20 for every second on the clock |
| Won without losing a round | 2,000 |
| Perfect (not a scratch on you) | 5,000 |
| Finished with a Meltdown | 3,000 |
| Beating Crucible | 10,000 |

Your best score with each fighter, and whether they've cleared the Circuit, shows on the fighter
select screen.

### Endings

Every fighter has their own ending: what they do with the Heart once Crucible is down, and where
they end up after. Some take the wish, some refuse it, and one of them puts their fist through it.

| Fighter | Ending |
| --- | --- |
| Temper | Lights Out |
| Arc | Everybody Out |
| Kiln | The Forty |
| Hamon | The Open Door |
| Grind | Name on the Board |
| Solder | Broadcast |
| Quench | Home |
| Alloy | Open League |
| Flux | Noor |
| Anvil | Homecoming |

Clear the Survival Circuit with a fighter to unlock their ending in **Endings** on the main menu.
You can watch any ending you've unlocked again there, and roll the credits. Locked endings show
only the fighter's shape until you've earned them.

### Arenas

Seven places to fight, every one of them built in 3D - the scenery moves with real depth as the camera
follows the fight, and things in it move on their own:

| Arena | What it's like |
| --- | --- |
| **The Forge Floor** | The tournament's main stage. Molten metal flows down the channel, drop presses hammer, buckets of scrap swing on their chains and the Heart turns in its cage at the back |
| **Cindrex Rooftop** | The top of Cindrex Tower, at night, in the rain, with Caldera dropping away below. Fans spin, the radar turns and the warning lights blink |
| **The Slag Pits** | The open mine at the bottom of the crater. The slag river flows, crane buckets swing over the glowing pools and ash never stops falling |
| **Sub-Level Nine** | The lab under the tower: crimson tanks with things bubbling up through them, a centrifuge spinning and strip lights swaying and flickering on their chains |
| **The Pit** | Grind's old fight club, a cellar with the crowd packed into the stands, rocking and baying, under two bare bulbs swinging on their flex. Smaller than the rest - the walls are closer |
| **The Old Foundry** | The works Cindrex shut down. Cold dawn through the broken windows, dead furnaces still glowing faintly, chains and hooks moving in the draught |
| **The Heart Chamber** | Deep under the Forge, where the Heart hangs in its cage over a channel of molten metal |

Each arena lights the fighters in it. The Heart throws crimson down from above the Forge Floor, the
slag river glows up from under the Slag Pits, dawn comes in from one side of the Old Foundry and the
strip lights in Sub-Level Nine flicker over everyone. The same fighter looks different in every one.

The whole fight is graded dark: harder shadows, a bloodier tint and film grain over the top. The camera
fights too: it leans in when the fighters close up, punches in and tilts on the big hits, rumbles while
someone powers up, and closes in on the loser at a KO. With gore on,
hits draw blood that sprays off, falls and stains the floor for a while.

Pick one before a Grudge Match. The Survival Circuit moves you through all of them: your rival
fights you on their home ground, your shadow waits in the Slag Pits, and Crucible is always on the
Forge Floor.

### Combat Lab

Training mode. Pick your fighter, then the one to use as the dummy. The story-only fighters are
on the grid here too, so you can try the Cindrex Enforcer's Stun Round yourself. There's no clock, nobody can
lose, and health refills a moment after each combo. Hitboxes are on from the start.

| Key | What it does |
| --- | --- |
| **F2** | What the dummy does: stand, crouch, jump, block everything (and break every throw), or fight back |
| **F3** | Keep both Forge Meters full |
| **F1** | Hitboxes on or off |
| **F4** | Arena lighting on the fighters on or off |
| **F5** | Reset positions (your settings stay) |

The panel on the left shows the frame data of the last move you threw, in frames (60 a second):

- **Startup** - the frame it can first hit on
- **Active** - how many frames it can hit for
- **Recovery** - how long until you can move again afterwards
- **On hit / On block** - how many frames sooner you can act than your opponent. **+** means it's
  still your turn, **-** means it's theirs.

Below that is the combo counter: hits and total damage.

### Live Fire (online)

Fight people on other computers. Pick **LIVE FIRE** on the main menu:

- **Quick Match** - finds you a ranked opponent straight away, or waits in a room until someone
  turns up.
- **Host a duel** - a room for two. You get a four-letter code to give your opponent.
- **Host a tournament** - a room for up to eight players, with a bracket.
- **Rooms are** - public rooms show up in everyone's **Open rooms** list; private ones can only be
  joined with the code.
- **Join with a code** - type the four letters your friend gave you.
- **Open rooms** - join any public duel or tournament that has space.
- **Rankings** - your online record and the leaderboard.

In a duel, pick your fighters (the host is player 1 and also picks the arena), press **Enter** to
lock in, and the fight starts when you're both ready. After the fight you're back in the room for a
rematch. During a fight, press **Esc** twice to leave.

#### Rankings

Every online fight adds a win or a loss to your record - duels and tournament fights alike. Quick
Match fights are ranked: they move your rating (everyone starts at 1000). Beating someone rated
above you is worth more than beating someone below you. Leaving a fight early counts as a loss. The
leaderboard ranks everyone by rating.

#### Tournaments

Everyone in a tournament room picks the fighter they want with **Left/Right** - you can change it
between fights. When everyone's in, the host picks the format and starts it:

- **Double elimination** - you're only out after losing twice. Lose once and you drop into the
  losers' bracket; its winner meets the winners' bracket champion in the grand final. If the player
  from the losers' bracket wins that, there's one more fight to decide it.
- **Single elimination** - lose once and you're out.

The seeding is shuffled, and with an odd number of players the top seeds get a bye. Each fight is
called in turn - everyone not in it watches it live. Leaving a fight early, or leaving the room,
counts as a loss. At the end the champion is crowned and the host can start another one.

Fights use rollback netcode, so they stay smooth with a bit of lag: the game guesses what your opponent
pressed and quietly corrects itself when their real input arrives. If the connection gets too slow, the
game waits for them for a moment rather than drifting apart. **F1** during an online fight shows the
connection numbers.

Live Fire runs on Epic Online Services, so it works across stores: whichever store you got
CherryForge from, you can play anyone else who has it. You don't need an Epic account - the game
signs in anonymously the first time. Nobody has to open ports on their router either; if your two
computers can't connect directly, Epic passes the fight through its own servers.

**Your name** on the Live Fire menu sets what other players see. Both players need the same
version of the game.

### Sound and music

Every arena has its own music, and the menus have theirs. **MUSIC** and **SOUND** on the main menu set
how loud each is (Left/Right). Hits come from where they land, left or right, and the music dips under
the big cinematic moments.

All of it is original and made for the game. Want your own? Drop an `.ogg` with the arena's name into
`content/music`, or your own hit sounds and voice lines into a fighter's `sounds` folder - see the notes
in those folders for the names.

### Replays

Every finished fight is saved (outside the story and the Combat Lab), including online fights and
tournament matches. Pick **REPLAYS** on the main menu to watch one again: **Space** pauses, **Right**
steps a frame while paused, and holding **Right** plays it four times as fast. **Delete** removes a
replay. The newest fifty are kept.

#### Playing on your own network

**Network** on the Live Fire menu switches between Epic and a CherryForge room server, for playing
on your own network (or if Epic's ever down). To run a room server:

```
dotnet run --project src/CherryForge.Server
```

It listens on port 5180. Set **Room server** to `http://<that computer's address>:5180` in both
games.

### Settings

On the menu, **G** switches gore on or off. With gore off, the most graphic Meltdown frames are
replaced with clean versions. It only changes what you see, so it's safe to play online against
someone with a different setting.

<details>
<summary><b>Temper's moves</b></summary>

<br>

Temper has his real timing, hitboxes and moves, drawn with placeholder body parts until his final
artwork is finished. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LP | **Breaker** - rushing palm, knocks down | Free |
| ↓ → + LP + MP | **Breaker EX** - harder, further, bounces them off the wall | 1 bar |
| ↓ ← + LP, or Forge | **White Heat** - three strikes (Forge Art) | 1 bar |
| ↓ ← + MP | **Redline** - counter stance: get hit during it and he strikes back | Free |
| ↓ ↓ + MP | **Overdrive** - faster and 15% more damage for 6 seconds | Free |
| ↓ → ↓ → + LP, or Forge | **Protocol Breach** (Heartfire) | 3 bars |
| → ↓ → + LP, in the Meltdown window | **Tempered** (Meltdown) | Free |
| ↓ + HK | Sweep - knocks them down | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Grind's moves</b></summary>

<br>

Dez Malloy fights like the pit champion he was: hooks, body shots and long combinations, with an
overhand that has to be blocked standing. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LP | **Body Shop** - three hooks to the ribs, walking forward | Free |
| ↓ → + LP + MP | **Body Shop EX** - harder hooks, the last one knocks them down | 1 bar |
| ↓ ← + MP | **Haymaker** - slow, huge, knocks down | Free |
| ↓ ↓ + LP | **Ring Rust** - 25% more damage for 8 seconds | Free |
| ↓ → + MP, or Forge | **Knuckle Furnace** - burning hook combination (Forge Art) | 1 bar |
| ↓ → ↓ → + MP, or Forge | **Last Round** (Heartfire) | 3 bars |
| → ← → + MP, in the Meltdown window | **Lights Out** (Meltdown) | Free |
| ↓ + MP | Uppercut - knocks jumping opponents down | Free |
| ↓ + HK | Sweep - knocks them down | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Arc's moves</b></summary>

<br>

Tess Okoro is the fastest fighter in the Forge: quick strikes, a dash punch from across the screen,
a slide that goes under high attacks and a dive kick from the air. She has the least health, so
keep moving. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LP | **Live Wire** - dashes in fist first, almost full screen | Free |
| ↓ → + LP + MP | **Live Wire EX** - further, harder, bounces them off the wall | 1 bar |
| ↓ ← + LK | **Ground Fault** - a slide: low, trips them | Free |
| ↓ ↓ + LK | **Flashover** - axe kick, has to be blocked standing | Free |
| In the air: ↓ → + LK | **Lightning Rod** - dive kick | Free |
| ↓ ← + LP, or Forge | **Overcurrent** - five-hit flurry (Forge Art) | 1 bar |
| ↓ → ↓ → + LK, or Forge | **Blackout** (Heartfire) | 3 bars |
| → ← → + LK, in the Meltdown window | **Grounded** (Meltdown) | Free |
| ↓ + MP | Rising palm - knocks jumping opponents down | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Kiln's moves</b></summary>

<br>

Otto Brennan is slow and enormous, with the most health in the Forge. His big moves are armoured,
he throws molten slag, and up close his grab can't be broken. Make the other fighter come to you.
Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LP | **Firebrick** - a slow lump of molten slag, too low to duck | Free |
| ← ↓ → + LK | **Kiln Lock** - command grab: up close, can't be escaped | Free |
| ↓ ← + MP | **Bulwark** - armoured shoulder charge, knocks down | Free |
| ↓ ← + LP + MP | **Bulwark EX** - soaks up two hits, bounces them off the wall | 1 bar |
| ↓ ↓ + MP | **Stoke** - takes a third less damage and hits harder for 8 seconds | Free |
| ↓ → + MP, or Forge | **Firing Line** - armoured three-hit combination (Forge Art) | 1 bar |
| ↓ → ↓ → + MP, or Forge | **Kiln Door** - armoured charge (Heartfire) | 3 bars |
| → ← → + LP, in the Meltdown window | **Glaze** (Meltdown) | Free |
| MK | Club - two-fisted overhead, armoured as he winds up | Free |
| ↓ + MP | Heave - knocks jumping opponents down | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Hamon's moves</b></summary>

<br>

Sayo Mibu fights with a blade, and it's the longest reach in the Forge: every punch button is a cut.
She can send a cut flying across the screen, parry, and cut jumpers out of the air. Inputs are for
facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LP | **Edge Line** - a lunge that reaches half the screen | Free |
| ↓ → + LP + MP | **Edge Line EX** - further, harder, bounces them off the wall | 1 bar |
| ↓ → + HP | **Wind Cut** - the cut flies across the screen | Free |
| ↓ ← + MP | **Mirror Guard** - parry: get hit as she raises the blade and she cuts back | Free |
| ↓ ↓ + HP | **Crescent** - rising cut, knocks jumpers down | Free |
| ↓ ← + LP, or Forge | **Thousand Folds** - five cuts (Forge Art) | 1 bar |
| ↓ → ↓ → + MP, or Forge | **Final Edge** (Heartfire) | 3 bars |
| → ← → + MP, in the Meltdown window | **Clean Cut** (Meltdown) | Free |
| ↓ + MP | Shin cut - low | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Solder's moves</b></summary>

<br>

Ilya Fen doesn't fight fair. He leaves mines on the floor, spits molten tin and whips your feet out
from under you with his soldering lance. Keep him guessing where to stand. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ ↓ + LP | **Spark Mine** - leaves a mine on the floor for 5 seconds: low, trips | Free |
| ↓ → + LP | **Tin Spit** - molten tin, fast but only flies about half the screen | Free |
| ↓ → + LP + MP | **Tin Spit EX** - bigger, further, knocks them down | 1 bar |
| ↓ ← + LK | **Tripwire** - long low whip with the lance, trips them | Free |
| ↓ ← + LP, or Forge | **Flashpoint** - lance combination, bounces them off the wall (Forge Art) | 1 bar |
| ↓ → ↓ → + LP, or Forge | **Meltwork** (Heartfire) | 3 bars |
| → ← → + LP, in the Meltdown window | **Cold Joint** (Meltdown) | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Quench's moves</b></summary>

<br>

Silvan Roth waits for you to commit, then makes you pay. Long legs, a push kick that shoves you across
the screen, and a counter that turns your attack into a spinning kick. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LK | **Steam Kick** - push kick, drives them back across the screen | Free |
| ↓ → + LK + MK | **Steam Kick EX** - harder, knocks them down off the wall | 1 bar |
| ↓ ← + MK | **Cold Snap** - counter: hit him while he dares you and he spins and kicks | Free |
| ↓ ↓ + HK | **Rising Heel** - kick straight up, knocks jumpers down | Free |
| ↓ ← + LK, or Forge | **Flash Freeze** - kick combination (Forge Art) | 1 bar |
| ↓ → ↓ → + HK, or Forge | **Hard Water** (Heartfire) | 3 bars |
| → ← → + HK, in the Meltdown window | **Quenched** (Meltdown) | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Alloy's moves</b></summary>

<br>

Maren Holt is good at everything and great at putting you on the floor: a takedown from range, a
leaping punch over your guard, and leg kicks that make you crouch. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LK | **Double Leg** - takedown, reaches further than a throw, can be broken like one | Free |
| ↓ ← + MK | **Leg Kick** - low chopping kick | Free |
| ↓ ↓ + HP | **Superman Punch** - hops in and punches down, only blocks standing | Free |
| ↓ ↓ + MP + HP | **Superman Punch EX** - further, harder, bounces them off the wall | 1 bar |
| ↓ ← + LP, or Forge | **Ground Game** - strikes into an uppercut (Forge Art) | 1 bar |
| ↓ → ↓ → + MP, or Forge | **Title Shot** (Heartfire) | 3 bars |
| → ← → + LK, in the Meltdown window | **Tap Out** (Meltdown) | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Flux's moves</b></summary>

<br>

Subject 00 was the first person ever tested on the Heart. Nobody knows what's left of them. They
throw shards of it, vanish and reappear somewhere else, and can push themselves faster than anyone
should move. While they're vanished nothing can hit them. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + LP | **Heart Shard** - a splinter of the Heart across the screen | Free |
| ↓ → + LP + MP | **Heart Shard EX** - faster, harder, knocks them down | 1 bar |
| ↓ → + LK | **Phase Step** - vanishes and reappears a long way forward, even through them | Free |
| ↓ ← + LK | **Phase Back** - vanishes and reappears a long way back | Free |
| ↓ ↓ + MP | **Overclock** - a quarter faster and hits harder for 5 seconds | Free |
| ↓ ← + LP, or Forge | **Arrhythmia** - vanishes in front of them and strikes (Forge Art) | 1 bar |
| ↓ → ↓ → + HP, or Forge | **Flatline** (Heartfire) | 3 bars |
| → ← → + LP, in the Meltdown window | **Feedback** (Meltdown) | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<details>
<summary><b>Anvil's moves</b></summary>

<br>

Abel Dane is the biggest fighter in the Forge and he wants to get his hands on you. Two grabs that
can't be broken, an armoured shoulder block, and a Heartfire that's a grab too. The slowest walk in
the game - make him come to you. Inputs are for facing right.

| Input | Move | Forge Meter |
| --- | --- | --- |
| ↓ → + HP | **Forge Press** - command grab: lifts and slams, can't be escaped | Free |
| ↓ ← + LK | **Hammerlock** - command grab: throws them behind him, can't be escaped | Free |
| ↓ ↓ + MP | **Shoulder Block** - armoured charge, knocks them flat | Free |
| ↓ ↓ + LP + MP | **Shoulder Block EX** - soaks up two hits, bounces them off the wall | 1 bar |
| ↓ ← + MP, or Forge | **Strike the Anvil** - armoured double hammer (Forge Art) | 1 bar |
| ↓ → ↓ → + LK, or Forge | **Final Weld** - a grab that can't be escaped (Heartfire) | 3 bars |
| → ← → + HP, in the Meltdown window | **Cast Iron** (Meltdown) | Free |
| → → / ← ← | Dash / hop back | Free |

</details>

<br>

<img src="docs/readme/header-build.svg" alt="Build it yourself" width="100%">

There's no download yet. With the [.NET 10 SDK](https://dotnet.microsoft.com/download) installed,
run this from the project folder:

```
dotnet run --project src/CherryForge.Desktop
```

<br>

<img src="docs/readme/header-mods.svg" alt="Mods" width="100%">

**Fighters** are a folder of hand-drawn PNG frames plus a `fighter.json`.
[docs/fighter-format.md](docs/fighter-format.md) explains the format, and the hitbox editor lets you
draw each frame's hurt and hit boxes with the mouse instead of typing numbers:

```
dotnet run --project src/CherryForge.Editor -- content/fighters/<your fighter>
```

Instead of drawing every frame, a fighter can be drawn as **body parts on a skeleton**: a head, a
torso, arms, hands, legs and feet, each drawn once. A script poses them into every frame of every
move, and any frame that needs more punch can be swapped for a hand-drawn one. See
[docs/rig-format.md](docs/rig-format.md).

**Arenas** are an `arena.json` - either a folder of hand-drawn PNG layers, or a 3D set built from boxes,
cylinders and planes that can spin, swing and bob - see [docs/arena-format.md](docs/arena-format.md). Any picture can be an **image recipe** - a few lines of JSON the game turns into a texture the
first time it runs ([docs/recipe-format.md](docs/recipe-format.md)). **Story chapters** are written in
`content/story/story.json` - see [docs/story-format.md](docs/story-format.md).

<br>

<img src="docs/readme/header-credits.svg" alt="Credits" width="100%">

CherryForge is made by **WebCherry**. Every fighter, arena, painting and sound in it is original
WebCherry work. The fonts are Inter (SIL Open Font License), the typeface of the WebCherry brand.

<br>

<img src="docs/readme/footer.svg" alt="WebCherry - CherryForge. Everything burns. Legends don't." width="100%">
