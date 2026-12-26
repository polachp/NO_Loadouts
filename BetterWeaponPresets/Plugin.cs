using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterWeaponPresets
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ConfigFile Cfg = null!;
        internal static ManualLogSource Log = null!;
        internal static ConfigEntry<bool> Enabled = null!;

        // Section of the last flown loadout. The name comes from older versions and must stay.
        internal const string LASTFLOWN = "DEFAULT";

        // Marks the game's default loadout as active. Not a section, and brackets cannot be in a loadout name.
        internal const string GAMEDEFAULT = "[Default]";

        private void Awake()
        {
            Cfg = Config;
            Log = Logger;

            // Before the first Bind, which creates the new file.
            TakeOverOldConfig(Config);

            Enabled = BindEnabled(Config);

            new Harmony(MyPluginInfo.PLUGIN_GUID).PatchAll();
        }

        // Up to 1.2.0 the switch was General / Enabled. Its value is taken over and the old key removed.
        internal static ConfigEntry<bool> BindEnabled(ConfigFile config)
        {
            // One save at the end, so that the file never has the old key removed and the new one not set.
            config.SaveOnConfigSet = false;

            ConfigEntry<bool> old = config.Bind("General", "Enabled", true);
            config.Remove(old.Definition);

            ConfigEntry<bool> enabled = config.Bind(
                "Loadouts",
                "Show the LOADOUTS window",
                true,
                "Shows the LOADOUTS window in the aircraft selection menu, where you save and load the weapons, fuel and livery of each aircraft; when off, the game behaves as without the mod."
            );

            // True is the default, also when there is no old key.
            if (!old.Value)
                enabled.Value = false;

            config.SaveOnConfigSet = true;
            config.Save();

            return enabled;
        }

        // The mod was called NO_Loadouts up to 1.1.0.
        // An error stops the mod on purpose: with an empty new file the old loadouts would never be taken over.
        internal static void TakeOverOldConfig(ConfigFile config)
        {
            string oldPath = Path.Combine(Path.GetDirectoryName(config.ConfigFilePath), "NO_Loadouts.cfg");

            if (File.Exists(config.ConfigFilePath) || !File.Exists(oldPath))
                return;

            File.Copy(oldPath, config.ConfigFilePath);
            config.Reload();

            Log.LogInfo($"Took over the loadouts from {oldPath}");
        }

        private void OnGUI()
        {
            if (!Enabled.Value)
                return;

            PresetMenuUI.Draw();
        }
    }

    internal static class MenuRefs
    {
        internal static readonly AccessTools.FieldRef<LoadoutSelector, Slider> FuelLevel =
            AccessTools.FieldRefAccess<LoadoutSelector, Slider>("fuelLevel");

        internal static readonly AccessTools.FieldRef<LoadoutSelector, TMP_Dropdown> LiveryDropdown =
            AccessTools.FieldRefAccess<LoadoutSelector, TMP_Dropdown>("liveryDropdown");

        internal static readonly AccessTools.FieldRef<LoadoutSelector, List<ValueTuple<LiveryKey, string>>> LiveryOptions =
            AccessTools.FieldRefAccess<LoadoutSelector, List<ValueTuple<LiveryKey, string>>>("liveryOptions");

        internal static readonly AccessTools.FieldRef<LoadoutSelector, List<WeaponSelector>> WeaponSelectors =
            AccessTools.FieldRefAccess<LoadoutSelector, List<WeaponSelector>>("weaponSelectors");

        internal static readonly AccessTools.FieldRef<AircraftSelectionMenu, Aircraft> PreviewAircraft =
            AccessTools.FieldRefAccess<AircraftSelectionMenu, Aircraft>("previewAircraft");

        internal static readonly AccessTools.FieldRef<AircraftSelectionMenu, LoadoutSelector> LoadoutSelectorRef =
            AccessTools.FieldRefAccess<AircraftSelectionMenu, LoadoutSelector>("loadoutSelector");
    }

    // The names are config values and the start of automatic preset names.
    internal enum LoadoutColor { Mixed, Air, Ground, Sea }

    // The loadout of one config section. Color and order are separate, saving a loadout does not touch them.
    internal sealed class LoadoutData
    {
        internal const int MaxHardpoints = 20;

        internal float Fuel = 1f;
        internal string Livery = "";
        internal readonly string[] Weapons = Enumerable.Repeat("", MaxHardpoints).ToArray();

        // The tolerance covers the rounding of the fuel level in the config file.
        internal bool Same(LoadoutData other) =>
            Math.Abs(Fuel - other.Fuel) < 0.001f &&
            Livery == other.Livery &&
            Weapons.SequenceEqual(other.Weapons);
    }

    // "Preset" in the code is a saved loadout. Texts for the player say "loadout".
    internal static class PresetIO
    {
        // The Configuration Manager (F1) must not list the saved loadouts.
        private static readonly ConfigDescription Hidden = new("", null, new BrowsableAttribute(false));

        // State of the open menu: the aircraft, the highlighted preset,
        // the loadout right after the last load or save, and the loadout now.
        internal static AircraftDefinition LoadedDef;
        internal static string Active = Plugin.LASTFLOWN;
        internal static string Summary = "";
        private static LoadoutData _loaded;
        private static LoadoutData _current;

        // The patches of LoadDefaults leave the method alone.
        internal static bool LoadingGameDefault;

        internal static bool Changed => !_current.Same(_loaded);

        private const string ActiveKey = "ActivePreset";
        private const string SavedKey = "Saved";
        private const string FuelKey = "Fuel";
        private const string LiveryKey = "Livery";
        private const string ColorKey = "Color";
        private const string OrderKey = "Order";

        private static string HpKey(int i) => $"Hardpoint_{i}";

        internal static string Norm(string preset)
        {
            preset = Regex.Replace(
                (preset ?? "").Trim(),
                @"[=\r\n\t\\\""'\[\]]",
                "_"
            );

            return preset.Length == 0
                ? Plugin.LASTFLOWN
                : preset;
        }
        
        private static ConfigEntry<T> Entry<T>(
            string section,
            string key,
            T def
        )
        {
            var cfg = Plugin.Cfg;
            var saveOnConfigSet = cfg.SaveOnConfigSet;
            cfg.SaveOnConfigSet = false;
            try
            {
                return cfg.Bind(section, key, def, Hidden);
            }
            finally
            {
                cfg.SaveOnConfigSet = saveOnConfigSet;
            }
        }

        internal static T Get<T>(
            string section,
            string key,
            T def
        ) => Entry(section, key, def).Value;
        
        internal static void Set<T>(
            string section,
            string key,
            T def,
            T value
        )
        {
            var cfg = Plugin.Cfg;
            var saveOnConfigSet = cfg.SaveOnConfigSet;
            cfg.SaveOnConfigSet = false;
            try
            {
                cfg.Bind(section, key, def, Hidden).Value = value;
            }
            finally
            {
                cfg.SaveOnConfigSet = saveOnConfigSet;
            }
        }

        internal static string BaseSection(AircraftDefinition def) =>
            $"Aircraft:{def.unitName}";

        internal static string PresetSection(
            AircraftDefinition def,
            string preset
        ) => $"{BaseSection(def)}:{Norm(preset)}";

        // The preset the player selected last. Older versions wrote DEFAULT here too.
        internal static string GetSelectedPreset(AircraftDefinition def) =>
            Norm(Get(BaseSection(def), ActiveKey, Plugin.LASTFLOWN));

        internal static void SetSelectedPreset(
            AircraftDefinition def,
            string preset
        ) => Set(
            BaseSection(def),
            ActiveKey,Plugin.LASTFLOWN, Norm(preset)
        );

        internal static bool IsSaved(AircraftDefinition def,string preset)
        {
            if (preset == Plugin.LASTFLOWN)
                return true;

            return Get(PresetSection(def, preset),SavedKey,false);
        }

        internal static LoadoutData Read(AircraftDefinition def, string preset)
        {
            string section = PresetSection(def, preset);

            if (!Get(section, SavedKey, false))
                return null;

            var data = new LoadoutData
            {
                Fuel = Get(section, FuelKey, 1f),
                Livery = Get(section, LiveryKey, "")
            };

            for (int i = 0; i < LoadoutData.MaxHardpoints; i++)
                data.Weapons[i] = Get(section, HpKey(i), "");

            return data;
        }

        internal static void Write(AircraftDefinition def, string preset, LoadoutData data)
        {
            string section = PresetSection(def, preset);

            Set(section, SavedKey, false, true);
            Set(section, FuelKey, 1f, data.Fuel);
            Set(section, LiveryKey, "", data.Livery);

            for (int i = 0; i < LoadoutData.MaxHardpoints; i++)
                Set(section, HpKey(i), "", data.Weapons[i]);

            Plugin.Cfg.Save();
        }

        private static LoadoutData Capture(LoadoutSelector loadSelect)
        {
            var data = new LoadoutData { Fuel = Mathf.Clamp01(MenuRefs.FuelLevel(loadSelect).value) };

            int livery = MenuRefs.LiveryDropdown(loadSelect).value;
            var liveries = MenuRefs.LiveryOptions(loadSelect);

            if ((uint)livery < (uint)liveries.Count)
                data.Livery = liveries[livery].Item1.ToString();

            var selectors = MenuRefs.WeaponSelectors(loadSelect);

            for (int i = 0; i < selectors.Count; i++)
                data.Weapons[i] = selectors[i].GetValue()?.jsonKey ?? "";

            return data;
        }

        internal static void UpdateCurrent(AircraftSelectionMenu menu)
        {
            _current = Capture(MenuRefs.LoadoutSelectorRef(menu));
            Summary = BuildSummary(menu);
        }

        // The menu now shows the active preset without changes.
        internal static void MarkLoaded(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            LoadedDef = def;
            UpdateCurrent(menu);
            _loaded = _current;
        }

        // The menu opened. False: nothing was flown yet and the game should load its defaults.
        internal static bool LoadOnOpen(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            LoadoutData flown = Read(def, Plugin.LASTFLOWN);
            string selected = GetSelectedPreset(def);

            Active = flown != null &&
                selected != Plugin.LASTFLOWN &&
                Read(def, selected)?.Same(flown) == true
                    ? selected
                    : Plugin.LASTFLOWN;

            if (flown != null && Apply(menu, flown))
                return true;

            PrepareGameDefault(menu, def);
            Active = Plugin.LASTFLOWN;
            return false;
        }

        // Without this LoadDefaults loads what the player last changed in this menu,
        // and keeps the weapons on hardpoints that the default loadout does not list.
        private static void PrepareGameDefault(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            GameManager.aircraftCustomization.Remove(def);

            foreach (WeaponSelector selector in MenuRefs.WeaponSelectors(MenuRefs.LoadoutSelectorRef(menu)))
                selector.SetValue(null);
        }

        internal static void LoadGameDefault(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            PrepareGameDefault(menu, def);
            Active = Plugin.GAMEDEFAULT;
            LoadingGameDefault = true;

            try
            {
                MenuRefs.LoadoutSelectorRef(menu).LoadDefaults();
            }
            finally
            {
                LoadingGameDefault = false;
            }

            menu.StartCoroutine(RebuildWeaponsNextFrame(menu, MenuRefs.PreviewAircraft(menu)));
        }

        internal static LoadoutColor GetColor(AircraftDefinition def, string preset) =>
            Get(PresetSection(def, preset), ColorKey, LoadoutColor.Mixed);

        private static void SetColor(AircraftDefinition def, string preset, LoadoutColor color) =>
            Set(PresetSection(def, preset), ColorKey, LoadoutColor.Mixed, color);

        // 0: saved by a version without order.
        private static int GetOrder(AircraftDefinition def, string preset) =>
            Get(PresetSection(def, preset), OrderKey, 0);

        private static void SetOrder(AircraftDefinition def, string preset, int order) =>
            Set(PresetSection(def, preset), OrderKey, 0, order);

        internal static void LoadPreset(AircraftSelectionMenu menu, AircraftDefinition def, string preset)
        {
            LoadoutData data = Read(def, preset);

            if (data == null && preset == Plugin.LASTFLOWN)
            {
                // Without data the patches of LoadDefaults do the rest.
                MenuRefs.LoadoutSelectorRef(menu).LoadDefaults();
                return;
            }

            if (data == null || !Apply(menu, data))
                return;

            Select(def, preset);
            MarkLoaded(menu, def);

            Plugin.Log.LogInfo($"[Loadouts] Loaded {preset}:{def.unitName}");
        }

        internal static void SavePreset(AircraftSelectionMenu menu, AircraftDefinition def, string preset)
        {
            UpdateCurrent(menu);
            Write(def, preset, _current);
            Select(def, preset);
            MarkLoaded(menu, def);

            Plugin.Log.LogInfo($"[Loadouts] Saved {preset}:{def.unitName}");
        }

        internal static void Undo(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            if (Apply(menu, _loaded))
                MarkLoaded(menu, def);
        }

        internal static void SaveNewPreset(AircraftSelectionMenu menu, AircraftDefinition def, string preset, LoadoutColor color)
        {
            List<string> presets = ListPresets(def); // The first one is Last flown.

            // An overwritten preset keeps its place.
            if (!presets.Contains(preset))
                SetOrder(def, preset, presets.Skip(1).Select(p => GetOrder(def, p)).DefaultIfEmpty().Max() + 1);

            SetColor(def, preset, color);
            SavePreset(menu, def, preset);
        }

        // Moves the stored values, so unsaved changes in the menu stay unsaved.
        internal static void EditPreset(AircraftDefinition def, string from, string to, LoadoutColor color)
        {
            SetColor(def, to, color);

            if (from == to)
            {
                Plugin.Cfg.Save();
                return;
            }

            bool selected = GetSelectedPreset(def) == from;

            SetOrder(def, to, GetOrder(def, from));
            Write(def, to, Read(def, from));
            DeletePreset(def, from);

            if (selected)
            {
                SetSelectedPreset(def, to);
                Plugin.Cfg.Save();
            }

            if (Active == from)
                Active = to;
            else if (Active == to)
                _loaded = Read(def, to); // Overwritten: the aircraft now differs from it.

            Plugin.Log.LogInfo($"[Loadouts] Renamed {from} to {to}:{def.unitName}");
        }

        private static void Select(AircraftDefinition def, string preset)
        {
            Active = preset;

            if (preset == Plugin.LASTFLOWN || preset == GetSelectedPreset(def))
                return;

            SetSelectedPreset(def, preset);
            Plugin.Cfg.Save();
        }

        private static bool Apply(AircraftSelectionMenu menu, LoadoutData data)
        {
            var loadSelect = MenuRefs.LoadoutSelectorRef(menu);

            if (loadSelect == null)
                return false;

            Aircraft preview = MenuRefs.PreviewAircraft(menu);

            if (preview == null || preview.weaponManager == null)
                return false;

            var sets = preview.weaponManager.hardpointSets;

            if (sets == null)
                return false;

            var weaponSelectors = MenuRefs.WeaponSelectors(loadSelect);

            int n = Math.Min(weaponSelectors.Count,sets.Length);

            for (int i = 0; i < n; i++)
            {
                string key = data.Weapons[i];

                WeaponMount resolved = null;

                if (!string.IsNullOrEmpty(key))
                {
                    resolved = sets[i]
                        .weaponOptions?
                        .Find(w =>
                            w != null &&
                            w.jsonKey == key);

                    if (resolved == null)
                    {
                        resolved = Resources
                            .FindObjectsOfTypeAll<WeaponMount>()
                            .FirstOrDefault(w =>
                                w != null &&
                                w.jsonKey == key);

                        if (resolved != null)
                        {
                            Plugin.Log.LogInfo(
                                $"[Loadouts] Resolved unrestricted weapon '{key}' globally."
                            );
                        }
                    }

                    if (resolved != null &&
                        !sets[i].weaponOptions.Contains(resolved))
                    {
                        sets[i].weaponOptions.Add(resolved);

                        Plugin.Log.LogInfo(
                            $"[Loadouts] Injected unrestricted weapon '{resolved.jsonKey}' into hardpoint {i}."
                        );
                    }
                }

                weaponSelectors[i].SetValue(resolved);
            }

            loadSelect.UpdateWeapons(true);

            var fuelSlider =MenuRefs.FuelLevel(loadSelect);

            if (fuelSlider != null)
            {
                fuelSlider.SetValueWithoutNotify(Mathf.Clamp01(data.Fuel));

                loadSelect.ChangeFuelLevel();
            }

            ApplyLivery(loadSelect, data.Livery);

            menu.StartCoroutine(RebuildWeaponsNextFrame(menu,preview));

            return true;
        }

        internal static System.Collections.IEnumerator RebuildWeaponsNextFrame(AircraftSelectionMenu menu, Aircraft aircraft)
        {
            yield return null;

            var wm = aircraft.weaponManager;

            if (wm == null)
                yield break;

            wm.RemoveWeapons();
            wm.SpawnWeapons();

            var method =typeof(AircraftSelectionMenu).GetMethod("AircraftSelectionMenu_OnChange", BindingFlags.NonPublic | BindingFlags.Instance);

            method?.Invoke(menu, null);
        }

        private static void ApplyLivery(LoadoutSelector loadSelect, string wantLiveryKey)
        {
            var opts = MenuRefs.LiveryOptions(loadSelect);

            if (opts.Count == 0)
                return;

            int idx = opts.FindIndex(o => o.Item1.ToString() == wantLiveryKey);

            // The other faction's liveries are not offered: keep the one the dropdown shows.
            if (idx >= 0)
                MenuRefs.LiveryDropdown(loadSelect).SetValueWithoutNotify(idx);

            loadSelect.SelectLivery();
        }

        internal static void DeletePreset(AircraftDefinition def, string preset )
        {
            preset = preset?.Trim();

            if (string.IsNullOrWhiteSpace(preset) || preset == Plugin.LASTFLOWN)
            {
                return;
            }

            string section = PresetSection(def, preset);
            
            Get(section, SavedKey, false);
            Get(section, FuelKey, 1f);
            Get(section, LiveryKey, "");
            Get(section, ColorKey, LoadoutColor.Mixed);
            Get(section, OrderKey, 0);
            
            for (var i = 0; i < 20; i++)
            {
                Get(section, HpKey(i), "");
            }

            foreach (var k in Plugin.Cfg.Keys.ToArray())
            {
                if (string.Equals(k.Section,section,StringComparison.Ordinal))
                {
                    Plugin.Cfg.Remove(k);
                }
            }

            if (string.Equals(GetSelectedPreset(def),preset,StringComparison.Ordinal))
            {
                SetSelectedPreset(def, Plugin.LASTFLOWN);
            }

            Plugin.Cfg.Save();
            Plugin.Cfg.Reload();
        }

        internal static List<string> ListPresets(AircraftDefinition def)
        {
            HashSet<string> names = new(StringComparer.Ordinal)
            {
                    Plugin.LASTFLOWN
            };

            try
            {
                string path = Plugin.Cfg.ConfigFilePath;

                if (File.Exists(path))
                {
                    string prefix = $"[{BaseSection(def)}:";

                    foreach (string line in File.ReadLines(path))
                    {
                        if (!line.StartsWith(prefix,StringComparison.Ordinal))
                            continue;

                        if (!line.EndsWith("]",StringComparison.Ordinal))
                            continue;

                        string name = line.Substring(prefix.Length, line.Length -prefix.Length -1).Trim();

                        if (name.Length != 0)
                            names.Add(name);
                    }
                }
            }
            catch
            {
            }

            List<string> list = new() { Plugin.LASTFLOWN };

            List<string> rest = new();

            foreach (string p in names)
            {
                if (p == Plugin.LASTFLOWN)
                    continue;

                if (IsSaved(def, p))
                    rest.Add(p);
            }

            rest = rest.OrderBy(p => GetOrder(def, p)).ThenBy(p => p, StringComparer.Ordinal).ToList();

            // Give presets from older versions a fixed place, so that a new name does not move them.
            if (rest.Any(p => GetOrder(def, p) == 0))
            {
                for (int i = 0; i < rest.Count; i++)
                    SetOrder(def, rest[i], i + 1);
            }

            list.AddRange(rest);

            return list;
        }

        private static string BuildSummary(AircraftSelectionMenu menu)
        {
            var selectors = MenuRefs.WeaponSelectors(MenuRefs.LoadoutSelectorRef(menu));
            var sets = MenuRefs.PreviewAircraft(menu).weaponManager.hardpointSets;
            var counts = new Dictionary<string, int>();

            for (int i = 0; i < selectors.Count; i++)
            {
                WeaponMount mount = selectors[i].GetValue();

                if (mount == null)
                    continue;

                // Missiles and bombs: count the rounds. mountName has the rounds of one mount in it.
                bool rounds = mount.info != null && mount.info.weaponPrefab != null && mount.ammo > 0;
                string name = rounds ? mount.info.weaponName : mount.mountName;

                counts.TryGetValue(name, out int count);
                counts[name] = count + sets[i].hardpoints.Count * (rounds ? mount.ammo : 1);
            }

            string weapons = counts.Count == 0
                ? "No weapons"
                : string.Join("\n", counts.Select(c => c.Value == 1 ? c.Key : $"{c.Value}x {c.Key}"));

            return $"{weapons}\nFuel {Mathf.RoundToInt(_current.Fuel * 100f)} %";
        }
    }

    [HarmonyPatch(typeof(LoadoutSelector), "LoadDefaults")]
    internal static class Patch_LoadDefaults
    {
        static bool Prefix(LoadoutSelector __instance)
        {
            return !PresetMenuUI.TryGetMenu(__instance, out var menu, out var def) ||
                PresetIO.LoadingGameDefault ||
                !PresetIO.LoadOnOpen(menu, def);
        }

        // Runs also when the prefix skipped the game's method.
        static void Postfix(LoadoutSelector __instance)
        {
            if (!PresetMenuUI.TryGetMenu(__instance, out var menu, out var def))
                return;

            PresetIO.MarkLoaded(menu, def);
            PresetMenuUI.Attach(menu);

            Plugin.Log.LogInfo($"[Loadouts] Loaded {PresetIO.Active}:{def.unitName}");
        }
    }

    [HarmonyPatch]
    internal static class Patch_LoadoutChanged
    {
        static IEnumerable<MethodBase> TargetMethods() => new[]
        {
            AccessTools.Method(typeof(LoadoutSelector), nameof(LoadoutSelector.UpdateWeapons)),
            AccessTools.Method(typeof(LoadoutSelector), nameof(LoadoutSelector.ChangeFuelLevel)),
            AccessTools.Method(typeof(LoadoutSelector), nameof(LoadoutSelector.SelectLivery))
        };

        static void Postfix(LoadoutSelector __instance)
        {
            if (PresetMenuUI.TryGetMenu(__instance, out var menu, out _))
                PresetIO.UpdateCurrent(menu);
        }
    }

    [HarmonyPatch(typeof(Spawner), "RequestSpawnAtAirbase")]
    internal static class Patch_SaveLastFlown
    {
        static void Postfix(ref UniTask<bool> __result, AircraftDefinition definition, LiveryKey livery, Loadout playerLoadout, float fuelLevel)
        {
            if (!Plugin.Enabled.Value)
                return;

            var data = new LoadoutData { Fuel = fuelLevel, Livery = $"{livery}" };

            for (int i = 0; i < playerLoadout.mounts.Count; i++)
                data.Weapons[i] = playerLoadout.mounts[i].WeaponMount?.jsonKey ?? "";

            __result = SaveWhenSpawned(__result, definition, data);
        }

        // The server can refuse the spawn, so save only after it answers.
        internal static async UniTask<bool> SaveWhenSpawned(UniTask<bool> spawn, AircraftDefinition def, LoadoutData data)
        {
            bool spawned = await spawn;

            if (spawned)
            {
                try
                {
                    PresetIO.Write(def, Plugin.LASTFLOWN, data);
                    Plugin.Log.LogInfo($"[Loadouts] Saved last flown:{def.unitName}");
                }
                catch (Exception e)
                {
                    // A failed save must not keep the menu open after the spawn.
                    Plugin.Log.LogError($"[Loadouts] Failed to save last flown: {e}");
                }
            }

            return spawned;
        }
    }

    internal static class PresetMenuUI
    {
        private enum Prompt { None, SaveAsNew, Edit, Delete }

        private const float Width = 280f;
        private const float StripeWidth = 5f;
        private const float RightMargin = 5f;

        internal static AircraftSelectionMenu Menu;
        internal static bool Dirty;

        // Runs at the end of the window: IMGUI throws if a click changes the layout in the middle of an event.
        private static Action _click;

        private static Prompt _prompt;
        private static string _editing = "";
        private static string _name = "";
        private static bool _nameTyped;
        private static LoadoutColor _color;
        private static bool _confirmOverwrite;
        private static Rect _rect = new(0, 0, Width, 200);
        private static float _desiredH;
        private static List<string> _presets = [];
        private static Dictionary<string, LoadoutColor> _colors = [];

        private static GUIStyle _window, _row, _presetRow, _activeRow, _form, _title, _text, _changed, _button, _defaultButton, _chip, _primary, _danger, _field, _line;

        // False when the mod is disabled or the selector is not in the aircraft selection menu.
        internal static bool TryGetMenu(LoadoutSelector loadSelect, out AircraftSelectionMenu menu, out AircraftDefinition def)
        {
            menu = Plugin.Enabled.Value ? loadSelect.GetComponentInParent<AircraftSelectionMenu>() : null;
            def = menu != null && MenuRefs.PreviewAircraft(menu) != null ? menu.GetSelectedType() : null;
            return def != null;
        }

        internal static void Attach(AircraftSelectionMenu menu)
        {
            Menu = menu;
            Dirty = true;
            _prompt = Prompt.None;
        }

        internal static void Draw()
        {
            AircraftSelectionMenu menu = Menu;
            if (menu == null || !menu.isActiveAndEnabled || MenuRefs.PreviewAircraft(menu) == null) return;

            AircraftDefinition def = menu.GetSelectedType();
            if (def == null || def != PresetIO.LoadedDef) return;

            if (Dirty)
            {
                _presets = PresetIO.ListPresets(def);
                _colors = _presets.Skip(1).ToDictionary(p => p, p => PresetIO.GetColor(def, p));
                Dirty = false;
            }

            CreateStyles();

            _rect.height = _desiredH;
            _rect.y = Screen.height * 0.2f;
            _rect.x = Screen.width - Width - RightMargin;

            GUI.Window(2082, _rect, _ => Window(menu, def), GUIContent.none, _window);
        }

        private static void CreateStyles()
        {
            if (_window != null && _window.normal.background != null)
                return;

            GUIStyle label = GUI.skin.label;

            _window = Style(label, 0x20262B, 0xE8ECEF, 12);
            _row = Style(label, 0x2C343A, 0xE8ECEF, 7, 0x3A454D);
            _activeRow = Style(label, 0x3B474F, 0xE8ECEF, 7);
            _form = Style(label, 0x2C343A, 0xE8ECEF, 7);
            _row.padding.left = _activeRow.padding.left = _form.padding.left = 7 + (int)StripeWidth;
            _presetRow = new GUIStyle(_row) { fontStyle = FontStyle.Bold };
            _defaultButton = new GUIStyle(_row) { padding = new RectOffset(7, 7, 2, 2), fontSize = 11 };
            _chip = new GUIStyle(_row) { padding = new RectOffset(18, 4, 3, 3), margin = new RectOffset(1, 1, 2, 2), wordWrap = false };
            _button = Style(label, 0x46525A, 0xE8ECEF, 5, 0x5A6972);
            _primary = Style(label, 0xFFD45E, 0x20262B, 5, 0xFFE08A);
            _danger = Style(label, 0xA33C3C, 0xE8ECEF, 5, 0xBF4B4B);
            _button.alignment = _primary.alignment = _danger.alignment = TextAnchor.MiddleCenter;
            _field = Style(GUI.skin.textField, 0x11161A, 0xE8ECEF, 5);
            _line = Style(label, 0x3D474E, 0xE8ECEF, 0);
            _line.margin = new RectOffset(0, 0, 6, 6);

            _text = new GUIStyle(label) { wordWrap = true };
            _text.normal.textColor = _text.hover.textColor = Rgb(0xE8ECEF);
            _title = new GUIStyle(_text) { fontStyle = FontStyle.Bold };
            _changed = new GUIStyle(_text) { wordWrap = false };
            _changed.normal.textColor = _changed.hover.textColor = Rgb(0xFFD45E);
        }

        private static Color Rgb(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private static GUIStyle Style(GUIStyle source, int background, int text, int padding, int? hover = null)
        {
            var style = new GUIStyle(source)
            {
                padding = new RectOffset(padding, padding, padding, padding),
                border = new RectOffset(),
                wordWrap = true
            };

            GUIStyleState[] states = { style.normal, style.hover, style.active, style.focused, style.onNormal, style.onHover, style.onActive, style.onFocused };
            Texture2D normal = Solid(background);
            Texture2D hovered = hover == null ? normal : Solid(hover.Value);

            foreach (GUIStyleState state in states)
            {
                state.background = normal;
                state.textColor = Rgb(text);
            }

            style.hover.background = style.active.background = hovered;
            return style;
        }

        private static Texture2D Solid(int rgb)
        {
            // Without the flags Unity would unload the texture with the scene.
            var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, Rgb(rgb));
            texture.Apply();
            return texture;
        }

        private static Color StripeColor(LoadoutColor color) => Rgb(color switch
        {
            LoadoutColor.Air => 0x6BB8F5,
            LoadoutColor.Ground => 0x6CBF72,
            LoadoutColor.Sea => 0x1D8FA8,
            _ => 0xA3ADB4
        });

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void Stripe(Color color)
        {
            Rect rect = GUILayoutUtility.GetLastRect();
            Fill(new Rect(rect.x, rect.y, StripeWidth, rect.height), color);
        }

        private static void Frame(int rgb)
        {
            Rect rect = GUILayoutUtility.GetLastRect();
            Color color = Rgb(rgb);

            Fill(new Rect(rect.x, rect.y, rect.width, 1f), color);
            Fill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), color);
            Fill(new Rect(rect.x, rect.y, 1f, rect.height), color);
            Fill(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), color);
        }

        private static void Window(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"LOADOUTS <color=#9AA6AE>{def.unitName}</color>", _title);

            bool isDefault = PresetIO.Active == Plugin.GAMEDEFAULT;

            if (GUILayout.Button("Default", _defaultButton, GUILayout.ExpandWidth(false)))
                _click = () => PresetIO.LoadGameDefault(menu, def);

            Frame(isDefault ? 0xDFE6EA : 0x64727B);
            GUILayout.EndHorizontal();

            // No row below is on the aircraft then, so show it here.
            if (isDefault)
                DrawActiveRow(menu, def, Plugin.GAMEDEFAULT, "Default", Rgb(0x59656D));

            foreach (string preset in _presets)
            {
                bool lastFlown = preset == Plugin.LASTFLOWN;
                string label = lastFlown ? "Last flown" : preset;
                Color stripe = lastFlown ? Rgb(0x59656D) : StripeColor(_colors[preset]);

                if (preset == PresetIO.Active)
                {
                    DrawActiveRow(menu, def, preset, label, stripe);
                }
                else if (_prompt == Prompt.Edit && _editing == preset)
                {
                    GUILayout.BeginVertical(_form);
                    DrawForm(menu, def);
                    GUILayout.EndVertical();
                    Stripe(stripe);
                }
                else
                {
                    if (GUILayout.Button(label, lastFlown ? _row : _presetRow))
                    {
                        _click = () =>
                        {
                            if (_prompt != Prompt.Edit)
                                _prompt = Prompt.None;

                            PresetIO.LoadPreset(menu, def, preset);
                        };
                    }

                    Stripe(stripe);
                }

                if (lastFlown)
                    GUILayout.Box(GUIContent.none, _line, GUILayout.Height(1f));
            }

            if (_prompt == Prompt.SaveAsNew)
            {
                GUILayout.BeginVertical(_form);
                DrawForm(menu, def);
                GUILayout.EndVertical();
            }
            else if (GUILayout.Button("+ Save as new", _button))
            {
                _click = OpenSaveAsNew;
            }

            GUILayout.EndVertical();

            if (Event.current.type == EventType.Repaint)
                _desiredH = GUILayoutUtility.GetLastRect().yMax + _window.padding.bottom;

            Action click = _click;
            _click = null;
            click?.Invoke();
        }

        private static void DrawActiveRow(AircraftSelectionMenu menu, AircraftDefinition def, string preset, string label, Color stripe)
        {
            bool named = preset != Plugin.LASTFLOWN && preset != Plugin.GAMEDEFAULT;

            GUILayout.BeginVertical(_activeRow);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _title);

            if (PresetIO.Changed)
                GUILayout.Label("(changed)", _changed, GUILayout.ExpandWidth(false));

            GUILayout.EndHorizontal();
            GUILayout.Label(PresetIO.Summary, _text);

            if (_prompt == Prompt.Edit && _editing == preset)
            {
                DrawForm(menu, def);
            }
            else if (_prompt == Prompt.Delete)
            {
                DrawDeletePrompt(menu, def, preset);
            }
            else if (PresetIO.Changed)
            {
                GUILayout.BeginHorizontal();

                if (named && GUILayout.Button("Save", _primary))
                    _click = () => PresetIO.SavePreset(menu, def, preset);

                if (GUILayout.Button("Undo", _button))
                    _click = () => PresetIO.Undo(menu, def);

                GUILayout.EndHorizontal();
            }
            else if (named)
            {
                GUILayout.BeginHorizontal();

                if (GUILayout.Button("Edit", _button))
                    _click = () => OpenEdit(preset);

                if (GUILayout.Button("Delete", _button))
                    _click = () => _prompt = Prompt.Delete;

                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();
            Frame(0xDFE6EA);
            Stripe(stripe);
        }

        private static void DrawDeletePrompt(AircraftSelectionMenu menu, AircraftDefinition def, string preset)
        {
            GUILayout.Label($"Delete '{preset}' and load Last flown?", _text);
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("Delete", _danger))
            {
                _click = () =>
                {
                    _prompt = Prompt.None;
                    Dirty = true;
                    PresetIO.DeletePreset(def, preset);
                    PresetIO.LoadPreset(menu, def, Plugin.LASTFLOWN);

                    Plugin.Log.LogInfo($"[Loadouts] Deleted {preset}:{def.unitName}");
                };
            }

            if (GUILayout.Button("Cancel", _button))
                _click = () => _prompt = Prompt.None;

            GUILayout.EndHorizontal();
        }

        // Color, name and buttons, for a new preset and for Edit.
        private static void DrawForm(AircraftSelectionMenu menu, AircraftDefinition def)
        {
            GUILayout.BeginHorizontal();

            foreach (LoadoutColor color in Enum.GetValues(typeof(LoadoutColor)))
            {
                if (GUILayout.Button(color.ToString(), _chip, GUILayout.ExpandWidth(false)))
                    _click = () => PickColor(color);

                Rect rect = GUILayoutUtility.GetLastRect();
                Fill(new Rect(rect.x + 4f, rect.center.y - 5f, 10f, 10f), StripeColor(color));

                if (color == _color)
                    Frame(0xDFE6EA);
            }

            GUILayout.EndHorizontal();

            string previous = _name;
            _name = GUILayout.TextField(_name, 32, _field);

            if (_name != previous)
            {
                _nameTyped = true;
                _click = () => _confirmOverwrite = false;
            }

            string target = PresetIO.Norm(_name);

            if (_confirmOverwrite)
                GUILayout.Label($"'{target}' already exists. Overwrite it?", _text);

            GUILayout.BeginHorizontal();

            // An empty name and DEFAULT both mean the last flown section.
            GUI.enabled = target != Plugin.LASTFLOWN;
            if (GUILayout.Button(_confirmOverwrite ? "Overwrite" : _prompt == Prompt.Edit ? "OK" : "Save", _primary))
                _click = () => ConfirmForm(menu, def, target);
            GUI.enabled = true;

            if (GUILayout.Button("Cancel", _button))
                _click = () => _prompt = Prompt.None;

            GUILayout.EndHorizontal();
        }

        private static void ConfirmForm(AircraftSelectionMenu menu, AircraftDefinition def, string target)
        {
            bool sameName = _prompt == Prompt.Edit && target == _editing;

            if (!sameName && !_confirmOverwrite && _presets.Contains(target))
            {
                _confirmOverwrite = true;
                return;
            }

            if (_prompt == Prompt.SaveAsNew)
                PresetIO.SaveNewPreset(menu, def, target, _color);
            else
                PresetIO.EditPreset(def, _editing, target, _color);

            _prompt = Prompt.None;
            Dirty = true;
        }

        private static void OpenSaveAsNew()
        {
            _prompt = Prompt.SaveAsNew;
            _nameTyped = false;
            PickColor(LoadoutColor.Mixed);
        }

        private static void OpenEdit(string preset)
        {
            _prompt = Prompt.Edit;
            _editing = _name = preset;
            _color = _colors[preset];
            _confirmOverwrite = false;
        }

        private static void PickColor(LoadoutColor color)
        {
            _color = color;

            if (_prompt != Prompt.SaveAsNew || _nameTyped)
                return;

            _name = NextName(color, _presets);
            _confirmOverwrite = false;
        }

        internal static string NextName(LoadoutColor color, List<string> presets)
        {
            int number = 1;

            while (presets.Contains($"{color} {number}"))
                number++;

            return $"{color} {number}";
        }
    }
}
