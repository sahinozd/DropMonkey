<#
.SYNOPSIS
    Deploys the Drop Monkey world scoreboard to Cloudflare (free plan): creates the D1
    database on first run, applies migrations and publishes the Worker.
.DESCRIPTION
    Needs Node.js 22.18 or newer. Opens a browser to sign in to Cloudflare the first time.
    Prints the URL to put in Resources/Identity.props as ScoreboardUrl.
#>
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    npm ci --no-audit --no-fund
    $who = npx wrangler whoami 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $who -match 'not authenticated') { npx wrangler login }

    # First run: create the database and write its id into wrangler.toml (the id is not a secret).
    $placeholder = '00000000-0000-0000-0000-000000000000'
    $toml = Get-Content wrangler.toml -Raw
    if ($toml.Contains($placeholder)) {
        $created = npx wrangler d1 create dropmonkey-scores 2>&1 | Out-String
        if ($created -notmatch '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}') { throw "Could not create the D1 database:`n$created" }
        $toml.Replace($placeholder, $Matches[0]) | Set-Content wrangler.toml -NoNewline
        Write-Host "Created D1 database $($Matches[0]); commit the updated Server/wrangler.toml."
    }

    npx wrangler d1 migrations apply dropmonkey-scores --remote
    $deployed = npx wrangler deploy 2>&1 | Out-String
    Write-Host $deployed
    if ($deployed -match 'https://[\w.-]+\.workers\.dev') {
        Write-Host "Scoreboard live at $($Matches[0])/api/scores"
        Write-Host "Set <ScoreboardUrl>$($Matches[0])</ScoreboardUrl> in Resources/Identity.props, or the SCOREBOARD_URL repository variable."
    }
}
finally {
    Pop-Location
}
