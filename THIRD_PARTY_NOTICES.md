# Third-Party Notices

Drop Monkey uses third-party NuGet packages, native libraries and content-build
tools. They retain their own copyright and license terms; the game's
[MIT License](LICENSE) does not replace them. Project-owned code, generated
artwork and the original Drop Monkey sounds use MIT.

## Fonts

- The content build rasterizes **Segoe UI Bold**, a Microsoft font installed with
  Windows, into the game's sprite fonts. Only rendered glyph bitmaps ship with
  the game; the font file itself is not redistributed. Check Microsoft's font
  redistribution terms before publishing to a store, or swap in an
  [SIL OFL](https://openfontlicense.org/) font in `Content/Assets/Font`.

## Audio

All sounds in `Content/Assets/Sounds` come from the original 2014 Drop Monkey
release by the project author and are licensed under MIT with the rest of the
project.

## Artwork

All in-game graphics, app icons and splash art are drawn by code
(`Source/Shared/Graphics`). `Artwork/Original` holds the original 2014
screenshots and store art for reference.

## MonoGame

Copyright remains with the MonoGame contributors. These packages declare the
[Microsoft Public License (MS-PL)](https://licenses.nuget.org/MS-PL), not MIT.

| Package | Declared version | Purpose |
| --- | --- | --- |
| [MonoGame.Framework.DesktopGL](https://www.nuget.org/packages/MonoGame.Framework.DesktopGL/3.8.6.1) | 3.8.6.1 | Windows runtime |
| [MonoGame.Framework.Android](https://www.nuget.org/packages/MonoGame.Framework.Android/3.8.6.1) | 3.8.6.1 | Android runtime |
| [MonoGame.Framework.Content.Pipeline](https://www.nuget.org/packages/MonoGame.Framework.Content.Pipeline/3.8.6.1) | 3.8.6.1 | Content builder |
| [MonoGame.Framework.Native](https://www.nuget.org/packages/MonoGame.Framework.Native/3.8.6.1) | 3.8.6.1 | Content-builder native dependencies |

Project: [MonoGame](https://github.com/MonoGame/MonoGame).
Preserve applicable copyright/license notices when redistributing MonoGame
components and comply with MS-PL source/binary distribution terms.

## Native Libraries and Content Tools

These entries include direct content-builder dependencies and the notable
SDL/OpenAL transitive runtime packages. License files inside the restored
packages and their binary directories are authoritative; some contain multiple
component notices.

| Package | Declared / inspected version | License or packaged notices |
| --- | --- | --- |
| [MonoGame.Library.SDL](https://www.nuget.org/packages/MonoGame.Library.SDL/2.32.10.2) | Transitive: 2.32.10.2 | zlib; `LICENSE.txt` |
| [MonoGame.Library.OpenAL](https://www.nuget.org/packages/MonoGame.Library.OpenAL/1.24.3.4) | Transitive: 1.24.3.2 / 1.24.3.4 | OpenAL Soft LGPL v2; bundled BSD-3-Clause component notices |
| [MonoGame.Library.FreeType](https://www.nuget.org/packages/MonoGame.Library.FreeType/2.13.2.5) | 2.13.2.* / 2.13.2.5 | FreeType License or GPLv2, with additional component notices |
| [MonoGame.Library.MojoShader](https://www.nuget.org/packages/MonoGame.Library.MojoShader/1.0.0.7) | 1.0.0.* / 1.0.0.7 | zlib; `LICENSE.txt` |
| [MonoGame.Library.Assimp](https://www.nuget.org/packages/MonoGame.Library.Assimp/6.0.5.1) | 6.0.5.* / 6.0.5.1 | BSD-3-Clause and bundled component notices; `LICENSE` |
| [AssimpNetter](https://www.nuget.org/packages/AssimpNetter/6.0.5) | 6.0.5.0 / 6.0.5 | MIT wrapper; bundled Assimp/other component notices in `License.txt` |
| [MonoGame.Tool.Basisu](https://www.nuget.org/packages/MonoGame.Tool.Basisu/2.0.2.3) | 2.0.2.* / 2.0.2.3 | Apache-2.0; `LICENSE` |
| [MonoGame.Tool.Crunch](https://www.nuget.org/packages/MonoGame.Tool.Crunch/1.0.4.8) | 1.0.4.* / 1.0.4.8 | zlib; `LICENSE` |
| [MonoGame.Tool.Dxc](https://www.nuget.org/packages/MonoGame.Tool.Dxc/1.9.2607.1) | 1.9.2607.* / 1.9.2607.1 | LLVM/NCSA and bundled notices; `LICENSE.txt` and binary-directory license files |
| [MonoGame.Tool.FFmpeg](https://www.nuget.org/packages/MonoGame.Tool.FFmpeg/7.0.0.11) | 7.0.0.* / 7.0.0.11 | Packaged `LICENSE` contains GPLv2 |
| [MonoGame.Tool.FFprobe](https://www.nuget.org/packages/MonoGame.Tool.FFprobe/7.0.0.11) | 7.0.0.* / 7.0.0.11 | Packaged `LICENSE` contains GPLv2 |

### Credits and Distribution Considerations

- **SDL**: copyright (C) 1997-2025 Sam Lantinga; see
  [SDL](https://www.libsdl.org/) and its zlib notice.
- **OpenAL Soft**: see the upstream
  [COPYING file](https://github.com/kcat/openal-soft/blob/1.24.3/COPYING).
  The package's `LICENSE` also records BSD-3-Clause portions; that file alone
  must not be taken to mean the entire runtime is BSD licensed.
- **FreeType**: this project's content pipeline uses the
  [FreeType font rendering library](https://freetype.org/). Its
  [license choices](https://freetype.org/license.html) include a credit clause
  under the FreeType License. Preserve the selected license and required credits.
- **MojoShader**: copyright (c) 2008-2011 Ryan C. Gordon; preserve its zlib notice.
- **Crunch**: copyright (c) 2010-2016 Richard Geldreich, Jr. and Binomial LLC;
  preserve its zlib notice.
- **AssimpNetter**: MIT wrapper copyright notices include Nicholas Woodfield
  and Stefan Koch; its native dependencies retain their separate licenses.
- **Dxc**: packaged Windows binaries include Microsoft, MIT and LLVM notices.
  Review all applicable files, not only the top-level license.
- **FFmpeg/FFprobe** are content-build executables with their own licenses.
  Review the packaged build and its GPL/source
  obligations before redistributing these tools.

Do not commit restored tool binaries or `bin`/`obj` directories. A game binary
release still needs review of the native components it actually contains,
including LGPL obligations where applicable. This document is not a complete
release-compliance audit or a substitute for the original licenses.

## Scoreboard Server

The optional Azure Functions app in `Server` uses these packages, all under the
[MIT License](https://licenses.nuget.org/MIT). They are not part of the game packages.

| Package | Declared version | Purpose |
| --- | --- | --- |
| [Microsoft.Azure.Functions.Worker](https://www.nuget.org/packages/Microsoft.Azure.Functions.Worker) | 2.* | Functions isolated worker |
| [Microsoft.Azure.Functions.Worker.Sdk](https://www.nuget.org/packages/Microsoft.Azure.Functions.Worker.Sdk) | 2.* | Functions build tooling |
| [Microsoft.Azure.Functions.Worker.Extensions.Http.AspNetCore](https://www.nuget.org/packages/Microsoft.Azure.Functions.Worker.Extensions.Http.AspNetCore) | 2.* | HTTP triggers |
| [Azure.Data.Tables](https://www.nuget.org/packages/Azure.Data.Tables) | 12.* | Score storage |

## Test Dependencies

| Package | Version | License |
| --- | --- | --- |
| [coverlet.collector](https://www.nuget.org/packages/coverlet.collector/6.0.4) | 6.0.4 | [MIT](https://licenses.nuget.org/MIT) |
| [Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/17.14.1) | 17.14.1 | [MIT](https://licenses.nuget.org/MIT) |
| [xunit](https://www.nuget.org/packages/xunit/2.9.3) | 2.9.3 | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) |
| [xunit.runner.visualstudio](https://www.nuget.org/packages/xunit.runner.visualstudio/3.1.4) | 3.1.4 | [Apache-2.0](https://licenses.nuget.org/Apache-2.0) |

Projects: [Coverlet](https://github.com/coverlet-coverage/coverlet),
[VSTest](https://github.com/microsoft/vstest), and
[xUnit.net](https://github.com/xunit/xunit).
Transitive test dependencies keep their own package notices as well.

## Updating These Notices

For each changed dependency, inspect its resolved NuGet version, `.nuspec`
license declaration, packaged license/copyright files, and native components.
An expression such as MS-PL or Apache-2.0 identifies a license; a file-based
declaration requires reading the file and any accompanying notices.
