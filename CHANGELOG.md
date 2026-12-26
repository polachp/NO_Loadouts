# Changelog

## 1.3.0

### Changed
- Clear names: a saved entry is called a "loadout" everywhere. "Preset" is left for the targeting presets of the mod Better Targeting. The name of the mod stays
- F1 has one heading, `Loadouts`, with the switch `Show the LOADOUTS window`. It replaces `General / Enabled`, whose value is taken over
- F1 no longer lists the saved loadouts of each aircraft. They stay in the config file as before

## 1.2.0

### Changed
- The mod is called Better Weapon Presets (before: NO_Loadouts). The loadouts from `NO_Loadouts.cfg` are taken over on the first start

## 1.1.0

### Added
- Colors for loadouts: Mixed, Air, Ground and Sea
- A new loadout gets a name with the next free number, such as `Air 2`
- `Default` loads the game's own loadout of the aircraft

### Changed
- `Edit` replaces `Rename` and changes the name and color
- Loadouts are listed from the oldest to the newest

## 1.0.1

### Added
- New `LOADOUTS` window with `Last flown`, `(changed)`, `Save`, `Undo`, `Save as new`, `Rename` and `Delete`

### Fixed
- Loading a loadout overwrote the last used one
- The highlighted loadout was not always the one on the aircraft
- The tooltip stayed on the screen
- With the mod disabled, the game's default loadouts did not load

## 1.0.0

First version of this fork of [NO-LoadoutPresets](https://github.com/RudrNaik/NO-LoadoutPresets), built for the current game version.
