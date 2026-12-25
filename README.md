# Ken's Rage 2: Recompiled

An **unofficial** native Windows port of *Fist of the North Star: Ken's Rage 2* (Xbox 360),
made by static recompilation with the [ReXGlue SDK](https://github.com/rexglue/rexglue-sdk).
The game's PowerPC code is translated to C++ ahead of time and compiled into a normal Windows
program. It is not an emulator.

> **This repository contains no game data.** You need your own copy of the game.
> Not affiliated with, endorsed or supported by Koei Tecmo, Omega Force or Microsoft.

## Playing (Windows)

1. Download the latest Windows release zip and extract it anywhere (not inside Program Files).
2. Run `KR2Launcher.exe`. It checks your PC and recommends graphics settings: **Apply recommended**.
3. **Game files → Set up from ISO** → pick a disc image made from **your own** Xbox 360 copy.
   The launcher checks it's the supported version and extracts it.
4. Press **Play game**.

## Playing (Linux / Steam Deck)

Download the Linux release, then `./setup.sh "/path/to/your.iso"` and `./play.sh`.
Settings are in `kr2.conf`. On Steam Deck, add `play.sh` to Steam as a non-Steam game.
See [linux/README-LINUX.txt](linux/README-LINUX.txt).

**Supported version:** Xbox 360, USA/Europe disc, title ID `4B5607E3`. Other versions are refused,
because the recompiled code is tied to that exact executable.

**Requirements:** Windows 10/11 64-bit · DirectX 12 or Vulkan GPU ·
[Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)
(the launcher tells you if it's missing) · about 8 GB free.

**DLC:** if you own it, use **Game files → Add DLC** in the launcher with the DLC package files. They install
automatically on the next start.

**Hotkeys:** F3 FPS counter · F4 settings (untick `ui > fullscreen` to leave fullscreen) · Alt+F4 quit.

**Mods:** files in `mods\` replace game files at the same path.

## Status

- Boots and plays through Legend Mode; all 9 Ken's Rage 2 DLC packs install and load.
- Fullscreen launcher with automatic graphics setup: detects the PC (NVIDIA, AMD, Intel) and recommends a
  Low / Medium / High / Ultra preset.
- Runs at the game's own 60 FPS (optional 30 FPS power-saving limit). Render scale up to 3×, FXAA, 16× filtering.
- English, French and Italian text.
- Fixed: missing character parts, invisible enemies / missing bodies at render scale above 1× (v1.3),
  high CPU usage (v1.2).
- Linux / Steam Deck build (Vulkan). Not yet tested on real hardware; reports welcome.

Found a problem? Open an issue and attach the newest log from `bin\logs\`.

## Building from source

You need your own disc's files in `game\` at the repo root (never commit them), plus the
toolchain in [MAINTAINERS.md](MAINTAINERS.md): ReXGlue SDK v0.14.0, LLVM/Clang 22, Visual Studio
2022 (C++ workload), CMake and Ninja.

```
kr2recomp\build.bat     codegen from game\default.xex → configure → build kr2.exe
launcher\build.bat      builds KR2Launcher.exe (needs the .NET 8 SDK) and runs its tests
```

Codegen output (`kr2recomp\generated\`) is the translated game code. It's created locally by the
build and must not be committed or uploaded.

## Repository layout

| Folder | What |
|---|---|
| `kr2recomp/` | ReXGlue project: manifest, CMake, `main.cpp`, DLC installer |
| `launcher/` | Windows launcher (C#, WPF, .NET 8): hardware detection, graphics presets, settings, ISO setup, DLC, mods |
| `linux/` | Linux / Steam Deck scripts: setup, play, add DLC, settings file |
| `tools/extract/` | Standalone Xbox disc image extractor + test image generator |
| `MAINTAINERS.md` | Toolchain, internals, release checklist |

## Credits

- [ReXGlue SDK](https://github.com/rexglue/rexglue-sdk) (BSD 3-Clause), which does the heavy lifting.
  Its third-party licenses ship with each release in `LICENSES\`.
- The launcher wallpaper (an original illustration) and its ambient music (synthesized) were made for this project.

## License

The code in this repository is BSD 3-Clause; see [LICENSE](LICENSE). That covers only this
project's own code. *Fist of the North Star: Ken's Rage 2* and all of its content belong to their
respective owners.
