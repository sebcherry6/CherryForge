using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// A full-window screen (arena select, fight). Update runs 60 times a second.
public interface IScreen
{
    void Update(InputState input);
    void Draw(SpriteBatch batch);
}

public enum GameMode
{
    VsCpu,
    VsHuman,
    Watch,
    Training,  // the Combat Lab: you against a dummy
    Survival   // the Survival Circuit: pick a fighter, the ladder picks the opponents
}
