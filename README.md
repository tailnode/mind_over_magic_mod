# Mind Over Magic: Portrait Status

A BepInEx 5 plugin for the Windows Steam version of Mind Over Magic. It displays character portraits, health, mana and conviction in a separate status window.

- The status window starts hidden; F10 toggles it by default.
- F9 opens the settings window, where the toggle key and numeric font size can be changed. Settings persist in BepInEx's configuration directory.
- The 待办清单 tab supports adding, editing, deleting, reordering and marking tasks complete. Drag the ≡ handle to reorder. The list is stored in the plugin configuration separately for each school (identified by the game's school GUID). Manual and automatic saves of the same school share a list.
- The inventory search row has a 列表/紧凑 toggle. Compact mode displays category headings in four columns without totals; expanded items retain the game's normal entries. While searching, the original list layout is used so search results remain accessible.
- Restart the game after installing or updating the DLL.

The source is in `PortraitStatus/PortraitStatus.cs`. It references the installed game's managed assemblies and BepInEx 5, including Harmony. The local compiler response file contains machine-specific game paths and is intentionally not tracked. The game assemblies, BepInEx, the decompiler, build outputs and generated files are not included in this repository.

The default numeric font size is 20. Existing customized values are preserved when upgrading. New functionality should be verified in-game, including Chinese input and settings persistence.
