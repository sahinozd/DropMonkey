# World Scoreboard

## What Happened to the Old One

The 2014 game posted scores to Azure Mobile Services
(`dropmonkeyscore.azure-mobile.net`). Microsoft retired that service in 2016,
so the endpoint no longer exists and the old client code can't be revived.

The old scores lived in an Azure SQL table named `HighScores` (`name`, `score`).
If that database still exists in your subscription, you can copy the rows into
the new table. See [Importing Old Scores](#importing-old-scores) below.

## The New Design

| Part | Choice | Why |
| --- | --- | --- |
| API | [Azure Functions](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan), Flex Consumption plan, .NET 10 isolated | Scales to zero. The free monthly grant covers a hobby game. |
| Storage | Azure Table Storage, a `scores` table in the function app's own storage account | No database server to manage. Costs cents per GB per month. |
| Client | [ScoreboardClient](../Source/Shared/Services/Services.cs) | Plain HTTPS and JSON. If the API can't be reached, the game keeps scores locally. |

Each install creates a random player id and saves it with the local save
data. The table holds one row per player with their best score, so the board
shows each player once.

### API

| Call | Purpose |
| --- | --- |
| `GET /api/scores?player={id}` | The top 100 as `{ top: [{ rank, name, score, me }], myRank }` |
| `POST /api/scores` | `{ playerId, name, score, seconds }` returns `{ accepted, rank, best }` |

The server checks every submission ([ScoreRules](../Server/ScoreRules.cs)):

- Names must be 1-16 letters, digits, spaces, `-` or `_`.
- The player id must be a 32-digit hex GUID.
- The score must be possible in the time the run took (at most 10 + 25 points
  a second).
- Each player can submit at most once every 5 seconds.

These checks stop typos and casual tampering. They are not real anti-cheat:
the game is open source, so a determined player can fake a believable request.
For a hobby leaderboard, delete bad rows in the Azure portal's Storage browser.

## Deploy

Requires the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli),
signed in with `az login`.

```powershell
./Server/deploy.ps1 -Name dropmonkey-scores -Location westeurope
```

The script creates the resource group, storage account and function app, then
publishes the API. It prints the URL at the end. Put that URL in
[Resources/Identity.props](../Resources/Identity.props):

```xml
<ScoreboardUrl>https://dropmonkey-scores.azurewebsites.net</ScoreboardUrl>
```

Or pass it when building, for example from a GitHub Actions variable:
`-p:ScoreboardUrl=https://...`. The URL is not a secret: the API is meant to be
public.

### Run Locally

Install [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite)
and the [Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local),
then run:

```powershell
cd Server
Copy-Item local.settings.json.example local.settings.json   # once
func start
```

Then run the game with the local URL:

```powershell
dotnet run --project .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj -p:ScoreboardUrl=http://localhost:7071
```

## Importing Old Scores

The old table had no player ids, so imported rows get new ones. In Azure Data
Studio or `sqlcmd`, export `SELECT name, score FROM HighScores` to CSV, then
run:

```powershell
$conn = az storage account show-connection-string -n <storage> -g <group> -o tsv
Import-Csv old-scores.csv | ForEach-Object {
  az storage entity insert --connection-string $conn -t scores -e `
    PartitionKey=players RowKey=$([guid]::NewGuid().ToString('N')) Name="$($_.name)" `
    Score=$($_.score) Score@odata.type=Edm.Int32 LastSubmit=2014-01-01T00:00:00Z LastSubmit@odata.type=Edm.DateTime
}
```

## Cost

At hobby scale, expect well under €1 a month. A Flex Consumption app with no
traffic costs nothing. Table Storage charges for stored data (kilobytes here)
and per 10,000 transactions. To remove everything, delete the resource group:
`az group delete -n rg-dropmonkey-scores`.
