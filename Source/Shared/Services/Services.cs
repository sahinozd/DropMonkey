using System.Reflection;
using System.Text.Json;

using DropMonkey.Gameplay;

namespace DropMonkey.Services;

/// <summary>What the game keeps between sessions: settings, lifetime stats, missions, the
/// chosen skin and today's daily best. Fields added later default to zero in older saves.</summary>
public sealed class SaveData
{
    public int Best { get; set; }
    public string Name { get; set; } = "";
    public bool SoundOn { get; set; } = true;
    public bool VibrateOn { get; set; } = true;
    public string PlayerId { get; set; } = Guid.NewGuid().ToString("N");
    public int Skin { get; set; }

    // Lifetime stats.
    public int Runs { get; set; }
    public double SecondsPlayed { get; set; }
    public int TotalFloors { get; set; }
    public int TotalBananas { get; set; }
    public int GoldenBananas { get; set; }
    public int BestFloors { get; set; }
    public int BestCombo { get; set; }
    public int CloseCalls { get; set; }
    public int PowerUps { get; set; }
    public int Smashes { get; set; }
    public int Fevers { get; set; }

    // The one-time tips already shown, such as the first cracked floor or the first fever.
    public List<string> Hints { get; set; } = [];

    // Missions: the active ones, how many are done, the next tier of each kind and the
    // bananas they paid (which count towards skins).
    public List<Mission> Missions { get; set; } = [];
    public int MissionsDone { get; set; }
    public int[] MissionTiers { get; set; } = [];
    public int BonusBananas { get; set; }

    // The daily drop: the day of the last daily run (UTC, yyyy-MM-dd) and the best score that day.
    public string DailyDay { get; set; } = "";
    public int DailyBest { get; set; }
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

    /// <summary>Fetches the top 100 of all time, or of today's daily drop.</summary>
    /// <param name="playerId">The player's id, to mark their own row.</param>
    /// <param name="daily">True for today's daily drop board.</param>
    /// <returns>The scores, or null when offline.</returns>
    public async Task<ScoreList?> GetTopAsync(string playerId, bool daily = false)
    {
        try
        {
            if (_http == null)
            {
                return null;
            }

            // The player id is a secret token, so it goes in a header, never in the URL.
            using var request = new HttpRequestMessage(HttpMethod.Get, daily ? "api/daily" : "api/scores");
            request.Headers.Add("X-Player-Id", playerId);
            using HttpResponseMessage response = await _http.SendAsync(request);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<ScoreList>(Json) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Sends a finished run, to the all-time board or to a day's daily drop board.</summary>
    /// <param name="day">The daily drop's day (yyyy-MM-dd, UTC), or null for the all-time board.</param>
    /// <returns>The server's answer, or null when offline or rejected.</returns>
    public async Task<SubmitResult?> SubmitAsync(string playerId, string name, int score, float seconds, string? day = null)
    {
        try
        {
            if (_http == null)
            {
                return null;
            }

            using HttpResponseMessage response = day == null
                ? await _http.PostAsJsonAsync("api/scores", new { playerId, name, score, seconds }, Json)
                : await _http.PostAsJsonAsync("api/daily", new { playerId, name, score, seconds, day }, Json);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<SubmitResult>(Json) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

