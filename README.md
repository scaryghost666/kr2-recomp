# kr2-recomp
Unofficial native PC port of Fist of the North Star: Ken's Rage 2 (Xbox 360) via ReXGlue static recompilation. Bring your own disc, no game files included. 
FIST OF THE NORTH STAR: KEN'S RAGE 2 - NATIVE PC RECOMP
=======================================================

A native Windows version of the Xbox 360 game, made by static recompilation with the
ReXGlue SDK. It is NOT an emulator, and it does NOT include the game.

This is an unofficial fan project. It is not made, endorsed or supported by Koei Tecmo,
Omega Force or Microsoft. All game content belongs to its owners.


YOU NEED
--------
- Your own copy of Fist of the North Star: Ken's Rage 2 for Xbox 360, as a disc image (.iso)
  made from your own disc. Only the USA/Europe disc is supported (title ID 4B5607E3).
  Other versions will be refused by the launcher.
- Windows 10 or 11, 64-bit.
- A graphics card with DirectX 12.
- Microsoft Visual C++ 2015-2022 Redistributable (x64). If it's missing, the launcher
  shows a "Get VC++ runtime" button that opens Microsoft's official download.
- About 8 GB of free space for the game files.


FIRST-TIME SETUP
----------------
1. Extract this whole folder somewhere (not inside Program Files).
2. Run KR2Launcher.exe.
3. Click "Set up from ISO..." and choose your Ken's Rage 2 disc image.
   The launcher checks that it's the supported version, then extracts it into the
   "game" folder. This takes a few minutes. After that the ISO isn't needed anymore.
4. Click LAUNCH.


DLC (OPTIONAL)
--------------
If you own the DLC, click "Add DLC..." and select the DLC package files (the files
inside your DLC download, not .zip files - unzip them first). They install
automatically the next time the game starts. DLC for other games is refused.


CONTROLS AND HOTKEYS
--------------------
- Xbox-compatible controllers work out of the box.
- F4      Settings menu. To leave fullscreen while playing: F4 > "ui" > untick fullscreen.
- Alt+F4  Quit.
- Fullscreen and window size for the next start are set in the launcher.


MODS
----
Files placed in the "mods" folder replace game files at the same path.
See mods\README.txt. Turn mods on/off with "Load mods" in the launcher.


WHERE THINGS ARE
----------------
- Saves:   bin\user\
- Logs:    bin\logs\   (include the newest log if you report a problem)
- Game:    game\       (created by the setup)


TROUBLESHOOTING
---------------
- "not the supported version": your disc image is a different release of the game.
- Nothing happens / missing DLL errors: install the Visual C++ Redistributable (x64).
- Graphics glitches: the launcher's default Extra arguments include
  --xenos.allow_invalid_fetch_constants=true, which fixes missing character parts.
  Keep it unless told otherwise.


CREDITS AND LICENSES
--------------------
- Built with the ReXGlue SDK (rexglue/rexglue-sdk on GitHub), BSD 3-Clause license.
  Its license and the licenses of the libraries it ships with (SDL3, FFmpeg, Dear ImGui,
  spdlog, and others) are in LICENSES\ReXGlue-SDK.
- The launcher and its wallpaper (an original illustration) were made for this project.
