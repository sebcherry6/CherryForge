#nullable enable
using System;
using System.IO;
using System.Text.Json;

namespace CherryForge.Eos;

// The game's Epic Online Services IDs, from eos.json next to the exe (copied from the repo root, where it's
// gitignored - eos.example.json shows the layout). All of it comes from the Developer Portal.
public sealed class EosConfig
{
    public string ProductId { get; set; } = "";
    public string SandboxId { get; set; } = "";
    public string DeploymentId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    public const string FileName = "eos.json";

    public bool Complete =>
        ProductId.Length > 0 && SandboxId.Length > 0 && DeploymentId.Length > 0 && ClientId.Length > 0 && ClientSecret.Length > 0;

    // null (and why) when the file's missing, broken or half filled in
    public static EosConfig? Load(string folder, out string problem)
    {
        problem = "";
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            problem = $"No {FileName} next to the game";
            return null;
        }
        try
        {
            var config = JsonSerializer.Deserialize<EosConfig>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (config is { Complete: true })
                return config;
            problem = $"{FileName} is missing some of its IDs";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            problem = $"Couldn't read {FileName}";
        }
        return null;
    }
}
