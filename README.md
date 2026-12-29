# School Toolkit for Mind Over Magic

[简体中文](README.zh-CN.md)

School Toolkit is a BepInEx 5 quality-of-life mod for the Windows Steam version of **Mind Over Magic**. Press **F9** for settings and **F10** to toggle the status panel. The status panel starts hidden, and its shortcut is configurable.

## Install or update

1. Install **BepInEx 5 for Windows x64** and start the game once so BepInEx can initialize. [BepInEx installation guide](https://docs.bepinex.dev/articles/user_guide/installation/index.html)
2. Close the game. Extract the `SchoolToolkit` release ZIP into the folder containing `mindovermagic.exe`. The plugin uses the existing `BepInEx/plugins/PortraitStatus/PortraitStatus.dll` path so upgrades replace the previous DLL and retain settings.
3. Launch the game and press **F9**. Click **English** or **中文** at the top. The mod remembers your choice. New installs and existing configurations without a language setting start in Chinese.

The language choice covers mod text and task names inside the Batch Assign menu. The native game interface, character names, and game warnings still follow the game's language setting.

## Features

| Feature | How to use it |
| --- | --- |
| Status and social panels | Press **F10**. Sort by conviction, target conviction, health, mana, or level. Click a portrait to select the character. Use **Social** to view shared-activity preferences. |
| To-do list | Open **F9 → To-Do** to add, edit, complete, or reorder entries. Each school has its own list. |
| Batch task assignment | Select multiple objects, right-click a task button, and choose a character. **Batch Assign** in the selection panel also lists tasks that have already been marked. The picker shows how many tasks each character can accept. Eligible tasks join the game's immediate task list and preserve existing orders. |
| Schedules and character lists | Use **<** and **>** to shift schedules by an hour, or **Copy** to make a custom schedule. Drag characters to a custom schedule's group selector and right-click members to remove them. Click a character in the schedule, group, or disallowed-meals panel to open their details. |
| Building rulers | Use **F9 → Rulers** to place rulers by length, spacing, and count. In edit mode, drag to move a ruler or right-click to remove it. Rulers last for the current school session. |
| Batch deconstruction | Use **Connected** or **Box Select** in the deconstruction tool. The current filter applies and the mod asks for confirmation before issuing orders. |
| Inventory and crafting | Use **List / Compact** next to inventory search to switch layouts. Hold **Shift** to expand multiple categories in Compact view. Crafting queues and recipe lists show current finished-item stock. |

## Troubleshooting and uninstall

- If **F9** does nothing, check `BepInEx/LogOutput.log` for `School Toolkit` and look for load or patch errors. Include the game build, mod version, BepInEx version, and relevant log excerpt when reporting a problem.
- To uninstall, close the game and remove `BepInEx/plugins/PortraitStatus/PortraitStatus.dll`. Keep `BepInEx/config/local.portraitstatus.cfg` if you want to retain settings and school to-do lists.

## Build and test

You need the Windows game installation, BepInEx 5, and the .NET 10 SDK. From PowerShell in the repository root:

```powershell
$env:MOM_GAME_DIR = 'D:\SteamLibrary\steamapps\common\MindOverMagic'
.\PortraitStatus\build.ps1 -GameDir $env:MOM_GAME_DIR
dotnet run --project tests
```

The build references your installed game assemblies and writes `PortraitStatus/PortraitStatus.dll`. The test runner exercises the built DLL without launching Unity. See the [test guide](tests/README.md) for coverage and the in-game checklist.

[Release notes and Nexus Mods description](docs/NEXUSMODS.md)
