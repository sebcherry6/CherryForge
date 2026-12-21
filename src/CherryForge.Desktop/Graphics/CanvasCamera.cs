using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// A perspective camera for the 1280x720 canvas: anything at z = 0 lands on exactly the canvas pixel it would
// in 2D, z below 0 comes out towards you and z above 0 goes back into the screen. The 3D menus, the HUD and
// the fighters on the select screen all use it, so they line up with the 2D text drawn over them.
public static class CanvasCamera
{
    // a narrow lens, so things lean in perspective without bending
    public const float FieldOfView = MathHelper.Pi / 6f;

    // how far the eye sits in front of the canvas
    public static readonly float Distance = CherryForgeGame.CanvasHeight / 2f / MathF.Tan(FieldOfView / 2f);

    private static readonly Vector3 Middle = new(CherryForgeGame.CanvasWidth / 2f, CherryForgeGame.CanvasHeight / 2f, 0f);

    public static readonly Vector3 Eye = Middle - new Vector3(0f, 0f, Distance);

    // y runs down the canvas, so "up" for the camera is -y
    public static readonly Matrix View = Matrix.CreateLookAt(Eye, Middle, new Vector3(0f, -1f, 0f));

    public static readonly Matrix Projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView,
        CherryForgeGame.CanvasWidth / (float)CherryForgeGame.CanvasHeight, 40f, Distance + 4000f);

    // where the canvas sits in the window, read back off the canvas transform (a scale then a shift)
    public static Rectangle AreaOf(Matrix canvasTransform) => new(
        (int)MathF.Round(canvasTransform.M41), (int)MathF.Round(canvasTransform.M42),
        (int)MathF.Round(CherryForgeGame.CanvasWidth * canvasTransform.M11),
        (int)MathF.Round(CherryForgeGame.CanvasHeight * canvasTransform.M22));

    // where a point in front of or behind the canvas lands on it
    public static Vector2 Project(Vector3 point)
    {
        float k = Distance / (Distance + point.Z);
        return new Vector2(Middle.X + (point.X - Middle.X) * k, Middle.Y + (point.Y - Middle.Y) * k);
    }

    // a panel turned about a point: yaw swings its ends towards or away from you, pitch tips its top back
    public static Matrix Tilt(Vector2 pivot, float yaw, float pitch) =>
        Matrix.CreateTranslation(-pivot.X, -pivot.Y, 0f)
        * Matrix.CreateRotationY(yaw)
        * Matrix.CreateRotationX(pitch)
        * Matrix.CreateTranslation(pivot.X, pivot.Y, 0f);
}
