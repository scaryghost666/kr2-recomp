# Ken's Rage 2 Recomp Launcher (v2)

A fullscreen launcher for the *Fist of the North Star: Ken's Rage 2* PC recompilation.
WPF on .NET 8, Windows 10/11 64-bit. Unofficial fan project, not affiliated with Koei Tecmo.

## Using it

Put `KR2Launcher.exe` in the release folder, next to `bin\` and `game\`, and run it.
It never asks for administrator rights.

| Screen | What it does |
|---|---|
| **PLAY GAME** | Starts the game with your settings. If something is missing (executable, game files, VC++ runtime), it explains what and stays put. |
| **SETTINGS** | Game, Display, Graphics, Audio, Controls and Launcher tabs. **Save** writes `launcher.ini`; **Cancel** discards changes; **Restore defaults** resets everything. |
| **GAME FILES** | Shows whether the executable exists and is readable, and whether the game data is set up and verified. Select the executable, set up from your ISO, add DLC, open the saves, logs, mods and launcher folders. |
| **EXIT** | Closes the launcher. |

Keys: **Enter** = play, **Esc** = back / exit, arrows and Tab move between buttons.

### Graphics system

On first start the launcher detects the PC (graphics card and vendor, video memory, integrated or
dedicated, processor, system memory, display, DirectX 12 / Vulkan support) and shows a
**Recommended settings** screen: apply, customize, or keep your current settings.
Settings › Graphics shows the same information with **Auto-configure** and **Reset to recommended**.

| Preset | Render scale | Anti-aliasing | Texture filtering |
|---|---|---|---|
| Low | 1× | off | 4× |
| Medium | 1× | FXAA | 16× |
| High | 2× | off (2× already smooths edges) | 16× |
| Ultra | 3× | off | 16× |

Recommendations come from video memory, integrated vs dedicated graphics, laptop parts and system
memory (never from a list of card models), and lean conservative. Detection runs in a child process
(`KR2Launcher.exe --probe`) so a misbehaving driver can't crash the launcher; a registry fallback
covers the rest, and anything unknown falls back to safe settings.

### Settings (saved in `launcher.ini` next to the exe)

- **Game language**: English, French, Italian, or match Windows (menus and subtitles; voices are Japanese).
- **Game executable**: any `.exe`; relative paths are relative to the launcher. Default `bin\kr2.exe`.
- **Launch arguments**: passed to the game after the launcher's own options (yours win on conflicts).
- **Display mode / game resolution / window size / aspect / monitor**, **texture filtering**,
  **graphics API**, **fix missing character parts**, **volume / mute**, **vibration**, **controller in background**,
  **keyboard and mouse as controller**: same as v1.1, same `launcher.ini` keys, so old settings carry over.
- **Render scale** (1x-3x): draws the game at more detail. Above 1x the launcher also turns on
  `gpu.xenos.readback_resolve`; without it the game stops drawing enemies and parts of character models.
- **Background image**: any picture on your PC fills the screen (cropped to fit, never stretched).
  Empty = the built-in original artwork. No game artwork ships with the launcher.
- **Background animation**: particles, red haze and slow camera drift. Off = still image, instant transitions.
- **Launcher music**: an original ambient loop. It stops while the game runs.

## Building

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```
build.bat
```

That runs the core tests, then publishes one self-contained `KR2Launcher.exe`
(no .NET install needed on players' PCs) and copies it one folder up.

## Project layout

| Path | What |
|---|---|
| `src/Core/` | Settings file, launch planning (settings → game arguments), ISO extraction, DLC checks. No UI. |
| `src/Services/` | `GameService` (launch, setup, DLC, folders), `AmbientAudio`. |
| `src/ViewModels/` | MVVM: main screen, settings screen, small helpers (no external packages). |
| `src/Views/` | Fullscreen window, particle layer, converters. |
| `src/Themes/Styles.xaml` | Palette, typography and every control template (no default Windows styling). |
| `assets/` | Built-in background (original illustration), icon, ambient music (synthesized for this project). |
| `tests/` | Core logic tests (`dotnet run --project tests\Tests.csproj`). |

## Notes

- Antivirus: the exe carries a name, publisher, version and a Windows manifest (`asInvoker`, per-monitor DPI).
  Unsigned programs can still get false positives; signing it (e.g. SignPath Foundation for open source) is the real fix.
- Errors inside the launcher are written to `launcher-error.log` next to the exe.
