FIST OF THE NORTH STAR: KEN'S RAGE 2 - NATIVE RECOMP (LINUX / STEAM DECK)
=========================================================================

A native Linux build of the Xbox 360 game, made by static recompilation with the
ReXGlue SDK (Vulkan renderer). It is NOT an emulator, and it does NOT include the game.

This is an unofficial fan project. It is not made, endorsed or supported by Koei Tecmo,
Omega Force or Microsoft. All game content belongs to its owners.


YOU NEED
--------
- Your own copy of Fist of the North Star: Ken's Rage 2 for Xbox 360 as a disc image (.iso)
  made from your own disc. Only the USA/Europe disc is supported (title ID 4B5607E3).
- 64-bit Linux (x86-64) with a Vulkan-capable GPU and driver, or a Steam Deck.
- About 8 GB free.


FIRST-TIME SETUP
----------------
1. Extract this folder somewhere you can write to (e.g. ~/Games/KensRage2Recomp).
2. Open a terminal in that folder and run:
       ./setup.sh "/path/to/your Ken's Rage 2.iso"
   It checks that it's the supported version and extracts it into "game".
   After that the ISO isn't needed anymore.
3. Run ./play.sh


STEAM DECK
----------
1. In Desktop Mode, do the setup above (Konsole is the terminal app).
2. In Steam (Desktop Mode): Games > "Add a Non-Steam Game to My Library" > Browse,
   set the file type filter to "All Files", and pick play.sh.
3. Back in Gaming Mode, launch it from your library. The Deck's controls act as an
   Xbox controller. Settings default to 1280x720 on the Deck automatically.


SETTINGS
--------
Edit kr2.conf with any text editor (on the Deck: Desktop Mode, right-click > Open With > Kate).
Game language (english, french, italian), game resolution, render scale, fullscreen, aspect ratio, texture filtering,
volume and vibration are there, with explanations. Changes apply on the next start.
The game runs at its own 60 FPS. Press F3 in game for the FPS counter (needs a keyboard).


DLC (OPTIONAL)
--------------
If you own the DLC, run:   ./add-dlc.sh /path/to/dlc/package/files...
(the files inside your DLC download, not .zip files - unzip them first).
They install automatically the next time the game starts.


MODS
----
Files placed in the "mods" folder replace game files at the same path. See mods/README.txt.


WHERE THINGS ARE
----------------
- Saves:  bin/user/
- Logs:   bin/logs/   (include the newest log if you report a problem)
- Game:   game/       (created by setup.sh)


TROUBLESHOOTING
---------------
- "not the supported version": your disc image is a different release of the game.
- Missing character parts: keep FIX_MISSING_PARTS=true in kr2.conf.
- Low frame rate: set GAME_RESOLUTION=1280x720 in kr2.conf.
- Won't start: make sure your system has a working Vulkan driver (vulkaninfo).
- "Permission denied": run  chmod +x setup.sh play.sh add-dlc.sh bin/kr2 bin/rexglue


CREDITS AND LICENSES
--------------------
Built with the ReXGlue SDK (rexglue/rexglue-sdk on GitHub), BSD 3-Clause license.
Its license and the licenses of the libraries it ships with are in LICENSES/ReXGlue-SDK.
