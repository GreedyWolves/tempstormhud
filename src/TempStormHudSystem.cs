using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using GreedyWolves.ModUi;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace TempStormHud
{
    // Stored in VintagestoryData/ModConfig/tempstormhud.json. Edited through the settings dialog.
    public class TempStormHudConfig
    {
        // 2: OffsetX/OffsetY added (custom position set by dragging the HUD).
        // 3: ShowStability and ShowPrecipitation added (missing in older files = true).
        // 4: ShowStorm, ShowRifts, SeparateFields and the positions of the separate fields added.
        // 5: ShowDate, ShowTemperature, ShowSun and ShowWind added (missing in older files = true),
        //    Fahrenheit added (missing = false: degrees Celsius, as the game shows them).
        // 6: Compact, TilesPosition and Tiles added (compact mode).
        // 7: ShowSpeed added (missing in older files = true).
        // 8: WindowX, WindowY, WindowWidth and WindowHeight added (the settings window).
        public int ConfigVersion = 8;
        public bool ShowHud = true;
        public bool ShowStorm = true;
        public bool ShowRifts = true;
        public bool ShowStability = true;
        public bool ShowDate = true;
        public bool ShowTemperature = true;
        public bool Fahrenheit;
        public bool ShowSun = true;
        public bool ShowPrecipitation = true;
        // Text mode: a line of its own; compact mode: in place of "?" on the precipitation tile.
        public bool ShowSpeed = true;
        public bool ShowWind = true;
        // false: one field (weather on top, temporal lines below a thin line);
        // true: a weather field and a temporal field, each with its own position.
        public bool SeparateFields;

        // Position of the combined field: an EnumDialogArea name (the screen edge/corner
        // it is anchored to) and, for a custom position set by dragging, the offset from
        // that anchor in GUI units (ElementBounds.fixedOffsetX/Y). Both offsets null =
        // a preset position with the default margin.
        public string Position = "LeftTop";
        public double? OffsetX;
        public double? OffsetY;

        // The same for the separate fields. Set from the combined field when the fields are separated.
        public string WeatherPosition;
        public double? WeatherOffsetX;
        public double? WeatherOffsetY;
        public string TemporalPosition;
        public double? TemporalOffsetX;
        public double? TemporalOffsetY;

        // Compact mode: the data as tiles instead of text lines (missing = false).
        public bool Compact;
        // The corner of the default tile layout ("Arrange tiles"), a preset from the list.
        public string TilesPosition = "LeftTop";
        // Tiles dragged to their own position, by name (CompactHud.Names); the others follow the layout.
        public Dictionary<string, TilePlacement> Tiles = new Dictionary<string, TilePlacement>();

        // The settings window: distance of its center from the center of the screen, and its size (GUI units).
        public double WindowX;
        public double WindowY;
        public double WindowWidth = Theme.DefaultWidth;
        public double WindowHeight = Theme.DefaultHeight;
    }

    // A dragged tile: the anchor (EnumDialogArea name) and the offset from it in GUI units.
    public class TilePlacement
    {
        public string Position;
        public double? OffsetX;
        public double? OffsetY;
    }

    public enum HudField { Combined, Weather, Temporal }

    public class TempStormHudSystem : ModSystem
    {
        const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const string Domain = "tempstormhud:";
        const string ConfigFile = "tempstormhud.json";
        public const string HotkeyCode = "tempstormhud";
        // Space between two separate fields stacked at the same position (GUI units).
        const double StackGap = 5;

        // Positions offered in the settings dialog. Not the bottom center (the hotbar) and, since
        // 1.9.0, not the top center (the game's box with the name of the block looked at); a saved
        // top center falls back to LeftTop. Dragging there still works (a custom position).
        public static readonly EnumDialogArea[] Positions =
        {
            EnumDialogArea.LeftTop, EnumDialogArea.RightTop,
            EnumDialogArea.LeftMiddle, EnumDialogArea.RightMiddle,
            EnumDialogArea.LeftBottom, EnumDialogArea.RightBottom
        };

        ICoreClientAPI capi;
        TemporalInfo temporal;
        WeatherInfo weatherInfo;
        SunForecast sun;
        PrecipitationForecast precipitation;
        SpeedInfo speed;
        // Indexed by HudField.
        readonly HudTempStorm[] huds = new HudTempStorm[3];
        readonly EnumDialogArea[] areas = new EnumDialogArea[3];
        CompactHud compact;
        TempStormHudSettings settings;

        public TempStormHudConfig Config { get; private set; }

        // The corner of the default tile layout.
        public EnumDialogArea TilesArea { get; private set; }

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

        public override void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            LoadConfig();

            temporal = new TemporalInfo(api);
            weatherInfo = new WeatherInfo(api);
            sun = new SunForecast(api);
            precipitation = new PrecipitationForecast(api);
            speed = new SpeedInfo(api);
            settings = new TempStormHudSettings(api, this);

            foreach (HudField field in Enum.GetValues(typeof(HudField)))
            {
                GetOffsets(field, out double? offX, out double? offY);
                var hud = new HudTempStorm(api, "tempstormhud-" + field.ToString().ToLowerInvariant(), areas[(int)field], offX, offY);
                // A field can be dragged only while the settings window is open.
                hud.CanDrag = () => settings.IsOpened();
                hud.OnDragged = (area, x, y) => SetCustomPosition(field, area, x, y);
                huds[(int)field] = hud;
            }
            compact = new CompactHud(api, this, () => settings.IsOpened());

            // The hotkey code stays "tempstormhud" so players keep their key bindings.
            // Default Ctrl+L (until 1.7.0 Ctrl+Shift+T): no Shift, which is sneak and gets the player
            // off a boat, and a letter the game doesn't use alone, so holding Ctrl to sprint never
            // turns a vanilla key into this one.
            api.Input.RegisterHotKey(HotkeyCode, L("hotkey-settings"),
                GlKeys.L, HotkeyType.GUIOrOtherControls, ctrlPressed: true);
            api.Input.SetHotKeyHandler(HotkeyCode, _ =>
            {
                settings.Toggle();
                return true;
            });

            api.Event.RegisterGameTickListener(Update, 1000);
        }

        void LoadConfig()
        {
            try
            {
                Config = capi.LoadModConfig<TempStormHudConfig>(ConfigFile);
            }
            catch (Exception e)
            {
                // Keep the broken file as it is (the player may have edited it by hand);
                // it is only overwritten once a setting is changed in the dialog.
                Mod.Logger.Warning("Could not read ModConfig/{0}, using default settings: {1}", ConfigFile, e.Message);
                Config = new TempStormHudConfig();
            }

            if (Config == null)
            {
                Config = new TempStormHudConfig();
                SaveConfig();
            }

            areas[(int)HudField.Combined] = CheckPlacement(ref Config.Position, ref Config.OffsetX, ref Config.OffsetY);

            // Older files have no positions for the separate fields: they start where the combined field is.
            if (Config.WeatherPosition == null) CopyCombinedPlacement(HudField.Weather);
            if (Config.TemporalPosition == null) CopyCombinedPlacement(HudField.Temporal);
            areas[(int)HudField.Weather] = CheckPlacement(ref Config.WeatherPosition, ref Config.WeatherOffsetX, ref Config.WeatherOffsetY);
            areas[(int)HudField.Temporal] = CheckPlacement(ref Config.TemporalPosition, ref Config.TemporalOffsetX, ref Config.TemporalOffsetY);

            TilesArea = ParseArea(Config.TilesPosition, Positions);
            Config.TilesPosition = TilesArea.ToString();
            // Unknown tiles and broken positions dropped: those tiles go back to the layout.
            var tiles = new Dictionary<string, TilePlacement>();
            if (Config.Tiles != null)
            {
                foreach (var entry in Config.Tiles)
                {
                    TilePlacement p = entry.Value;
                    if (Array.IndexOf(CompactHud.Names, entry.Key) >= 0 && p != null
                        && p.OffsetX.HasValue && p.OffsetY.HasValue && IsUsable(p.OffsetX.Value) && IsUsable(p.OffsetY.Value)
                        && ParseArea(p.Position, DraggableHud.Anchors).ToString() == p.Position)
                    {
                        tiles[entry.Key] = p;
                    }
                }
            }
            Config.Tiles = tiles;

            Config.ConfigVersion = 8;
        }

        // Custom position: any of the 9 anchors plus valid offsets. Otherwise a preset
        // from the list (an unknown name falls back to LeftTop).
        static EnumDialogArea CheckPlacement(ref string position, ref double? offX, ref double? offY)
        {
            EnumDialogArea anchor = ParseArea(position, DraggableHud.Anchors);
            if (offX.HasValue && offY.HasValue && anchor.ToString() == position
                && IsUsable(offX.Value) && IsUsable(offY.Value))
            {
                return anchor;
            }

            offX = null;
            offY = null;
            EnumDialogArea area = ParseArea(position, Positions);
            position = area.ToString();
            return area;
        }

        static bool IsUsable(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        void SaveConfig()
        {
            try
            {
                capi.StoreModConfig(Config, ConfigFile);
            }
            catch (Exception e)
            {
                Mod.Logger.Warning("Could not save ModConfig/{0}: {1}", ConfigFile, e.Message);
            }
        }

        static EnumDialogArea ParseArea(string value, EnumDialogArea[] allowed)
        {
            foreach (EnumDialogArea area in allowed)
            {
                if (area.ToString() == value) return area;
            }
            return EnumDialogArea.LeftTop;
        }

        // Position of a field, as stored in the config.

        public EnumDialogArea GetArea(HudField field) => areas[(int)field];

        public bool IsCustomPosition(HudField field)
        {
            GetOffsets(field, out double? offX, out double? offY);
            return offX.HasValue && offY.HasValue;
        }

        void GetOffsets(HudField field, out double? offX, out double? offY)
        {
            switch (field)
            {
                case HudField.Weather: offX = Config.WeatherOffsetX; offY = Config.WeatherOffsetY; break;
                case HudField.Temporal: offX = Config.TemporalOffsetX; offY = Config.TemporalOffsetY; break;
                default: offX = Config.OffsetX; offY = Config.OffsetY; break;
            }
        }

        void StorePlacement(HudField field, EnumDialogArea area, double? offX, double? offY)
        {
            areas[(int)field] = area;
            switch (field)
            {
                case HudField.Weather:
                    Config.WeatherPosition = area.ToString(); Config.WeatherOffsetX = offX; Config.WeatherOffsetY = offY;
                    break;
                case HudField.Temporal:
                    Config.TemporalPosition = area.ToString(); Config.TemporalOffsetX = offX; Config.TemporalOffsetY = offY;
                    break;
                default:
                    Config.Position = area.ToString(); Config.OffsetX = offX; Config.OffsetY = offY;
                    break;
            }
        }

        void CopyCombinedPlacement(HudField field)
        {
            StorePlacement(field, ParseArea(Config.Position, DraggableHud.Anchors), Config.OffsetX, Config.OffsetY);
        }

        bool SamePlacement(HudField a, HudField b)
        {
            GetOffsets(a, out double? ax, out double? ay);
            GetOffsets(b, out double? bx, out double? by);
            return areas[(int)a] == areas[(int)b] && ax == bx && ay == by;
        }

        // Off in the world settings: nothing to show, the switches in the dialog are locked.
        public bool StormsEnabled => temporal.StormsEnabled;
        public bool StabilityEnabled => temporal.StabilityEnabled;

        // The player moved or resized the settings window.
        public void SetWindowPlacement(double x, double y, double width, double height)
        {
            Config.WindowX = x;
            Config.WindowY = y;
            Config.WindowWidth = width;
            Config.WindowHeight = height;
            SaveConfig();
        }

        // Settings changed in the dialog: saved and applied right away. The window reads them again
        // after every change.

        public void SetShowHud(bool show) => SetOption(ref Config.ShowHud, show);
        public void SetShowStorm(bool show) => SetOption(ref Config.ShowStorm, show);
        public void SetShowRifts(bool show) => SetOption(ref Config.ShowRifts, show);
        public void SetShowStability(bool show) => SetOption(ref Config.ShowStability, show);
        public void SetShowDate(bool show) => SetOption(ref Config.ShowDate, show);
        public void SetShowTemperature(bool show) => SetOption(ref Config.ShowTemperature, show);
        public void SetFahrenheit(bool on) => SetOption(ref Config.Fahrenheit, on);
        public void SetShowSun(bool show) => SetOption(ref Config.ShowSun, show);
        public void SetShowPrecipitation(bool show) => SetOption(ref Config.ShowPrecipitation, show);
        public void SetShowSpeed(bool show) => SetOption(ref Config.ShowSpeed, show);
        public void SetShowWind(bool show) => SetOption(ref Config.ShowWind, show);

        void SetOption(ref bool option, bool value)
        {
            if (option == value) return;
            option = value;
            SaveConfig();
            Update(0);
        }

        // Separating starts both fields at the position of the combined field, so they stay
        // where they were (stacked, see ApplyStack). Joining goes back to the combined field's
        // own position, which separating doesn't change.
        public void SetSeparateFields(bool separate)
        {
            if (Config.SeparateFields == separate) return;
            Config.SeparateFields = separate;
            if (separate)
            {
                foreach (HudField field in new[] { HudField.Weather, HudField.Temporal })
                {
                    CopyCombinedPlacement(field);
                    GetOffsets(field, out double? offX, out double? offY);
                    huds[(int)field].SetPlacement(areas[(int)field], offX, offY);
                }
            }
            SaveConfig();
            Update(0);
        }

        public void SetCompact(bool on)
        {
            if (Config.Compact == on) return;
            Config.Compact = on;
            KeepCorner();
            SaveConfig();
            Update(0);
        }

        // The mode just switched to takes over the corner of the other one, so the HUD stays where it was.
        // Only between presets from the lists: a mode with a dragged ("Custom") position neither
        // gives its corner nor loses its own position.
        void KeepCorner()
        {
            if (TilesCustom) return;
            HudField[] fields = Config.SeparateFields
                ? new[] { HudField.Weather, HudField.Temporal }
                : new[] { HudField.Combined };
            foreach (HudField field in fields)
            {
                // Separate fields in different corners have no common one.
                if (IsCustomPosition(field) || areas[(int)field] != areas[(int)fields[0]]) return;
            }

            if (Config.Compact)
            {
                TilesArea = areas[(int)fields[0]];
                Config.TilesPosition = TilesArea.ToString();
                return;
            }
            if (areas[(int)fields[0]] == TilesArea) return;
            foreach (HudField field in fields)
            {
                StorePlacement(field, TilesArea, null, null);
                huds[(int)field].SetPlacement(TilesArea, null, null);
            }
        }

        // Tiles dragged to their own position (the "Arrange tiles" list shows "Custom").
        public bool TilesCustom => Config.Tiles.Count > 0;

        // "Arrange tiles": the default layout in the chosen corner, dragged positions dropped.
        public void ArrangeTiles(EnumDialogArea area)
        {
            if (Array.IndexOf(Positions, area) < 0) return;
            if (area == TilesArea && !TilesCustom) return;
            TilesArea = area;
            Config.TilesPosition = area.ToString();
            Config.Tiles.Clear();
            SaveConfig();
            Update(0);
        }

        // After dragging a tile: the nearest anchor and the offset from it.
        public void SetTilePosition(string name, EnumDialogArea area, double offsetX, double offsetY)
        {
            Config.Tiles[name] = new TilePlacement { Position = area.ToString(), OffsetX = offsetX, OffsetY = offsetY };
            SaveConfig();
            Update(0);
            // So the "Arrange tiles" list shows "Custom".
            settings.Refresh();
        }

        // A preset from the list: anchored to that edge/corner with the default margin.
        public void SetPosition(HudField field, EnumDialogArea area)
        {
            if (Array.IndexOf(Positions, area) < 0) return;
            if (area == areas[(int)field] && !IsCustomPosition(field)) return;
            StorePlacement(field, area, null, null);
            SaveConfig();
            huds[(int)field].SetPlacement(area, null, null);
            Update(0);
        }

        // After dragging: the field reports the nearest anchor and its offset from it.
        void SetCustomPosition(HudField field, EnumDialogArea area, double offsetX, double offsetY)
        {
            StorePlacement(field, area, offsetX, offsetY);
            SaveConfig();
            Update(0);
            // So the position list shows "Custom".
            settings.Refresh();
        }

        void Update(float dt)
        {
            temporal.FindSystems();

            HudData data = Config.ShowHud && capi.World?.Calendar != null ? ReadData() : null;

            if (Config.Compact)
            {
                foreach (HudField field in Enum.GetValues(typeof(HudField))) Show(field, null, null);
                compact.Update(data);
                return;
            }
            compact.Hide();

            string weather = null;
            string temporalLines = null;
            if (data != null)
            {
                temporalLines = JoinLines(
                    temporal.StormLine(data.Storm),
                    TemporalInfo.RiftLine(data.Rifts),
                    TemporalInfo.StabilityLine(data.Stability));
                weather = JoinLines(
                    WeatherInfo.HeaderLine(data, Config.Fahrenheit),
                    PrecipitationForecast.Line(data.Precipitation),
                    SpeedInfo.Line(data.Speed),
                    WeatherInfo.WindLine(data.Wind));
            }

            if (!Config.SeparateFields)
            {
                // Weather on top, the temporal lines below a thin line; either one alone without the line.
                Show(HudField.Combined, weather ?? temporalLines, weather != null ? temporalLines : null);
                Show(HudField.Weather, null, null);
                Show(HudField.Temporal, null, null);
            }
            else
            {
                Show(HudField.Combined, null, null);
                Show(HudField.Weather, weather, null);
                Show(HudField.Temporal, temporalLines, null);
                ApplyStack();
            }
        }

        // Everything the HUD shows, read once per tick. Parts switched off are not read at all
        // (the forecasts scan only while shown).
        HudData ReadData()
        {
            var data = new HudData();

            // One climate lookup per tick for both the temperature and the precipitation.
            ClimateCondition conds = null;
            BlockPos pos = capi.World.Player?.Entity?.Pos.AsBlockPos;
            if (pos != null && (Config.ShowTemperature || Config.ShowPrecipitation))
            {
                conds = capi.World.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.NowValues);
            }
            // Read before the forecast makes its own lookups.
            data.Temperature = Config.ShowTemperature && conds != null ? conds.Temperature : null;

            if (Config.ShowDate) data.Date = weatherInfo.ReadDate();
            if (Config.ShowSun) data.Sun = sun.Read();
            if (Config.ShowPrecipitation) data.Precipitation = precipitation.Read(conds);
            if (Config.ShowSpeed) data.Speed = speed.Read();
            if (Config.ShowWind) data.Wind = weatherInfo.ReadWind();
            if (Config.ShowStorm) data.Storm = temporal.ReadStorm();
            if (Config.ShowRifts) data.Rifts = temporal.ReadRifts();
            if (Config.ShowStability) data.Stability = temporal.ReadStability();
            return data;
        }

        // top = null: the field is hidden.
        void Show(HudField field, string top, string bottom)
        {
            HudTempStorm hud = huds[(int)field];
            if (top == null)
            {
                if (hud.IsOpened()) hud.TryClose();
                return;
            }

            if (!hud.IsOpened()) hud.TryOpen();
            hud.CheckLayout();
            hud.SetText(top, bottom);
        }

        // Two separate fields with the same position (e.g. right after separating, or the same
        // preset chosen for both) are laid out like the combined field: weather on top, the
        // temporal field right below, together taking the place the combined field would.
        // Only computed from the fields' sizes; a field is recomposed only when its shift changes.
        void ApplyStack()
        {
            HudTempStorm weatherHud = huds[(int)HudField.Weather];
            HudTempStorm temporalHud = huds[(int)HudField.Temporal];
            double weatherShift = 0;
            double temporalShift = 0;
            bool weatherFixed = false;

            if (weatherHud.IsOpened() && temporalHud.IsOpened() && SamePlacement(HudField.Weather, HudField.Temporal))
            {
                double hW = weatherHud.Height;
                double hT = temporalHud.Height;
                switch (VerticalPart(areas[(int)HudField.Weather]))
                {
                    case 0: // top: weather keeps the top edge
                        temporalShift = hW + StackGap;
                        break;
                    case 2: // bottom: the temporal field keeps the bottom edge
                        weatherShift = -(hT + StackGap);
                        break;
                    default: // middle: both around the common center
                        double total = hW + StackGap + hT;
                        weatherShift = (hW - total) / 2;
                        temporalShift = (hW + StackGap) / 2;
                        break;
                }
                // The vanilla coordinates box places itself below the first opened GUI aligned
                // RightTop: only the lower field keeps that alignment, so the box goes below both.
                weatherFixed = areas[(int)HudField.Weather] == EnumDialogArea.RightTop;
            }

            weatherHud.SetStack(weatherShift, weatherFixed);
            temporalHud.SetStack(temporalShift, false);
        }

        // 0 = top, 1 = middle, 2 = bottom row of the 3x3 anchor grid.
        static int VerticalPart(EnumDialogArea area) => Array.IndexOf(DraggableHud.Anchors, area) / 3;

        static string JoinLines(params string[] lines)
        {
            string result = null;
            foreach (string line in lines)
            {
                if (line == null) continue;
                result = result == null ? line : result + "<br>" + line;
            }
            return result;
        }

        // Text and formatting helpers shared by the HUD lines.

        internal static string L(string key, params object[] args) => Lang.Get(Domain + key, args);

        static string cultureLocale;
        static CultureInfo culture = CultureInfo.InvariantCulture;

        // Number formatting follows the game's language (e.g. "18.0" in English, "18,0" in Polish).
        // Lang.Get formats with the thread's culture, so numbers are formatted here beforehand.
        internal static CultureInfo Culture
        {
            get
            {
                string locale = Lang.CurrentLocale;
                if (locale != cultureLocale)
                {
                    cultureLocale = locale;
                    try { culture = CultureInfo.GetCultureInfo(locale ?? ""); }
                    catch (CultureNotFoundException) { culture = CultureInfo.InvariantCulture; }
                }
                return culture;
            }
        }

        internal static string FormatTime(double days, float hoursPerDay)
        {
            if (days <= 0) return L("time-moment");
            if (days >= 1) return L("time-days", days.ToString("0.0", Culture));
            return FormatHours(days * hoursPerDay);
        }

        internal static string FormatHours(double hours)
        {
            if (hours <= 0) return L("time-moment");
            int h = (int)hours;
            int m = (int)((hours - h) * 60);
            return L("time-hours", h.ToString(Culture), m.ToString("00", Culture));
        }

        // Reads a property or a field (public or private) of a game object.
        internal static object Get(object obj, string name)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(name, BF);
            if (p != null) return p.GetValue(obj);
            FieldInfo f = t.GetField(name, BF);
            return f?.GetValue(obj);
        }

        // Called by the other GreedyWolves mods (src/lib/Shared.cs): all of them share one settings
        // window. Null until the mod has started.
        public object SharedSettings() => settings?.Share();

        public override void Dispose()
        {
            settings?.Dispose();
            foreach (HudTempStorm hud in huds)
            {
                hud?.TryClose();
                hud?.Dispose();
            }
            compact?.Dispose();
            base.Dispose();
        }
    }
}
