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
  Ice Peaks and Golden Night. After zone 4 the styles repeat (zone 5 is "Brick Sky +").
- Each stretch between floors holds one item at most. From floor 5 on, about
  every tenth stretch (never closer than seven apart) holds a power-up instead
  of a banana: a shield that smashes through one floor or hazard (20%), a banana
  magnet for 8 s (25%), slow motion for 5 s (20%), a tiny monkey for 6 s (15%) or
  banana frenzy for 6 s (20%). Slow motion runs at 55% speed and eases back to full
  speed over its last 1.5 seconds. The tiny monkey's hitbox is 40x52 instead of 64x80.
  Banana frenzy puts a line of five bonus bananas in every stretch ahead; missing a
  bonus banana does not break the combo.
- The sky goes from day to night over the first three zones, by floors passed.
- Passing a gap within 16 pixels of its edge is a close call worth 2 extra points.
- Floor types, each with its own tint and marks. The first four floors are always plain;
  after that, special floors take up to 70% of floors:
  - Bouncy (from floor 9, green chevrons): hitting the bricks throws the monkey back up
    once and ends the combo. A second hit crashes.
  - Two gaps (from floor 13): a second, narrow gap with a golden glow and a golden
    banana right under it.
  - Sliding (from floor 16, red with arrows): the gap swings from side to side.
  - Stop and go (from floor 23, orange): the gap slides across, then waits (pause bars).
  - Cracked (from floor 31): a separate pale, trembling slab with thick cracks that sheds
    crumbs. It crumbles when the monkey hits it: a way through, but the floor scores no
    point and the combo ends.
  - Closing (from floor 41, blue with inward arrows): the gap starts 170 pixels wider and
    narrows to 85% of its normal width as it reaches the monkey.
- Hazards: from floor 26 a bird can patrol a stretch, flying side to side (it replaces
  that stretch's item). From floor 36 a floor can drop a coconut from above the screen,
  aimed at where the monkey is when that floor comes into view; a red "!" warns where.
  Hitting either crashes, unless a shield (used up) or banana fever smashes it.
- Brake: holding Up/W, or sliding the finger 70 pixels up from where it touched down,
  falls at 0.6x for up to 2 seconds of brake; an empty brake has to refill
  to a third (about 2.3 s) before it works again, and fills completely in 7 s.
- There is a 70% chance of a banana halfway between two floors, and an 8% chance
  of a golden one. A banana scores 1 (gold: 3) plus a combo bonus: +1 for each
  banana in a row, up to +5. Letting a banana pass resets the combo.
- Banana fever: every 10th banana in a combo starts a 6-second fever. Bananas and
  floors score double and the monkey smashes through floors and hazards instead of
  crashing. A short stinger announces it, then a chiptune plays while it lasts.
- The faster the fall feels (depth and fever; braking eases it), the stronger the speed
  lines and wind, and the camera pulls back by up to 8%.
- The daily drop seeds the run with the UTC date, so everyone gets the same floors,
  items and hazards that day; a coconut aims at wherever that player's monkey is.
- Steering eases towards the finger or key target. Touch and mouse steer by
  dragging, not by tapping, as in the original game.
- Text during a run stays above the monkey, in the band under the score, so it never
  covers the gaps ahead. One message shows at a time: zones, fever, missions and tips
  queue up, while minor ones (power-up names, speed up) are dropped when something more
  important is showing. At high speed the small banana and close-call numbers go quiet.
- Banana fever turns every floor a shimmering gold (fading in and out), and shows a
  pulsing golden frame round the screen and a ring of dots round the monkey that empties
  with the time left and blinks near the end. The fever bar under the score is always
  visible and labelled.
- Tips: the first time a player meets each floor type, a bird, a coconut, a 3-banana
  combo and banana fever, a one-time tip explains it (`SaveData.Hints`). How to play, on
  the menu, has five pages: steering, banana fever, power-ups, floors, and hazards,
  missions and the daily drop.

## Progress

[Progress](../Source/Shared/Gameplay/Progress.cs) holds everything that carries over
between runs; [SaveData](../Source/Shared/Services/Services.cs) stores it as JSON.

- Three missions are active at a time, each to be done within one run (for example
  "Fall through 20 floors"). A new player starts with floors, bananas and power-ups.
  A mission done mid-run shows a short message; its reward (10 bananas, +10 per tier, up to 60)
  is paid when the run ends, and a new mission of another kind, at its next tier, takes
  its slot. The game over screen lists the missions with the run's progress; a completed one
  shows its reward, then the mission that replaced it. Leaving a run from the pause screen
  still counts its stats and missions. The dive mission of 2.2 is retired: the kind stays
  in the enum so saved tiers keep their meaning, and saves that hold one get a new mission.
- Skins: six helmet colors (`monkey.png`, `monkey1.png` to `monkey5.png`) unlock at
  0, 50, 150, 300, 600 and 1000 bananas earned (bananas picked up plus mission rewards).
- Stats: runs, time, floors, bananas, best combo, close calls, power-ups, smashes,
  fevers, missions done, the deepest fall and today's daily best.
- A dashed red ribbon marks the floor where the deepest fall so far ended.
- On Android the game vibrates on crashes, smashes, bounces, power-ups, close calls,
  fevers and missions; a menu button turns it off.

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
right, dizzy and blink; `monkey1.png` to `monkey5.png` are the same sheet in the other
helmet colors. `bird.png` holds two 160x120 wing frames, and `coconut.png` the falling coconut. [Art.cs](../Source/Shared/Graphics/Art.cs) picks the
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

The 2014 sounds are in [Content/Assets/Sounds](../Content/Assets/Sounds).
[Audio.cs](../Source/Shared/Services/Audio.cs) mixes the originals: the intro
jingle on the menus, wind that gets louder with speed, a soft whoosh through every
gap, a banana sound that rises with the combo and a crash with a low thump. The
whoosh, the thump and the banana fever tune (a chiptune loop that speeds up as the
fever runs out) are synthesized at startup, and so is the retro fanfare that plays when
you pick up banana frenzy.

After changing the art, regenerate the app icons, Android splash art and README
screenshots from the game itself:

```powershell
dotnet build .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj
.\Platforms\DesktopGL\bin\Debug\net11.0\DropMonkey.exe --export-artwork .
```
