# Better Weapon Presets: instructions for agents

BepInEx 5 / Harmony mod for the game Nuclear Option: a window with saved loadouts in the aircraft selection menu. `README.md` describes the features. Code and documents are in English.

This is a fork. Issues and PRs belong to `polachp/BetterWeaponPresets` (`gh ... -R polachp/BetterWeaponPresets`), never to the upstream repos.

## Layout

- `BetterWeaponPresets/BetterWeaponPresets.csproj`: the only project. `AssemblyName` is also the plugin GUID and the config file name, `Product` is the displayed plugin name, `Version` is the only place with the version.
- `BetterWeaponPresets/Plugin.cs`: all the code.
  - `Plugin`: entry point, config, takeover of the old config file, `OnGUI`.
  - `MenuRefs`: access to private fields of the game's menu.
  - `LoadoutData`: the content of one saved loadout. Its color and order are read and written separately, so `Save` does not touch them.
  - `PresetIO`: saves, loads and lists loadouts in the config file, and holds the state of the open menu (highlighted, loaded and current loadout).
  - `Patch_*`: Harmony patches of `LoadoutSelector` and `Spawner`.
  - `PresetMenuUI`: the IMGUI window.

## Names

- **Loadout:** weapons, fuel and livery of an aircraft, in the `LOADOUTS` window. This mod.
- **Targeting preset:** the filter of the TARGET SELECTION panel. The mod Better Targeting, not this one.

Settings, window texts, log messages and documents say "loadout", never a bare "preset". The class and method names in the code (`PresetIO`, `SavePreset`) and the config key `ActivePreset` are older and stay.

## Build check

From the repo root:

```
dotnet build BetterWeaponPresets/BetterWeaponPresets.csproj -c Release -p:OutputPath=bin/check/
```

It resolves the game and Unity references from the installed game and writes only to `BetterWeaponPresets/bin/` and `BetterWeaponPresets/obj/` (both ignored by git). It must end with 0 errors. Warning MSB3277 about `System.IO.Compression` is expected. There are no automated tests.

## Deploy

The same command without `-p:OutputPath` writes `BepInEx/plugins/BetterWeaponPresets/BetterWeaponPresets.dll` in the game folder. The game must not be running, because it locks the DLL. Do not redirect the output with `GameDirectory`: the references are resolved from it.

## Unattended agents must not

- deploy to the game folder or write anything else there (never leave out `-p:OutputPath`),
- start the game,
- edit the game's config files (`BepInEx/config/`).

In-game testing is the owner's. Every PR lists what to test in the game and what could not be verified.

## Pitfalls

- **Names given as strings:** the compiler does not check `[HarmonyPatch(..., "Name")]`, `FieldRefAccess("name")` and `GetMethod("Name")`. After a game update verify each one in the installed DLL: `C:/Development/NuclearOption/_dl/tools/ilspycmd.exe -t LoadoutSelector "<game>/NuclearOption_Data/Managed/Assembly-CSharp.dll"`, and the same for `AircraftSelectionMenu`. The decompiled file in `_dl/decomp` can be older than the installed game.
- **Config format:** saved loadouts are sections `[Aircraft:<unitName>:<name>]` with the keys `Saved`, `Fuel`, `Livery`, `Hardpoint_<n>` (the weapon's `jsonKey`), `Color` (`Mixed`, `Air`, `Ground`, `Sea`; missing = `Mixed`) and `Order` (place in the list from 1; missing or 0 = from an older version, `ListPresets` numbers those first, by name). `DEFAULT` has no `Color` and `Order`. A new key must also be read in `DeletePreset`, otherwise it stays in the file. Existing files must keep loading, so do not rename sections or keys, and do not change the GUID.
- **F1:** the Configuration Manager lists every bound entry. Bind loadout entries only through `PresetIO.Get` and `Set`, which hide them. The one visible heading is `Loadouts`.
- **Switch:** `Loadouts / Show the LOADOUTS window` was `General / Enabled` up to 1.2.0. `Plugin.BindEnabled` takes the value over and removes the old key.
- **Config takeover:** the mod was called `NO_Loadouts` up to 1.1.0. `Plugin.TakeOverOldConfig` copies `NO_Loadouts.cfg` when the new file does not exist. It must run before the first `Config.Bind`, which creates the new file.
- **Weapon keys** can disappear in a game update. The hardpoint then loads empty.
- **Cargo:** a loadout stores the mount (`UnitCargo`), not the vehicles in it. The game keeps those only in `GameManager.aircraftCustomization`, for the current session.
- **`DEFAULT` section** is the `Last flown` loadout. Only a successful `Spawner.RequestSpawnAtAirbase` may write it, never loading a loadout or a change in the menu. The section name stays because of old config files.
- **Game defaults:** `LoadoutSelector.LoadDefaults` prefers `GameManager.aircraftCustomization`, the player's last change in the menu. `PrepareGameDefault` removes that entry to get the real defaults. `Plugin.GAMEDEFAULT` marks them as active in the window, it is not a config section.
- **IMGUI clicks:** set `_click` instead of acting directly. A click that changes the number of controls in the middle of an event makes IMGUI throw.
- **MonoMod.Backports:** the game does not ship it. If a package change brings it in, `$"..."` strings compile against it and throw `FileNotFoundException` at runtime. After changing packages, `grep -c MonoMod.Backports BetterWeaponPresets/bin/check/BetterWeaponPresets.dll` must print 0.

## Docs to update with a behavior change

- `README.md`: features and usage.
- `CHANGELOG.md`: every change the player notices.

## Issue area labels

- `area:core`: plugin code, csproj
