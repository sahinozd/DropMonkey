# Development Guide

See the [README](../README.md) for the game overview, controls and platform setup.

## Build and Validate

The projects use the SDK in [global.json](../global.json) and MonoGame 3.8.6.1.
The solution includes the desktop and Android games, the scoreboard server and
the tests.

Requirements: .NET Android workload, Android API 37 SDK, JDK 21 or newer, and
the Segoe UI font for content compilation. Set `JAVA_HOME` and `ANDROID_HOME`
as needed.

```powershell
dotnet restore .\Content\Content.csproj
dotnet build .\DropMonkey.slnx
dotnet test .\Tests\DropMonkey.Tests.csproj
dotnet run --project .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj
```

For isolated Android testing on Android 7.0 / API 24 or newer:

```powershell
dotnet build .\Platforms\Android\DropMonkey.Android.csproj -p:ApplicationId=com.sahinozdemir.dropmonkey.test -p:EmbedAssembliesIntoApk=true
```

### Code Style

Follow [.editorconfig](../.editorconfig): file-scoped namespaces, braces and
four-space indentation.

```powershell
dotnet format .\DropMonkey.slnx --no-restore --verify-no-changes --diagnostics IDE0005 IDE0011 IDE0161 IDE0007 --severity info
dotnet format whitespace .\DropMonkey.slnx --no-restore --verify-no-changes
```

### Platform Checks

- Windows: build, mouse and keyboard steering, menus, name entry and window resizing.
- Android: build, install and launch on a phone. Validate touch steering, the
  on-screen keyboard for the name, audio, Back and backgrounding (the game pauses).

Report the commands and devices actually tested. A build does not replace a
device playtest. Keep development installs in the isolated test package.

## Gameplay Rules

All rules live in [DropRun](../Source/Shared/Gameplay/DropRun.cs). It has no
rendering or input code, so the tests can drive it directly.

- The game uses a 720x1280 portrait screen. Other window sizes are letterboxed.
  The monkey stays at a fixed height while floors and bananas rise towards it.
- Floors are 540 pixels apart. The fall starts at 480 px/s and gains 16 px/s
  per floor, up to 1200 px/s.
- The first gaps are 280 pixels wide. They narrow by 3.5 pixels per floor, down
  to 150 pixels. The monkey's hitbox is 60x84 pixels.
- From the twelfth floor on, some floors slide from side to side. These floors are
  orange instead of green.
- There is a 70% chance of a banana halfway between two floors, and an 8% chance
  of a golden one. A banana scores 1 (gold: 3) plus a combo bonus: +1 for each
  banana in a row, up to +5. Letting a banana pass resets the combo.
- Steering eases towards the finger or key target. Touch and mouse steer by
  dragging, not by tapping, as in the original game.

## World Scoreboard

The game client is [ScoreboardClient](../Source/Shared/Services/Services.cs).
The API is in [Server](../Server). Setup, cost and limits are covered in the
[scoreboard guide](SCOREBOARD.md).

## Artwork and Audio

All graphics are drawn at runtime from four generated textures: circle, glow,
gradient and rounded panel. The code is in
[Art.cs](../Source/Shared/Graphics/Art.cs) and
[Scenery.cs](../Source/Shared/Graphics/Scenery.cs). The art stays sharp at any
resolution and needs no image assets.

After changing the monkey, bananas or colors, regenerate the app icons, Android
splash art and README screenshots from the game itself:

```powershell
dotnet build .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj
.\Platforms\DesktopGL\bin\Debug\net11.0\DropMonkey.exe --export-artwork .
```

The sounds are the original 2014 recordings. They are in
[Content/Assets/Sounds](../Content/Assets/Sounds).
