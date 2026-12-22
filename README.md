# Drop Monkey

[![Ko-fi](https://img.shields.io/badge/Support%20me%20on-Ko--fi-FF5E5B?logo=ko-fi&logoColor=white)](https://ko-fi.com/sahinozd)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)](https://dotnet.microsoft.com/)

<img src="Artwork/AppIconMaster.png" alt="Drop Monkey icon" width="128">

**Fall fast. Thread the gaps. Grab every banana.**

Drop Monkey is an endless falling game built with [MonoGame](https://monogame.net/).
It started life in 2014 on Windows Phone and Android. This is the remastered
version: the same helmeted monkey, bananas and brick floors, redrawn as smooth
HD cartoon art with flapping, blinking and dizzy animations, a sky that turns
from day to starry night as you fall, four zones with their own floors, power-ups
(shield, banana magnet, slow motion), close-call bonuses, the original sounds remixed, smoother
controls and a working world scoreboard.

<p>
  <img src="docs/images/menu.png" alt="Main menu" width="190">
  <img src="docs/images/play.png" alt="Falling through the gaps" width="190">
  <img src="docs/images/gameover.png" alt="Game over with world rank" width="190">
  <img src="docs/images/about.png" alt="About screen" width="190">
</p>

## Play

- Steer the falling monkey through the gap in every rising floor. Each floor is one point.
- Grab bananas between floors. Each banana in a row adds to your **combo** (up to +5 a banana),
  but missing one resets it. Golden bananas are worth three.
- Ten bananas in a row start **banana fever**: double points, and you smash through
  anything for six seconds.
- **Brake** to line up a tricky gap, while the brake lasts.
- The fall speeds up and gaps narrow. Deeper down, floors **slide**, **stop and go**,
  **close in**, **bounce** you back, **crumble**, or hide a narrow **second gap** with a
  golden banana. Watch out for **birds** and falling **coconuts**.
- Power-ups: shield, banana magnet, slow motion, **tiny monkey** and **banana frenzy**.
- The sky turns from day to sunset to a starry night the deeper you fall, and the four
  zones repeat for as long as you last.
- Three **missions** at a time, shown after every run, pay bananas, and bananas unlock
  six **helmet skins**.
  The **stats** screen keeps your lifetime totals, and a red ribbon marks your deepest fall.
- The **daily drop** is the same fall for everyone each day, with its own board.
- **How to play** on the menu explains steering, fever, power-ups, floors and hazards, and
  short tips appear the first time you meet each one.
- Your best score is kept on the device. The **world top 100** is shared online.

## Controls

| Action | Windows | Touch |
| --- | --- | --- |
| Steer | Drag with the mouse, or Left/Right, A/D | Drag anywhere |
| Brake | Up/W | Slide the finger up a little from where it touched down |
| Start / play again | Enter or Space | Tap |
| Pause / back | Escape | System Back |

## Platforms

| Platform | Status |
| --- | --- |
| Windows | Build, launch and rendering verified |
| Android | Build verified; device playtest pending |

## Download

Ready-to-play packages are attached to each
[GitHub release](https://github.com/sahinozd/DropMonkey/releases/latest):

- **Windows**: download `DropMonkey-win-x64.zip`, extract it and run `DropMonkey.exe`.
- **Android**: download `DropMonkey-android.apk` on the phone and install it (allow
  installs from your browser or file manager when asked).

## Build and Run

### Requirements

- [.NET SDK](global.json) and the .NET Android workload.
- Android SDK API 37 and JDK 21 or newer.
- Visual Studio 2026, VS Code or the .NET CLI.

### Windows

Open [DropMonkey.slnx](DropMonkey.slnx) and choose the desktop launch profile,
or run:

```powershell
dotnet restore .\Content\Content.csproj
dotnet run --project .\Platforms\DesktopGL\DropMonkey.DesktopGL.csproj
```

For the Microsoft Store, [Tools/BuildMsix.ps1](Tools/BuildMsix.ps1) packs a published
build into an unsigned MSIX with the Store identity from
[Resources/Identity.props](Resources/Identity.props); the Store signs it on submission.
The release workflow builds `DropMonkey-win-x64.msix` this way.

### Android

Requires Android 7.0 / API 24 or newer. Set `JAVA_HOME` and `ANDROID_HOME` to
your JDK and Android SDK locations. Use a separate test package to keep
development installs and their saves isolated:

```powershell
dotnet build .\Platforms\Android\DropMonkey.Android.csproj -p:ApplicationId=com.sahinozdemir.dropmonkey.test -p:EmbedAssembliesIntoApk=true
```

App identity, version and the scoreboard URL are set in
[Resources/Identity.props](Resources/Identity.props).

The release workflow signs the APK with the release key in three repository
secrets: `ANDROID_KEYSTORE_BASE64` (the keystore file, base64-encoded),
`ANDROID_KEYSTORE_PASSWORD` and `ANDROID_KEY_ALIAS`. Without them it signs with
a throwaway debug key. The original 2014 app was signed with an older key,
kept in `ANDROID_OLD_KEYSTORE_BASE64`, `ANDROID_OLD_KEYSTORE_PASSWORD` and
`ANDROID_OLD_KEY_ALIAS`. With those set, the workflow adds a key rotation
(APK Signature Scheme v3 lineage), so the APK installs as an update over the
original app. Every release must keep using these same keys.

## World Scoreboard

The original scoreboard ran on Azure Mobile Services, which Microsoft retired in
2016. The new one is a small Cloudflare Worker in [Server](Server) that stores
scores in a Cloudflare D1 database. It runs on Cloudflare's free plan. With
no scoreboard URL configured, the game keeps scores locally only.

See the [scoreboard guide](docs/SCOREBOARD.md) for how it works, how it is
secured, and how to deploy it with one command.

## Development

```powershell
dotnet build .\DropMonkey.slnx
dotnet test .\Tests\DropMonkey.Tests.csproj
```

| Directory | Contents |
| --- | --- |
| [Source](Source) | Shared gameplay, rendering, effects, sound mix, input, saving and scoreboard client |
| [Platforms](Platforms) | Windows and Android hosts |
| [Server](Server) | World scoreboard API (Cloudflare Worker + D1) |
| [Content](Content) | The HD sprites, the Lilita One font, the 2014 sounds and the content pipeline |
| [Artwork](Artwork) | Icon master and the original 2014 artwork |
| [Resources](Resources) | App identity, icons and launch resources |
| [Tests](Tests) | Gameplay and scoreboard rule tests |

See the [development guide](docs/DEVELOPMENT.md) for gameplay rules, artwork
generation and validation commands.

## About

Drop Monkey was created by **Sahin Ozdemir**. It was first released in 2014 for
Windows Phone and Android, and remastered in 2026 for Windows and Android. The
characters, sounds and game design are from the 2014 original. The game's About
screen shows the version, credits and links.

Copyright © 2014-2026 Sahin Ozdemir.

## Contribute and Support

[Report a bug or suggest a feature](https://github.com/sahinozd/DropMonkey/issues/new/choose).
For code changes, read [CONTRIBUTING.md](CONTRIBUTING.md),
the [Code of Conduct](CODE_OF_CONDUCT.md) and [security policy](SECURITY.md).

Enjoying Drop Monkey? [Support development on Ko-fi](https://ko-fi.com/sahinozd),
star the repository or share your feedback.

## License

Project-owned code, artwork, audio and documentation use the [MIT License](LICENSE).
Third-party fonts and dependencies keep their own licenses.
See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for credits and distribution
requirements.
