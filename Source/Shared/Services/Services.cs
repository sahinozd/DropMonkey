using System.Reflection;
using System.Text.Json;


namespace DropMonkey.Services;

/// <summary>What the game keeps between sessions.</summary>
public sealed class SaveData
{
    public int Best { get; set; }
    public string Name { get; set; } = "";
    public bool SoundOn { get; set; } = true;
    public string PlayerId { get; set; } = Guid.NewGuid().ToString("N");
}

/// <summary>Loads and saves <see cref="SaveData"/> as JSON in the app's local data folder.</summary>
public static class SaveStore
{
    private static readonly string Path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DropMonkey", "save.json");

    /// <summary>Reads the save, or returns defaults when there is none or it cannot be read.</summary>
    /// <returns>The saved data.</returns>
    public static SaveData Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<SaveData>(File.ReadAllText(Path)) ?? new() : new();
        }
        catch (Exception)
        {
            return new();
        }
    }

    /// <summary>Writes the save; failures are ignored so a full disk never stops play.</summary>
    /// <param name="data">The data to keep.</param>
    public static void Save(SaveData data)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllText(Path, JsonSerializer.Serialize(data));
        }
        catch (Exception)
        {
        }
    }
}

/// <summary>One row of the global scoreboard.</summary>
public sealed record ScoreEntry(int Rank, string Name, int Score, bool Me);

/// <summary>The top scores, and the player's own rank when they have one.</summary>
public sealed record ScoreList(List<ScoreEntry> Top, int? MyRank);

/// <summary>Result of submitting a score.</summary>
public sealed record SubmitResult(bool Accepted, int? Rank, int Best);

/// <summary>
/// Talks to the scoreboard API in Server/. The base URL is baked in at build time from
/// Resources/Identity.props; without one, the game simply keeps scores locally.
/// </summary>
public sealed class ScoreboardClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient? _http;

    /// <summary>Creates a client for the configured URL, or a disabled client.</summary>
    /// <param name="baseUrl">API base URL; null reads the build-time setting.</param>
    public ScoreboardClient(string? baseUrl = null)
    {
        baseUrl ??= typeof(ScoreboardClient).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "ScoreboardUrl")?.Value;
        if (Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out Uri? uri))
        {
            _http = new HttpClient { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(8) };
        }
    }

    /// <summary>True when a scoreboard URL is configured.</summary>
    public bool Enabled => _http != null;

    /// <summary>Fetches the top 100.</summary>
    /// <param name="playerId">The player's id, to mark their own row.</param>
    /// <returns>The scores, or null when offline.</returns>
    public async Task<ScoreList?> GetTopAsync(string playerId)
    {
        try
        {
            if (_http == null)
            {
                return null;
            }

            // The player id is a secret token, so it goes in a header, never in the URL.
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/scores");
            request.Headers.Add("X-Player-Id", playerId);
            using HttpResponseMessage response = await _http.SendAsync(request);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<ScoreList>(Json) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Sends a finished run.</summary>
    /// <returns>The server's answer, or null when offline or rejected.</returns>
    public async Task<SubmitResult?> SubmitAsync(string playerId, string name, int score, float seconds)
    {
        try
        {
            if (_http == null)
            {
                return null;
            }

            using HttpResponseMessage response = await _http.PostAsJsonAsync("api/scores", new { playerId, name, score, seconds }, Json);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<SubmitResult>(Json) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

