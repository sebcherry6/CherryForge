using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// A full-window screen (arena select, fight). Update runs 60 times a second.
public interface IScreen
{
    void Update(InputState input);
    void Draw(SpriteBatch batch);
}

// A screen with its own music. Every other screen gets the menu theme.
public interface IHasMusic
{
    // the track's name in content/music (without .ogg), or null for silence
    string? Music { get; }

    bool MusicLoops => true;
}

public enum GameMode
{
    VsCpu,
    VsHuman,
    Watch,
    Training,  // the Combat Lab: you against a dummy
    Survival   // the Survival Circuit: pick a fighter, the ladder picks the opponents
}
