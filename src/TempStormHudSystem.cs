using System;
using System.Globalization;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace TempStormHud
{
    // Stored in VintagestoryData/ModConfig/tempstormhud.json. Edited through the settings dialog.
    public class TempStormHudConfig
    {
        // 2: OffsetX/OffsetY added (custom position set by dragging the HUD).
        // 3: ShowStability and ShowPrecipitation added (missing in older files = true).
        public int ConfigVersion = 3;
        public bool ShowHud = true;
        public bool ShowStability = true;
        public bool ShowPrecipitation = true;
        // EnumDialogArea name: the screen edge/corner the HUD is anchored to.
        public string Position = "LeftTop";
        // Custom position: offset from the anchor in GUI units (ElementBounds.fixedOffsetX/Y).
        // Both null = a preset position with the default margin.
        public double? OffsetX;
        public double? OffsetY;
    }

    public class TempStormHudSystem : ModSystem
    {
        const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const string Domain = "tempstormhud:";
        const string ConfigFile = "tempstormhud.json";
        public const string HotkeyCode = "tempstormhud";

        // Positions offered in the settings dialog (bottom center is taken by the hotbar).
        public static readonly EnumDialogArea[] Positions =
        {
            EnumDialogArea.LeftTop, EnumDialogArea.CenterTop, EnumDialogArea.RightTop,
            EnumDialogArea.LeftMiddle, EnumDialogArea.RightMiddle,
            EnumDialogArea.LeftBottom, EnumDialogArea.RightBottom
        };

        ICoreClientAPI capi;
        TemporalInfo temporal;
        PrecipitationForecast precipitation;
        HudTempStorm hud;
        GuiDialogTempStormHudSettings settings;
        string lastText;

        public TempStormHudConfig Config { get; private set; }
        public EnumDialogArea Position { get; private set; } = EnumDialogArea.LeftTop;
        public bool IsCustomPosition => Config.OffsetX.HasValue && Config.OffsetY.HasValue;

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

        public override void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            LoadConfig();

            temporal = new TemporalInfo(api);
            precipitation = new PrecipitationForecast(api);
            hud = new HudTempStorm(api, Position, Config.OffsetX, Config.OffsetY);
            settings = new GuiDialogTempStormHudSettings(api, this);
            // The HUD can be dragged only while the settings window is open.
            hud.CanDrag = () => settings.IsOpened();
            hud.OnDragged = SetCustomPosition;

            // The hotkey code stays "tempstormhud" so players keep their key bindings.
            api.Input.RegisterHotKey(HotkeyCode, L("hotkey-settings"),
                GlKeys.T, HotkeyType.GUIOrOtherControls, ctrlPressed: true, shiftPressed: true);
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

            // Custom position: any of the 9 anchors plus valid offsets. Otherwise a preset
            // from the list (an unknown name falls back to LeftTop).
            EnumDialogArea anchor = ParseArea(Config.Position, HudTempStorm.Anchors);
            bool knownAnchor = anchor.ToString() == Config.Position;
            if (IsCustomPosition && knownAnchor && IsUsable(Config.OffsetX.Value) && IsUsable(Config.OffsetY.Value))
            {
                Position = anchor;
            }
            else
            {
                Config.OffsetX = null;
                Config.OffsetY = null;
                Position = ParseArea(Config.Position, Positions);
            }
            Config.ConfigVersion = 3;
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

        public void SetShowHud(bool show)
        {
            if (Config.ShowHud == show) return;
            Config.ShowHud = show;
            SaveConfig();
            Update(0);
        }

        public void SetShowStability(bool show)
        {
            if (Config.ShowStability == show) return;
            Config.ShowStability = show;
            SaveConfig();
            Update(0);
        }

        public void SetShowPrecipitation(bool show)
        {
            if (Config.ShowPrecipitation == show) return;
            Config.ShowPrecipitation = show;
            SaveConfig();
            Update(0);
        }

        // A preset from the list: anchored to that edge/corner with the default margin.
        public void SetPosition(EnumDialogArea area)
        {
            if (Array.IndexOf(Positions, area) < 0) return;
            if (area == Position && !IsCustomPosition) return;
            Position = area;
            Config.Position = area.ToString();
            Config.OffsetX = null;
            Config.OffsetY = null;
            SaveConfig();
            hud.SetPlacement(area, null, null);
        }

        // After dragging: the HUD reports the nearest anchor and its offset from it.
        void SetCustomPosition(EnumDialogArea area, double offsetX, double offsetY)
        {
            Position = area;
            Config.Position = area.ToString();
            Config.OffsetX = offsetX;
            Config.OffsetY = offsetY;
            SaveConfig();
            // Recomposed so the position list shows "Custom".
            if (settings.IsOpened()) settings.Refresh();
        }

        void Update(float dt)
        {
            temporal.FindSystems();

            // Two blocks: the temporal lines, then (below a thin line) the precipitation forecast.
            string top = null;
            string bottom = null;
            if (Config.ShowHud && capi.World?.Calendar != null)
            {
                top = JoinLines(
                    temporal.BuildStormLine(),
                    temporal.BuildRiftLine(),
                    Config.ShowStability ? temporal.BuildStabilityLine() : null);
                if (Config.ShowPrecipitation) bottom = precipitation.BuildLine();
                if (top == null)
                {
                    top = bottom;
                    bottom = null;
                }
            }

            if (top == null)
            {
                if (hud.IsOpened()) hud.TryClose();
                return;
            }

            if (!hud.IsOpened()) hud.TryOpen();
            hud.CheckLayout();
            string text = bottom == null ? top : top + "\n" + bottom;
            if (text != lastText)
            {
                hud.SetText(top, bottom);
                lastText = text;
            }
        }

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

        public override void Dispose()
        {
            settings?.TryClose();
            settings?.Dispose();
            hud?.TryClose();
            hud?.Dispose();
            base.Dispose();
        }
    }
}
