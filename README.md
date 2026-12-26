# Better Weapon Presets

Save your weapon loadouts in Nuclear Option and load them with one click.

The mod adds a `LOADOUTS` window to the aircraft selection menu. Each aircraft has its own list of saved loadouts, and a loadout stores the weapons, fuel and livery.

Targeting presets (`AUTO`, `AIR`, `GND`, `SAM`, `CUSTOM` in the TARGET SELECTION panel) are a different thing and belong to the mod Better Targeting.

![The LOADOUTS window for the CI-22 Cricket: Last flown, the loadout Ground 1 with a green stripe, and Mixed 1 in a light frame with its weapons, fuel and the Edit and Delete buttons](docs/loadouts-window.png)
![The same window with the Default loadout framed in its own box above Last flown, and the loadouts Ground 1 with a green, Mixed 1 with a gray and Air 1 with a light blue stripe](docs/default-and-colors.png)

## Features

- **One-click loading:** click a saved loadout and its weapons, fuel and livery are on the aircraft. A light frame marks the loadout that is on the aircraft now and shows its weapons and fuel.
- **Colors and numbered names:** mark a loadout as Mixed, Air, Ground or Sea. The color is a stripe on its row, and a new loadout gets a name such as `Air 2` by itself.
- **Last flown:** the loadout you last took off with is saved for each aircraft and is ready when you open the menu again.
- **Default:** one button brings back the game's own loadout of the aircraft.
- **Changed, Save, Undo:** after you change the loadout you loaded, the window shows `(changed)`. You decide whether to save the change or undo it. A saved loadout is never overwritten without your click.
- **Edit and delete:** change the name and color at any time. Deleting asks for confirmation.

## Installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx) ([instructions](https://docs.google.com/document/d/16aRWcrkt89YEn9_THwe9Fxo7AYPLE9SYSab_Y929dvE)).
2. Remove older versions of this mod from `BepInEx/plugins/`: `NO_Loadouts` and the original Loadout Presets. They change the same menu and do not work side by side.
3. Put `BetterWeaponPresets.dll` into `BepInEx/plugins/BetterWeaponPresets/`. To get the DLL, see [Build](#build).

## Keeping your old loadouts

**From NO_Loadouts:** nothing to do. On the first start the mod copies `BepInEx/config/NO_Loadouts.cfg` to `BetterWeaponPresets.cfg`. The old file stays as it is and is not used any more.

**From the original Loadout Presets:** close the game and copy the old file in `BepInEx/config/` to `BetterWeaponPresets.cfg` in the same folder, before the first start of this mod. The old file is `com.nikkorap.spiny.loadoutpresets.cfg` or, for older versions, `com.nikkorap.loadoutpresets.cfg`.

Loadouts from the original mod are Mixed and keep their order. A saved weapon that no longer exists in the game loads as an empty hardpoint.

## Usage

Open the aircraft selection menu. The window is on the right side of the screen.

- **A row in the list:** click it to load it. Loadouts are listed from the oldest to the newest.
- **`+ Save as new`:** saves what is on the aircraft now. Pick a color; the name is filled in with the next free number until you type your own. An existing name is overwritten only after you confirm it.
- **`Edit`:** changes the name and color of the framed loadout, not its weapons, fuel or livery.
- **`Delete`:** deletes the framed loadout after you confirm it, and loads `Last flown`.
- **`Save`:** overwrites the saved loadout with your changes. **`Undo`** puts the loaded loadout back.
- **`Last flown`:** saved when the aircraft spawns, and loaded when you open the menu. If it equals the saved loadout you selected last, that one is framed instead. Until you fly the aircraft, it is the game's default loadout.
- **`Default`** (top right): loads the game's default loadout, with a random livery as the game does. It is shown in its own box above the list and never changes a saved loadout.

The colors are gray (Mixed), light blue (Air), green (Ground) and dark turquoise (Sea). They are only labels.

The characters `=` `\` `"` `'` `[` `]` in a name are replaced with `_`. The name `DEFAULT` is reserved.

To turn the mod off, press F1 (needs the Configuration Manager plugin) and switch off `Loadouts` / `Show the LOADOUTS window`, or set it to `false` in `BepInEx/config/BetterWeaponPresets.cfg`. The game then behaves as without the mod.

## Compatibility and limits

- **Unrestricted Weapons:** loadouts made with it can be loaded without it. The weapons that it allowed are then left out.
- **Cargo containers:** a loadout stores only the container, not the vehicles inside it.
- **Liveries:** a livery that your faction does not have is not applied.

Report problems in the [issues](https://github.com/polachp/BetterWeaponPresets/issues).

## Build

`dotnet build BetterWeaponPresets/BetterWeaponPresets.csproj -c Release` builds against the installed game and deploys to `BepInEx/plugins/BetterWeaponPresets/BetterWeaponPresets.dll`. If the game is not in the default Steam folder, add `-p:GameDirectory="<path>"`.

To build without touching the game folder, add `-p:OutputPath=bin/check/`. The DLL is then in `BetterWeaponPresets/bin/check/`.

## Credits

Based on [NOLoadoutPresets](https://github.com/nikkorap/NOLoadoutPresets) by Nikkorap, the original mod, and its fork [NO-LoadoutPresets](https://github.com/RudrNaik/NO-LoadoutPresets) by RudrNaik.
