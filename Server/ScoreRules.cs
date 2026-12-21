using System.Text.RegularExpressions;

namespace DropMonkey.Scoreboard;

/// <summary>Validation shared by the API and its tests. Cheap plausibility checks, not real anti-cheat.</summary>
public static partial class ScoreRules
{
    public const int TopCount = 100;
    public const int MaxScore = 100_000;
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5);

    /// <summary>Checks a display name: 1-16 letters, digits, spaces, dashes or underscores.</summary>
    /// <param name="name">Name as sent by the client.</param>
    /// <returns>True when the name is acceptable.</returns>
    public static bool IsValidName(string? name) => name != null && NamePattern().IsMatch(name);

    /// <summary>Checks a player id: the 32 hex digits of a GUID.</summary>
    /// <param name="playerId">Player id as sent by the client.</param>
    /// <returns>True when the id has the right shape.</returns>
    public static bool IsValidPlayerId(string? playerId) => playerId != null && PlayerIdPattern().IsMatch(playerId);

    /// <summary>
    /// Rejects scores no real run could reach in the time it took. Floors arrive at most about
    /// two per second and each banana is worth at most 8 points, so 25 points a second is generous.
    /// </summary>
    /// <param name="score">Reported score.</param>
    /// <param name="seconds">Reported run length.</param>
    /// <returns>True when the score is plausible.</returns>
    public static bool IsPlausible(int score, double seconds) =>
        score > 0 && score <= MaxScore && seconds is > 0 and < 86_400 && score <= 10 + (seconds * 25);

    [GeneratedRegex("^[A-Za-z0-9_-][A-Za-z0-9 _-]{0,15}$")]
    private static partial Regex NamePattern();

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex PlayerIdPattern();
}
