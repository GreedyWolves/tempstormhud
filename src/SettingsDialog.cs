using System;
using System.Collections.Generic;
using GreedyWolves.ModUi;
using Vintagestory.API.Client;

namespace TempStormHud
{
    // What the settings window shows, opened with the mod's hotkey: three pages (general, temporal,
    // weather). The window itself is the shared library in src/lib. Every change is saved and
    // applied right away.
    public partial class TempStormHudSettings
    {
        const string Icons = "tempstormhud:textures/icons/";

        readonly TempStormHudSystem system;
        readonly UiSettingsWindow window;

        public TempStormHudSettings(ICoreClientAPI capi, TempStormHudSystem system)
        {
            this.system = system;
            TempStormHudConfig config = system.Config;
            var placement = new UiPlacement
            {
                X = config.WindowX, Y = config.WindowY, Width = config.WindowWidth, Height = config.WindowHeight
            };
            window = new UiSettingsWindow(capi, new UiWindowSpec
            {
                Id = "tempstormhud",
                // One window with the other GreedyWolves mods, each with its own group of pages.
                Family = "greedywolves",
                Order = 10,
                ComposerName = "tempstormhud-window",
                HotkeyCode = TempStormHudSystem.HotkeyCode,
                Icon = Icons + "precip-sun.svg",
                Texts = Texts,
                Pages = Pages,
                Placement = placement,
                PlacementChanged = () => system.SetWindowPlacement(placement.X, placement.Y, placement.Width, placement.Height)
            });
            InitTest(capi);
        }

        public bool IsOpened() => window.IsOpened();

        public void Toggle() => window.Toggle();

        // Shows the current settings again (e.g. "Custom" after a field was dragged).
        public void Refresh() => window.Refresh();

        // For the other mods of the family.
        public object Share() => window.Share();

        public void Dispose() => window.Dispose();

        // Only in test versions: a page with a long list and time measurements (a file that is not in
        // the repository). Without it these calls are not compiled at all.
        partial void InitTest(ICoreClientAPI capi);
        partial void AddTestPage(List<UiPage> pages);

        static string L(string key) => TempStormHudSystem.L(key);

        static UiTexts Texts() => new UiTexts
        {
            Title = L("settings-title"),
            Search = L("settings-search"),
            Results = L("settings-results"),
            // The placeholder is filled in by the window.
            NoResults = TempStormHudSystem.L("settings-no-results", "{0}"),
            FooterLeft = L("settings-saved"),
            FooterRight = L("settings-drag-hint")
        };

        UiPage[] Pages()
        {
            var pages = new List<UiPage>
            {
                new UiPage { Id = "general", Name = L("settings-tab-general"), Icon = Icons + "precip-sun.svg", Settings = General() },
                new UiPage { Id = "temporal", Name = L("settings-tab-temporal"), Icon = Icons + "storm-active.svg", Settings = Temporal() },
                new UiPage { Id = "weather", Name = L("settings-tab-weather"), Icon = Icons + "precip-cloud.svg", Settings = Weather() }
            };
            AddTestPage(pages);
            return pages.ToArray();
        }

        UiSetting[] General()
        {
            TempStormHudConfig config = system.Config;
            var settings = new List<UiSetting>
            {
                Switch("show", () => config.ShowHud, system.SetShowHud),
                Switch("compact", () => config.Compact, system.SetCompact),
                // Here, not on the Weather page: nobody would look for the speed there (author).
                Switch("show-speed", () => config.ShowSpeed, system.SetShowSpeed)
            };
            if (config.Compact)
            {
                // Choosing a corner lays all the tiles out there again.
                settings.Add(Placement("arrange", system.TilesArea, system.TilesCustom, system.ArrangeTiles));
            }
            else
            {
                settings.Add(Switch("separate", () => config.SeparateFields, system.SetSeparateFields));
                if (!config.SeparateFields) settings.Add(Position(HudField.Combined));
            }
            return settings.ToArray();
        }

        UiSetting[] Temporal()
        {
            TempStormHudConfig config = system.Config;
            var settings = new List<UiSetting>
            {
                Switch("show-storm", () => config.ShowStorm, system.SetShowStorm, system.StormsEnabled),
                Switch("show-rifts", () => config.ShowRifts, system.SetShowRifts),
                Switch("show-stability", () => config.ShowStability, system.SetShowStability, system.StabilityEnabled)
            };
            if (!config.Compact && config.SeparateFields) settings.Add(Position(HudField.Temporal));
            return settings.ToArray();
        }

        UiSetting[] Weather()
        {
            TempStormHudConfig config = system.Config;
            var settings = new List<UiSetting>
            {
                Switch("show-date", () => config.ShowDate, system.SetShowDate),
                Switch("show-temperature", () => config.ShowTemperature, system.SetShowTemperature),
                Switch("fahrenheit", () => config.Fahrenheit, system.SetFahrenheit),
                Switch("show-sun", () => config.ShowSun, system.SetShowSun),
                Switch("show-precipitation", () => config.ShowPrecipitation, system.SetShowPrecipitation),
                Switch("show-wind", () => config.ShowWind, system.SetShowWind)
            };
            if (!config.Compact && config.SeparateFields) settings.Add(Position(HudField.Weather));
            return settings.ToArray();
        }

        // Name and description: settings-<id> and settings-<id>-desc in the language files.
        // available = false: the world settings turn the feature off. The switch is then locked and
        // shown as off; the saved setting stays as it was for other worlds.
        static UiSetting Switch(string id, Func<bool> get, Action<bool> set, bool available = true)
        {
            return UiSetting.Switch(id, L("settings-" + id), L("settings-" + id + "-desc"), get, set,
                available ? null : L("settings-locked"));
        }

        UiSetting Position(HudField field)
        {
            return Placement("position", system.GetArea(field), system.IsCustomPosition(field), area => system.SetPosition(field, area));
        }

        // The presets, plus "Custom" while something has a dragged position (choosing a preset goes
        // back to it with the default margin; choosing "Custom" changes nothing).
        static UiSetting Placement(string id, EnumDialogArea current, bool custom, Action<EnumDialogArea> onSelect)
        {
            EnumDialogArea[] positions = TempStormHudSystem.Positions;
            string[] names = new string[positions.Length + (custom ? 1 : 0)];
            for (int i = 0; i < positions.Length; i++) names[i] = L("position-" + positions[i].ToString().ToLowerInvariant());
            if (custom) names[positions.Length] = L("position-custom");
            int selected = custom ? positions.Length : Math.Max(0, Array.IndexOf(positions, current));

            return UiSetting.Choice(id, L("settings-" + id), L("settings-" + id + "-desc"), names, () => selected,
                i => { if (i < positions.Length) onSelect(positions[i]); });
        }
    }
}
