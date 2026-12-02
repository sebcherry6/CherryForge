# The story.json format

The Protocol lives in `content/story/`: a `story.json` and the scene illustrations it uses.

```jsonc
{
  "title": "THE PROTOCOL",
  "tagline": "Everything burns. Legends don't.",
  "chapters": [
    {
      "id": "prologue",
      "title": "PROLOGUE",             // the big title card when the chapter starts
      "subtitle": "Sub-level nine",
      "fighter": "temper",              // who the player fights as (a folder in content/fighters)
      "steps": [ ... ]                  // scenes and fights, in order
    }
  ]
}
```

## Scenes

A list of panels shown one after another. Each panel is a picture with a line typed out underneath.
Leave out `speaker` for narration. Panels that share a picture keep it on screen and just change the words.

```jsonc
{ "scene": [
  { "image": "scenes/lab.jpg", "text": "Cindrex Tower, sub-level nine." },
  { "image": "scenes/lab.jpg", "speaker": "DR. ILSE MOREAU", "text": "You shouldn't be down here, officer." }
] }
```

Paint scene pictures at **1280x720**. They fill the screen and push in slowly; the bottom third gets
darkened for the text, so keep important things out of it.

Save paintings as **JPEG** (quality 90 is plenty) - a 1280x720 painting is about 200 KB as a JPEG and
over 1 MB as a PNG. Use PNG only for pictures with hard edges or transparency.

## Fights

```jsonc
{ "fight": { "title": "ENFORCER CAPTAIN", "arena": "forge-floor", "opponent": "cindrex-enforcer", "palette": 2, "cpu": 0.55 } }
```

| Key | What it does |
| --- | --- |
| `opponent` | Who you fight (a folder in content/fighters). |
| `opponents` | A list instead makes it a **gauntlet**: they come one at a time, one round each, and your health carries over. |
| `topUp` | Health given back between gauntlet opponents (default 150). |
| `arena` | Arena folder name. |
| `rounds` | Rounds to win (default 1). |
| `cpu` | How often the CPU blocks, 0 to 1 (default 0.45). Lower for early fights. |
| `palette` | The opponent's colours; 2 = their alternative colours (a captain, a rival). |
| `title` | Shown over the fight. A gauntlet adds "1 / 3". |

Lose a fight and you can try it again; a gauntlet starts again from the first opponent.
Story fights have no Meltdowns.

Fighters that only appear in the story (Cindrex Enforcers) set `"npc": true` in their profile, which
keeps them off the character select screen.
