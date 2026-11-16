namespace CherryForge.Core.Tests;

// The content folder gets copied next to the test dll on build (see the .csproj).
internal static class TestContent
{
    public static string PathTo(params string[] parts) =>
        Path.Combine(new[] { AppContext.BaseDirectory, "content" }.Concat(parts).ToArray());
}
