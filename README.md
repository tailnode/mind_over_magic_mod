# Mind Over Magic: Portrait Status

A BepInEx 5 plugin for the Windows Steam version of Mind Over Magic. It adds health, mana and conviction bars below character portraits.

- The bars start hidden; F8 toggles them.
- F9 opens the settings window, where the toggle key and numeric font size can be changed. Settings persist in BepInEx's configuration directory.
- Restart the game after installing or updating the DLL.

The source is in `PortraitStatus/PortraitStatus.cs`. It references the installed game's managed assemblies and BepInEx 5, including Harmony. The local compiler response file contains machine-specific game paths and is intentionally not tracked. The game assemblies, BepInEx, the decompiler, build outputs and generated files are not included in this repository.

The current version was compiled locally, but its settings panel and font-size changes still need in-game verification.
