# Development Guide

See the [README](../README.md) for the game overview, controls and platform setup.

## Build and Validate

The projects use the SDK in [global.json](../global.json) and MonoGame 3.8.6.1.
The solution includes the desktop and Android games, the scoreboard server and
the tests.

Requirements: .NET Android workload, Android API 37 SDK, JDK 21 or newer. Set `JAVA_HOME` and `ANDROID_HOME`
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

- The game is 768 wide and grows from the original 1280 up to 1800 tall to fill taller screens.
  Menus keep the 768x1280 layout, centered. The playfield's bottom edge stays at the bottom of
  the screen, so tall phones show more of the fall above the monkey but not more ahead of it.
  Wider shapes are letterboxed. On Android the game hides the system bars and keeps the score
  below the camera cutout.
  The monkey stays at a fixed height while floors and bananas rise towards it.
- Floors are 540 pixels apart. The fall starts at 360 px/s and gains 12 px/s
  per floor, up to 1200 px/s.
- The first gaps are 330 pixels wide. They narrow by 3 pixels per floor, down
  to 150 pixels. The monkey's hitbox is 64x80 pixels, slightly smaller than the sprite, as in the original.
- Warm-up: each of the first four gaps is at most 160 pixels left or right of
  the one before it.
- Every 15 floors starts a new zone with its own floor style: Brick Sky, Jungle,
  Ice Peaks and Golden Night.
- Each stretch between floors holds one item at most. From floor 5 on, about
  every tenth stretch (never closer than seven apart) holds a power-up instead
  of a banana: a shield that smashes through one floor (30%), a banana magnet
  for 8 s (40%) or slow motion for 5 s (30%). Slow motion runs at 55% speed and
  eases back to full speed over its last 1.5 seconds.
- The sky goes from day to night over the first three zones, by floors passed.
- Passing a gap within 16 pixels of its edge is a close call worth 2 extra points.
- From the fifteenth floor on, some floors slide from side to side. These floors are
  tinted red and show arrows in their gap.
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

The sprites in [Content/Assets/Sprites](../Content/Assets/Sprites) are an HD
redraw of the 2014 characters. They are painted by
[Tools/RefreshArtwork.ps1](../Tools/RefreshArtwork.ps1) (GDI+ through PowerShell);
edit the script and run `pwsh -File Tools/RefreshArtwork.ps1` to regenerate them.
`monkey.png` is a sheet of eight 240x240 frames: four flaps, lean left, lean
right, dizzy and blink. [Art.cs](../Source/Shared/Graphics/Art.cs) picks the
frame, adds squash and stretch, halos and sparkles, and draws the 9-slice
buttons and panels. [Scenery.cs](../Source/Shared/Graphics/Scenery.cs) adds the
day-to-night sky, sun rays, stars, birds, and three parallax depths of clouds and
speed lines (the nearest pass in front of the floors),
particles and confetti. Text uses Lilita One
([Artwork/Fonts](../Artwork/Fonts)), built into two sprite fonts in
[Content/Assets/Font](../Content/Assets/Font).
The title logo, candy buttons, zone floors, power-up bubbles and the vignette come from the same
script; the logo is drawn with Lilita One, so it needs the font file in
[Artwork/Fonts](../Artwork/Fonts).

The 2014 sounds are in [Content/Assets/Sounds](../Content/Assets/Sounds). There
is no music during play. [Audio.cs](../Source/Shared/Services/Audio.cs) mixes
the originals: the intro jingle on the menus, wind that gets louder with speed,
a soft whoosh through every gap, a banana sound that rises with the combo and a
crash with a low thump. The whoosh and thump are synthesized at startup.

After changing the art, regenerate the app icons, Android splash art and README
screenshots from the game itself:

```powershell
dotnet build .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj
.\Platforms\DesktopGL\bin\Debug\net11.0\DropMonkey.exe --export-artwork .
```
