# Project guide

This repository contains a Windows Steam mod for Mind Over Magic. The user prefers Chinese explanations. Make changes in the workspace and keep the game playable while developing.

## Project structure

- `PortraitStatus/PortraitStatus.cs` is the BepInEx 5 plugin, portrait UI patches and settings panel. The plugin ID is `local.portraitstatus`.
- The game installation is currently `D:\Program Files (x86)\Steam\steamapps\common\MindOverMagic`. Its managed DLLs are in `mindovermagic_Data\Managed`; BepInEx libraries are in `BepInEx\core`. Check that these paths still exist before relying on them.
- The installed plugin is `BepInEx\plugins\PortraitStatus\PortraitStatus.dll` under the game directory. Game files are outside the writable workspace and modifying them requires the appropriate sandbox approval.
- `.dotnet`, `ilspy`, `inspector`, generated DLLs and `PortraitStatus/build.rsp` are local tools or build artifacts and are ignored. Do not commit game assemblies, generated files or user configuration.

## Development

- The existing local build uses the installed .NET SDK's Roslyn compiler and game-managed DLL references. When `PortraitStatus/build.rsp` exists, run from the repository root, adjusting the SDK version if necessary:

  ```powershell
  dotnet 'C:\Program Files\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll' '@PortraitStatus\build.rsp'
  ```

- If the response file is absent, recreate it locally with `/nostdlib+`, `/target:library`, the plugin source and output path, references to the game's managed DLLs, and references to `BepInEx.dll` and `0Harmony.dll` in `BepInEx\core`. Do not commit the machine-specific response file. Compile against the game's managed assemblies, not an arbitrary modern .NET runtime.
- The status bars start hidden; F10 is the default toggle and F9 opens settings. The panel is intended to host future features. Persist user preferences through BepInEx configuration and preserve custom settings when changing defaults or migrating configuration.
- Keep the Chinese panel legible and consistent with the game's dark, muted-gold and burgundy style. Test GUI states including hover, focus and drag. Keep clicks, drags and scrolling on the panel from reaching the game; changes to input handling must not block normal play outside it.
- Game classes and layouts can change with updates. Inspect the installed assemblies before patching game behavior, and keep Harmony patches narrow. `inspector` and `ilspy` may be present locally but are not repository dependencies.

## Verification and installation

- Compile after code changes. When possible, test in the game: load a save, open the panel with F9, toggle the bars, test settings persistence across a restart, and check that interactions with the panel do not affect the world behind it. Say explicitly when in-game testing has not been performed.
- Do not interrupt or close the user's running game. Windows can lock the installed plugin DLL; if replacement fails, ask the user to save and exit before retrying. Installing an updated DLL requires a game restart.
- Use Git to preserve useful milestones; do not overwrite or discard the user's uncommitted work. Avoid modifying saves or game data during development unless the user asks.
