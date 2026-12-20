# Ken's Rage 2: Recompiled

An **unofficial** native Windows port of *Fist of the North Star: Ken's Rage 2* (Xbox 360),
made by static recompilation with the [ReXGlue SDK](https://github.com/rexglue/rexglue-sdk).
The game's PowerPC code is translated to C++ ahead of time and compiled into a normal Windows
program. It is not an emulator.

> **This repository contains no game data.** You need your own copy of the game.
> Not affiliated with, endorsed or supported by Koei Tecmo, Omega Force or Microsoft.

## Playing

1. Download the latest release zip and extract it anywhere (not inside Program Files).
2. Run `KR2Launcher.exe` → **Set up from ISO…** → pick a disc image made from **your own**
   Xbox 360 copy. The launcher checks it's the supported version and extracts it.
3. Click **LAUNCH**.

**Supported version:** Xbox 360, USA/Europe disc, title ID `4B5607E3`. Other versions are refused,
because the recompiled code is tied to that exact executable.

**Requirements:** Windows 10/11 64-bit · DirectX 12 GPU ·
[Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)
(the launcher tells you if it's missing) · about 8 GB free.

**DLC:** if you own it, use **Add DLC…** in the launcher with the DLC package files. They install
automatically on the next start.

**Hotkeys:** F4 settings (untick `ui > fullscreen` to leave fullscreen) · Alt+F4 quit.

**Mods:** files in `mods\` replace game files at the same path.

## Status

- Boots and plays; tested through the first stage with good performance.
- All 9 Ken's Rage 2 DLC packs install and load.
- Fixed: missing character parts (the launcher passes `--xenos.allow_invalid_fetch_constants=true`
  by default).

Found a problem? Open an issue and attach the newest log from `bin\logs\`.

## Building from source

You need your own disc's files in `game\` at the repo root (never commit them), plus the
toolchain in [MAINTAINERS.md](MAINTAINERS.md): ReXGlue SDK v0.14.0, LLVM/Clang 22, Visual Studio
2022 (C++ workload), CMake and Ninja.

```
kr2recomp\build.bat     codegen from game\default.xex → configure → build kr2.exe
launcher\build.bat      builds KR2Launcher.exe and runs its tests
```

Codegen output (`kr2recomp\generated\`) is the translated game code. It's created locally by the
build and must not be committed or uploaded.

## Repository layout

| Folder | What |
|---|---|
| `kr2recomp/` | ReXGlue project: manifest, CMake, `main.cpp`, DLC installer |
| `launcher/` | Launcher (C#, .NET Framework 4.x): settings, ISO setup, DLC, mods |
| `tools/extract/` | Standalone Xbox disc image extractor + test image generator |
| `MAINTAINERS.md` | Toolchain, internals, release checklist |

## Credits

- [ReXGlue SDK](https://github.com/rexglue/rexglue-sdk) (BSD 3-Clause), which does the heavy lifting.
  Its third-party licenses ship with each release in `LICENSES\`.
- The launcher wallpaper is an original illustration made for this project.

## License

The code in this repository is BSD 3-Clause; see [LICENSE](LICENSE). That covers only this
project's own code. *Fist of the North Star: Ken's Rage 2* and all of its content belong to their
respective owners.
