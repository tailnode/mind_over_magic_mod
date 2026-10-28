# Mind Over Magic: Portrait Status

A BepInEx 5 plugin for the Windows Steam version of Mind Over Magic. It adds health, mana and conviction bars below character portraits.

- The bars start hidden; F10 toggles them by default.
- F9 opens the settings window, where the toggle key and numeric font size can be changed. Settings persist in BepInEx's configuration directory.
- The 待办清单 tab supports adding, editing, deleting, reordering and marking tasks complete. Drag the ≡ handle to reorder. The list is stored in the plugin configuration separately for each school (identified by the game's school GUID). Manual and automatic saves of the same school share a list.
- Restart the game after installing or updating the DLL.

The source is in `PortraitStatus/PortraitStatus.cs`. It references the installed game's managed assemblies and BepInEx 5, including Harmony. The local compiler response file contains machine-specific game paths and is intentionally not tracked. The game assemblies, BepInEx, the decompiler, build outputs and generated files are not included in this repository.

The default numeric font size is 20. Existing customized values are preserved when upgrading. New functionality should be verified in-game, including Chinese input and settings persistence.
