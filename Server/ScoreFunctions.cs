using Azure;
using Azure.Data.Tables;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace DropMonkey.Scoreboard;

/// <summary>One row per player, holding their best score.</summary>
public sealed class PlayerScore : ITableEntity
{
    public string PartitionKey { get; set; } = "players";
    public string RowKey { get; set; } = "";
    public string Name { get; set; } = "";
    public int Score { get; set; }
    public DateTimeOffset LastSubmit { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
}

public sealed record SubmitRequest(string? PlayerId, string? Name, int Score, double Seconds);

/// <summary>
/// GET  /api/scores?player={id}  the world top 100, with the caller's own row marked.
/// POST /api/scores               a finished run; keeps each player's best.
/// </summary>
public sealed class ScoreFunctions(TableClient table)
{
    private static List<PlayerScore>? _cache;
    private static DateTimeOffset _cacheTime;

    [Function("GetScores")]
    public async Task<IActionResult> Get([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "scores")] HttpRequest request)
    {
        string? me = request.Query["player"];
        List<PlayerScore> ranked = await RankedAsync();
        var top = ranked.Take(ScoreRules.TopCount).Select((p, i) => new { rank = i + 1, name = p.Name, score = p.Score, me = p.RowKey == me }).ToList();
        int index = ranked.FindIndex(p => p.RowKey == me);
        return new OkObjectResult(new { top, myRank = index >= 0 ? index + 1 : (int?)null });
    }

    [Function("SubmitScore")]
    public async Task<IActionResult> Submit([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "scores")] HttpRequest request)
    {
        SubmitRequest? body;
        try
        {
            body = await request.ReadFromJsonAsync<SubmitRequest>();
        }
        catch (Exception)
        {
            return new BadRequestResult();
        }

        string name = body?.Name?.Trim() ?? "";
        if (body == null || !ScoreRules.IsValidPlayerId(body.PlayerId) || !ScoreRules.IsValidName(name) || !ScoreRules.IsPlausible(body.Score, body.Seconds))
        {
            return new OkObjectResult(new { accepted = false, rank = (int?)null, best = 0 });
        }

        await table.CreateIfNotExistsAsync();
        NullableResponse<PlayerScore> existing = await table.GetEntityIfExistsAsync<PlayerScore>("players", body.PlayerId!);
        PlayerScore row = existing.HasValue ? existing.Value! : new PlayerScore { RowKey = body.PlayerId! };
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now - row.LastSubmit < ScoreRules.MinInterval)
        {
            return new ObjectResult(new { accepted = false, rank = (int?)null, best = row.Score }) { StatusCode = StatusCodes.Status429TooManyRequests };
        }

        row.Name = name;
        row.Score = Math.Max(row.Score, body.Score);
        row.LastSubmit = now;
        await table.UpsertEntityAsync(row, TableUpdateMode.Replace);
        _cache = null;

        List<PlayerScore> ranked = await RankedAsync();
        int index = ranked.FindIndex(p => p.RowKey == row.RowKey);
        int? rank = index >= 0 && index < ScoreRules.TopCount ? index + 1 : null;
        return new OkObjectResult(new { accepted = true, rank, best = row.Score });
    }

    private async Task<List<PlayerScore>> RankedAsync()
    {
        if (_cache != null && DateTimeOffset.UtcNow - _cacheTime < TimeSpan.FromSeconds(30))
        {
            return _cache;
        }

        await table.CreateIfNotExistsAsync();
        var all = new List<PlayerScore>();
        await foreach (PlayerScore p in table.QueryAsync<PlayerScore>(p => p.PartitionKey == "players"))
        {
            all.Add(p);
        }

        _cache = [.. all.OrderByDescending(p => p.Score).ThenBy(p => p.LastSubmit)];
        _cacheTime = DateTimeOffset.UtcNow;
        return _cache;
    }
}
