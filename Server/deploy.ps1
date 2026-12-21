<#
.SYNOPSIS
    Creates (or updates) the Drop Monkey scoreboard in Azure: a storage account, whose
    Table storage holds the scores, and a Flex Consumption function app that serves the API.
.EXAMPLE
    ./Server/deploy.ps1 -Name dropmonkey-scores -Location westeurope
    Prints the URL to put in Resources/Identity.props as ScoreboardUrl.
#>
param(
    [Parameter(Mandatory)] [ValidatePattern('^[a-z0-9-]{3,40}$')] [string] $Name,
    [string] $Location = 'westeurope',
    [string] $ResourceGroup = "rg-$Name"
)
$ErrorActionPreference = 'Stop'
$storage = ($Name -replace '-', '') + 'st'
if ($storage.Length -gt 24) { $storage = $storage.Substring(0, 24) }

az group create --name $ResourceGroup --location $Location --output none
az storage account create --name $storage --resource-group $ResourceGroup --location $Location `
    --sku Standard_LRS --allow-blob-public-access false --min-tls-version TLS1_2 --output none
az functionapp create --name $Name --resource-group $ResourceGroup --storage-account $storage `
    --flexconsumption-location $Location --runtime dotnet-isolated --runtime-version 10.0 `
    --instance-memory 512 --maximum-instance-count 10 --output none

$out = Join-Path ([IO.Path]::GetTempPath()) "dropmonkey-scoreboard"
dotnet publish "$PSScriptRoot/DropMonkey.Scoreboard.csproj" -c Release -o $out
$zip = "$out.zip"
Compress-Archive -Path "$out/*" -DestinationPath $zip -Force
az functionapp deployment source config-zip --name $Name --resource-group $ResourceGroup --src $zip --output none

$url = "https://$(az functionapp show --name $Name --resource-group $ResourceGroup --query defaultHostName -o tsv)"
Write-Host "Scoreboard live at $url/api/scores"
Write-Host "Set <ScoreboardUrl>$url</ScoreboardUrl> in Resources/Identity.props, or build with -p:ScoreboardUrl=$url"
