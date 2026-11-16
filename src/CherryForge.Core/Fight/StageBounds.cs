using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Fight;

// The stage values the simulation uses (start positions, walls, camera limits), in fixed-point.
// StageDefinition keeps them as read from the .def; this is converted once per match.
internal sealed record StageBounds(
    Fix P1Start,
    Fix P2Start,
    Fix Left,
    Fix Right,
    Fix ScreenLeft,
    Fix ScreenRight,
    Fix CameraLeft,
    Fix CameraRight,
    Fix CameraHigh,
    Fix VerticalFollow)
{
    public static StageBounds From(StageDefinition stage) => new(
        Fix.FromFloat(stage.P1StartX),
        Fix.FromFloat(stage.P2StartX),
        Fix.FromFloat(stage.LeftBound),
        Fix.FromFloat(stage.RightBound),
        Fix.FromFloat(stage.ScreenLeft),
        Fix.FromFloat(stage.ScreenRight),
        Fix.FromFloat(stage.CameraBoundLeft),
        Fix.FromFloat(stage.CameraBoundRight),
        Fix.FromFloat(stage.CameraBoundHigh),
        Fix.FromFloat(stage.VerticalFollow));
}
