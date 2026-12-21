# World Scoreboard

The world top 100 runs on Cloudflare's free plan. It costs nothing, and it never
goes to sleep. This guide explains how it works, how it is secured, and how to
deploy and run it.

## Background

The 2014 game posted scores to Azure Mobile Services
(`dropmonkeyscore.azure-mobile.net`). Microsoft retired that service in 2016, so
the old endpoint is gone. The new scoreboard keeps the same idea: a name and a
best score per player, with a public top 100.

## Architecture

```text
 Game (Windows / Android)                    Cloudflare (free plan)
┌──────────────────────────┐   HTTPS   ┌────────────────────────────────────────┐
│ ScoreboardClient         │ ────────► │ Worker "dropmonkey-scores"             │
│  GET  /api/scores        │           │  1. route + method check               │
│  POST /api/scores        │ ◄──────── │  2. per-IP rate limit (binding)        │
│  GET  /api/daily         │   JSON    │  3. validate input (src/rules.ts)      │
│  POST /api/daily         │           │  4. hash player id (SHA-256)           │
│  X-Player-Id header      │           │  5. parameterized SQL ──► D1 (SQLite)  │
└──────────────────────────┘           └────────────────────────────────────────┘
```

| Part | File | Role |
| --- | --- | --- |
| Game client | [Services.cs](../Source/Shared/Services/Services.cs) (`ScoreboardClient`) | Sends finished runs and loads the top 100. Times out after 8 seconds and never blocks play. |
| Worker | [Server/src/index.ts](../Server/src/index.ts) | The HTTP API: routing, rate limits, SQL and responses |
| Rules | [Server/src/rules.ts](../Server/src/rules.ts) | Input validation and player id hashing, written as pure functions |
| Database schema | [Server/migrations](../Server/migrations) | The D1 table and its ranking index |
| Config | [Server/wrangler.toml](../Server/wrangler.toml) | Worker name, D1 binding and rate limit rules |
| Tests | [Server/test](../Server/test) | Run the real SQL and schema on Node's built-in SQLite |

The scoreboard URL is compiled into the game from `ScoreboardUrl` in
[Resources/Identity.props](../Resources/Identity.props). If it is empty, the game
hides the world board and keeps scores on the device only.

## How It Works

### Player Identity

There are no accounts. On first launch the game creates a random 128-bit id
(`Guid.NewGuid()`) and keeps it in its local save file. The id works as a
**secret token**: whoever has it can update that player's score.

- The game sends the id in the `X-Player-Id` header on reads and in the JSON
  body on writes. It never puts the id in a URL, because URLs end up in logs.
- The Worker stores only the **SHA-256 hash** of the id. Someone who got hold of
  the database still couldn't submit scores as another player. An unsalted hash
  is safe here because the id is random, not a password that could be guessed.
- Responses never contain ids or hashes. Your own row is marked with a computed
  `me` flag.

Uninstalling the game or clearing its data creates a new id, so the player
starts fresh on the board.

### Data Model

One table holds one row per player:

| Column | Type | Meaning |
| --- | --- | --- |
| `id_hash` | TEXT, primary key | SHA-256 of the player id |
| `name` | TEXT | Display name (the latest one sent) |
| `score` | INTEGER | Best score so far |
| `updated_at` | INTEGER | Time the best score was set, in ms. Breaks ties: whoever got there first ranks higher. |
| `last_submit` | INTEGER | Time of the last accepted submission, used for throttling |

The `players_rank` index on `(score DESC, updated_at ASC)` serves both the top
100 query and the rank calculation.

### Reading the Board: `GET /api/scores`

1. A per-IP rate limit allows 60 reads a minute.
2. `SELECT name, score … ORDER BY score DESC, updated_at ASC LIMIT 100` loads the top 100.
3. If a valid `X-Player-Id` header is present, the Worker looks up that player's
   row and works out their rank. The rank is the number of players with a higher
   score, or the same score set earlier, plus one.

The response looks like this:

```json
{ "top": [{ "rank": 1, "name": "Sahin", "score": 130, "me": true }], "myRank": 1 }
```

### Submitting a Run: `POST /api/scores`

The request body is `{ "playerId", "name", "score", "seconds" }`.

1. A per-IP rate limit allows 12 submissions a minute (a daily drop run sends two).
2. The request must use `Content-Type: application/json` and be at most 1 KB of valid JSON.
3. `parseSubmission` checks every field. A request that fails the checks gets
   `accepted: false` and nothing is stored.
4. A single **atomic** SQL statement stores the run (`INSERT … ON CONFLICT DO UPDATE … WHERE … RETURNING`):
   - A new player gets a new row.
   - An existing player keeps the higher of their old and new score. The tie-break
     time only changes when the score improves.
   - The update only happens if the player's last accepted submission was at least
     5 seconds ago. Otherwise no row comes back and the Worker answers `429`.

   Doing all of this in one statement means two requests at the same moment
   can't overwrite each other or get around the throttle.
5. The Worker returns `{ accepted, rank, best }`. `rank` is null when the player is outside the top 100.

The game shows the result on the game over screen, for example "World rank #7"
or "World board unreachable - score kept locally".

### The Daily Drop: `GET` and `POST /api/daily`

Every day the game lays out the same fall for everyone: the run's random seed is
the UTC date (for example `20261221`). The daily board works like the all-time
board, with these differences:

- Scores live in the `daily_scores` table, one row per player per UTC day
  (`PRIMARY KEY (day, id_hash)`), added by migration `0002`.
- `GET /api/daily` serves the top 100 for the server's current UTC day and adds
  `"day": "yyyy-MM-dd"` to the response.
- `POST /api/daily` takes the same body plus `"day"`. The day must be today or
  yesterday (UTC), so a run that started just before midnight still counts. Any
  other day gets `accepted: false`.
- The 5-second throttle is per player per day.
- Each daily submission also deletes days older than a week, so the table stays small.

The game sends a daily run to both boards: the daily one, and the all-time one
like any other run.

## Security

| Threat | Protection |
| --- | --- |
| SQL injection | Every query uses bound parameters (`?1`, `?2` and so on). No user input is ever pasted into SQL. |
| Script injection or junk names | Names must match `^[A-Za-z0-9_-][A-Za-z0-9 _-]{0,15}$`. The game only draws ASCII text anyway. |
| Taking over another player's entry | Player ids are random 128-bit secrets. They are never returned in responses and stored only as hashes. |
| Spam and quota draining | Per-IP rate limits (12 writes and 60 reads a minute), a 5-second throttle per player, and a 1 KB body limit |
| Impossible scores | A score must be a whole number from 1 to 100,000, and at most 50 + 60 × the run's seconds. A run lasts under a day. Banana fever, diving and banana rain allow short bursts of much faster scoring, so the limit is looser than before. |
| Leaking details through errors | Errors are logged in Cloudflare and the client only sees `internal error`. |
| Use from other websites | No CORS headers are sent, so browsers block other sites' pages from reading the API. Responses also send `nosniff` and `no-store`. |
| Surprise bills | The Workers free plan can't charge you. If the daily limits run out, requests fail until the next day. |

**What it doesn't stop:** the game is open source, so a determined player can
script a believable request. For example, they could claim a score of 2,000
after a 90-second run. Real anti-cheat would need the server to replay each
run, which is far more than a hobby leaderboard needs. Instead, watch the board
and moderate it (see [Running It](#running-it) below).

Rate limits are counted separately in each Cloudflare location and are
approximate. That is fine for stopping abuse, but they aren't exact quotas.

## Free Plan Limits

| Resource | Free allowance | Drop Monkey's use |
| --- | --- | --- |
| Worker requests | 100,000 a day | Opening the board is 1 request and finishing a run is 1. 1,000 players a day use about 2%. |
| D1 rows read | 5 million a day | A board load reads about 100 rows, plus a few for your rank. |
| D1 rows written | 100,000 a day | 1 per accepted run |
| D1 storage | 5 GB | About 100 bytes per player |

## Deploy

You need [Node.js](https://nodejs.org/) 22.18 or newer and a free Cloudflare
account.

```powershell
./Server/deploy.ps1
```

The script:

1. Installs the pinned tools with `npm ci`.
2. Signs you in to Cloudflare in your browser, the first time only.
3. On first run, creates the `dropmonkey-scores` D1 database and writes its id
   into `wrangler.toml`. Commit that change: the id isn't a secret.
4. Applies the database migrations.
5. Deploys the Worker and prints its URL, for example
   `https://dropmonkey-scores.<your-subdomain>.workers.dev`.

Then point the game at the URL in Identity.props:

```xml
<ScoreboardUrl>https://dropmonkey-scores.your-subdomain.workers.dev</ScoreboardUrl>
```

The URL is public by design, so it is committed and the release workflow builds
with it.

### Automatic Deploys (Optional)

The `Scoreboard server` job in the [workflow](../.github/workflows/build-release.yml)
typechecks and tests the Worker on every push. To deploy automatically from
`main` as well, add these two repository secrets:

- `CLOUDFLARE_API_TOKEN`: a token made from the *Edit Cloudflare Workers*
  template, with *D1: Edit* permission added.
- `CLOUDFLARE_ACCOUNT_ID`: your Cloudflare account id.

## Local Development

```powershell
cd Server
npm ci
npm test                 # unit and API tests against real SQLite
npm run typecheck
npx wrangler d1 migrations apply dropmonkey-scores --local
npm run dev              # serves http://localhost:8787 with a local D1
```

To point the game at the local server:

```powershell
dotnet run --project .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj -p:ScoreboardUrl=http://localhost:8787
```

To change the schema, add a new numbered file to `Server/migrations` rather than
editing an applied one. Then run `npm run migrate`.

## Running It

Logs are in the Cloudflare dashboard under **Workers & Pages >
dropmonkey-scores > Logs**.

All the commands below run from `Server/`. To look at the board:

```powershell
npx wrangler d1 execute dropmonkey-scores --remote --command "SELECT name, score FROM players ORDER BY score DESC LIMIT 20"
```

To remove a cheater or an offensive name:

```powershell
npx wrangler d1 execute dropmonkey-scores --remote --command "DELETE FROM players WHERE name = 'BadName'"
```

To take a backup:

```powershell
npx wrangler d1 export dropmonkey-scores --remote --output backup.sql
```

D1 also has **Time Travel**, which can restore the database to any minute in
the last 7 days on the free plan:

```powershell
npx wrangler d1 time-travel restore dropmonkey-scores --timestamp 2026-12-01T12:00:00Z
```

## Importing Old Scores

The old Azure SQL `HighScores` table had no player ids, so imported rows get
random hashes that no player owns. Export
`SELECT name, score FROM HighScores` to CSV, then run:

```powershell
$sql = Import-Csv old-scores.csv | Where-Object { $_.name -match '^[A-Za-z0-9_-][A-Za-z0-9 _-]{0,15}$' } | ForEach-Object {
  "INSERT INTO players VALUES ('$([guid]::NewGuid().ToString('N') * 2)', '$($_.name)', $([int]$_.score), 0, 0);"
}
$sql | Set-Content import.sql
npx wrangler d1 execute dropmonkey-scores --remote --file import.sql
```

The name filter also makes the generated SQL safe: a name that passes it can't
contain a quote.
