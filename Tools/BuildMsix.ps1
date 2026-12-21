<#
.SYNOPSIS
    Packs the published Windows build into an MSIX for the Microsoft Store.
.DESCRIPTION
    Reads the Store identity from Resources/Identity.props, renders the tile and Store logos
    from Artwork/AppIconMaster.png, writes AppxManifest.xml and runs makeappx from the Windows
    SDK. The package is unsigned: the Store signs it when you submit it in Partner Center.
.EXAMPLE
    dotnet publish Platforms/DesktopGL -c Release -r win-x64 --self-contained true -o publish
    pwsh Tools/BuildMsix.ps1 -PublishDir publish -Version 2.0.0.0 -Output DropMonkey.msix
#>
param(
    [Parameter(Mandatory)] [string] $PublishDir,
    # Four parts; the Store needs the last one to be 0.
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Output
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
[xml] $props = Get-Content (Join-Path $root 'Resources/Identity.props')
$p = $props.Project.PropertyGroup
foreach ($name in 'StoreIdentityName', 'StoreDisplayName', 'StorePublisher', 'StorePublisherDisplayName') {
    if (-not $p.$name) { throw "$name is not set in Resources/Identity.props" }
}

if ($Version -notmatch '^\d+\.\d+\.\d+\.0$') { throw "Version must look like 2.0.5.0 (four parts, last one 0)" }
$publish = (Resolve-Path $PublishDir).Path
$exe = "$($p.AssemblyName).exe"
if (-not (Test-Path (Join-Path $publish $exe))) { throw "$exe not found in $publish" }

# Logos: plain icons for the tiles, the icon on the sky color for the wide tile.
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $publish 'StoreAssets'
New-Item -ItemType Directory -Force $assets | Out-Null
$icon = [System.Drawing.Image]::FromFile((Join-Path $root 'Artwork/AppIconMaster.png'))
$sky = [System.Drawing.ColorTranslator]::FromHtml($(if ($p.StoreTileColor) { $p.StoreTileColor } else { '#2878E8' }))
$logos = @{ 'StoreLogo' = @(50, 50); 'Square44x44Logo' = @(44, 44); 'Square71x71Logo' = @(71, 71); 'Square150x150Logo' = @(150, 150); 'Square310x310Logo' = @(310, 310); 'Wide310x150Logo' = @(310, 150) }
foreach ($logo in $logos.GetEnumerator()) {
    $w = $logo.Value[0]; $h = $logo.Value[1]
    $bitmap = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $size = [Math]::Min($w, $h)
    if ($w -ne $h) { $g.Clear($sky); $size = [int]($h * 0.9) }
    $g.DrawImage($icon, [int](($w - $size) / 2), [int](($h - $size) / 2), $size, $size)
    $bitmap.Save((Join-Path $assets "$($logo.Key).png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bitmap.Dispose()
}
$icon.Dispose()

$description = if ($p.StoreDescription) { $p.StoreDescription } else { $p.ApplicationTitle }
$internet = if ($p.StoreInternetClient -eq 'true') { '    <Capability Name="internetClient" />' + [Environment]::NewLine } else { '' }
$manifest = @"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
         IgnorableNamespaces="uap rescap">
  <Identity Name="$($p.StoreIdentityName)" Publisher="$($p.StorePublisher)" Version="$Version" ProcessorArchitecture="x64" />
  <Properties>
    <DisplayName>$($p.StoreDisplayName)</DisplayName>
    <PublisherDisplayName>$($p.StorePublisherDisplayName)</PublisherDisplayName>
    <Logo>StoreAssets\StoreLogo.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
  </Dependencies>
  <Resources>
    <Resource Language="en-us" />
  </Resources>
  <Applications>
    <Application Id="App" Executable="$exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="$($p.StoreDisplayName)" Description="$description" BackgroundColor="transparent"
                          Square150x150Logo="StoreAssets\Square150x150Logo.png" Square44x44Logo="StoreAssets\Square44x44Logo.png">
        <uap:DefaultTile Wide310x150Logo="StoreAssets\Wide310x150Logo.png" Square71x71Logo="StoreAssets\Square71x71Logo.png" Square310x310Logo="StoreAssets\Square310x310Logo.png" ShortName="$($p.ApplicationTitle)" />
      </uap:VisualElements>
    </Application>
  </Applications>
  <Capabilities>
$internet    <rescap:Capability Name="runFullTrust" />
  </Capabilities>
</Package>
"@
Set-Content (Join-Path $publish 'AppxManifest.xml') $manifest -Encoding utf8

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object Name -match '^10\.' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$makeappx = Join-Path $sdk.FullName 'x64\makeappx.exe'
& $makeappx pack /o /d $publish /p $Output | Select-Object -Last 2
if ($LASTEXITCODE -ne 0) { throw "makeappx failed" }
Write-Host "Built $Output ($($p.StoreIdentityName) $Version)"
