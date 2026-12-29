using System;
using System.Collections.Generic;
using Vintagestory.API.Client;

namespace TempStormHud
{
    // Settings window, opened with the mod's hotkey. Every change is saved and applied right away.
    // Three tabs: general, temporal lines, weather lines.
    public class GuiDialogTempStormHudSettings : GuiDialog
    {
        const int TabGeneral = 0;
        const int TabTemporal = 1;
        const int TabWeather = 2;
        // Rows of controls per tab; the window keeps the same size on every tab.
        const int MaxRows = 6;

        const double LabelWidth = 230;
        const double ControlX = 240;
        const double ControlWidth = 220;
        const double RowHeight = 30;
        const double RowGap = 15;
        const double TabHeight = 25;
        // A second switch in a row (°F next to "Show temperature"): gap after the first switch, label width.
        const double InlineGap = 30;
        const double InlineLabelWidth = 35;
        const double LockedLabelAlpha = 0.4;
        // Left edge of the drag hint, which is right-aligned next to the close button.
        const double HintX = 100;

        readonly TempStormHudSystem system;
        int currentTab = TabGeneral;

        // Filled while composing: bounds to fit the background to, switch values to set afterwards.
        ElementBounds bgBounds;
        double rowsTop;
        readonly List<(string key, bool value)> switchValues = new();

        // Lets the focused dialog close itself on the same hotkey (GuiDialog.OnKeyDown).
        public override string ToggleKeyCombinationCode => TempStormHudSystem.HotkeyCode;

        public GuiDialogTempStormHudSettings(ICoreClientAPI capi, TempStormHudSystem system) : base(capi)
        {
            this.system = system;
        }

        public override void OnGuiOpened()
        {
            // Composed on every opening, so it always shows the current settings and language.
            Compose();
            base.OnGuiOpened();
        }

        static string L(string key, params object[] args) => TempStormHudSystem.L(key, args);

        // Shows the current settings again (e.g. "Custom" after a field was dragged).
        public void Refresh()
        {
            if (IsOpened()) Compose();
        }

        void Compose()
        {
            TempStormHudConfig config = system.Config;
            double width = ControlX + ControlWidth;

            double tabsTop = GuiStyle.TitleBarHeight + 5;
            rowsTop = tabsTop + TabHeight + 15;
            // Footer below the rows: a line, then the close button with the drag hint on the same row.
            double footerLineY = rowsTop + MaxRows * (RowHeight + RowGap) - 5;
            double footerTop = footerLineY + 1 + 10;

            ElementBounds tabBounds = ElementBounds.Fixed(0, tabsTop, width, TabHeight);
            ElementBounds tabLineBounds = LineBounds(tabsTop + TabHeight + 7, width);
            ElementBounds footerLineBounds = LineBounds(footerLineY, width);
            // Left side, so an expanded position list doesn't cover it.
            ElementBounds closeBounds = ElementBounds.Fixed(0, footerTop, 0, 0)
                .WithFixedPadding(10, 2);
            ElementBounds hintBounds = ElementBounds.Fixed(HintX, footerTop + 2, width - HintX, 20);

            bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bgBounds.BothSizing = ElementSizing.FitToChildren;
            bgBounds.WithChildren(tabBounds, tabLineBounds, footerLineBounds, closeBounds, hintBounds);

            ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle);

            GuiTab[] tabs =
            {
                new GuiTab { Name = L("settings-tab-general"), DataInt = TabGeneral },
                new GuiTab { Name = L("settings-tab-temporal"), DataInt = TabTemporal },
                new GuiTab { Name = L("settings-tab-weather"), DataInt = TabWeather }
            };
            // The same fonts as the game's character creation tabs.
            CairoFont tabFont = CairoFont.WhiteSmallText().WithWeight(Cairo.FontWeight.Bold);

            switchValues.Clear();
            SingleComposer?.Dispose();
            GuiComposer composer = capi.Gui.CreateCompo("tempstormhud-settings", dialogBounds)
                .AddShadedDialogBG(bgBounds)
                .AddDialogTitleBar(L("settings-title"), () => TryClose())
                .BeginChildElements(bgBounds)
                    .AddHorizontalTabs(tabs, tabBounds, OnTabClicked, tabFont, tabFont, "tabs")
                    .AddStaticCustomDraw(tabLineBounds, HudTempStorm.DrawSeparator);

            int row = 0;
            switch (currentTab)
            {
                case TabTemporal:
                    AddSwitchRow(composer, row++, "settings-show-storm", system.SetShowStorm, "showstorm", config.ShowStorm, system.StormsEnabled);
                    AddSwitchRow(composer, row++, "settings-show-rifts", system.SetShowRifts, "showrifts", config.ShowRifts);
                    AddSwitchRow(composer, row++, "settings-show-stability", system.SetShowStability, "showstability", config.ShowStability, system.StabilityEnabled);
                    if (!config.Compact && config.SeparateFields) AddPositionRow(composer, row++, HudField.Temporal);
                    break;

                case TabWeather:
                    AddSwitchRow(composer, row++, "settings-show-date", system.SetShowDate, "showdate", config.ShowDate);
                    AddSwitchRow(composer, row, "settings-show-temperature", system.SetShowTemperature, "showtemperature", config.ShowTemperature);
                    AddInlineSwitch(composer, row++, "settings-fahrenheit", system.SetFahrenheit, "fahrenheit", config.Fahrenheit);
                    AddSwitchRow(composer, row++, "settings-show-sun", system.SetShowSun, "showsun", config.ShowSun);
                    AddSwitchRow(composer, row++, "settings-show-precipitation", system.SetShowPrecipitation, "showprecipitation", config.ShowPrecipitation);
                    AddSwitchRow(composer, row++, "settings-show-wind", system.SetShowWind, "showwind", config.ShowWind);
                    if (!config.Compact && config.SeparateFields) AddPositionRow(composer, row++, HudField.Weather);
                    break;

                default:
                    AddSwitchRow(composer, row++, "settings-show", system.SetShowHud, "showhud", config.ShowHud);
                    AddSwitchRow(composer, row++, "settings-compact", system.SetCompact, "compact", config.Compact);
                    // Here, not on the Weather tab: nobody would look for the speed there (author).
                    AddSwitchRow(composer, row++, "settings-show-speed", system.SetShowSpeed, "showspeed", config.ShowSpeed);
                    if (config.Compact)
                    {
                        AddPlacementRow(composer, row++, "settings-arrange", "arrange", system.TilesArea, system.TilesCustom,
                            system.ArrangeTiles);
                    }
                    else
                    {
                        AddSwitchRow(composer, row++, "settings-separate", system.SetSeparateFields, "separate", config.SeparateFields);
                        if (!config.SeparateFields) AddPositionRow(composer, row++, HudField.Combined);
                    }
                    break;
            }

            SingleComposer = composer
                    .AddStaticCustomDraw(footerLineBounds, HudTempStorm.DrawSeparator)
                    .AddSmallButton(L("settings-close"), () => TryClose(), closeBounds)
                    .AddStaticText(L("settings-drag-hint"), CairoFont.WhiteSmallText(), EnumTextOrientation.Right, hintBounds)
                .EndChildElements()
                .Compose();

            SingleComposer.GetHorizontalTabs("tabs").activeElement = currentTab;
            foreach (var (key, value) in switchValues) SingleComposer.GetSwitch(key).SetValue(value);
        }

        void OnTabClicked(int tab)
        {
            currentTab = tab;
            Compose();
        }

        ElementBounds LabelBounds(int row) => ElementBounds.Fixed(0, rowsTop + row * (RowHeight + RowGap) + 5, LabelWidth, RowHeight);

        double RowY(int row) => rowsTop + row * (RowHeight + RowGap);

        static ElementBounds LineBounds(double y, double width) => ElementBounds.Fixed(0, y, width, 1);

        // available = false: the world settings turn the feature off. The switch is then locked and shown
        // as off, with a dimmed label; the saved setting stays as it was for other worlds.
        void AddSwitchRow(GuiComposer composer, int row, string labelKey, Action<bool> onToggle, string key, bool value,
            bool available = true)
        {
            ElementBounds labelBounds = LabelBounds(row);
            ElementBounds switchBounds = ElementBounds.Fixed(ControlX, RowY(row), RowHeight, RowHeight);
            bgBounds.WithChildren(labelBounds, switchBounds);

            CairoFont font = CairoFont.WhiteSmallText();
            if (!available) font.Color[3] *= LockedLabelAlpha;

            // Locked before it is added: the composer lets only focusable elements take the keyboard focus.
            var toggle = new GuiElementSwitch(capi, onToggle, switchBounds) { Enabled = available };
            composer
                .AddStaticText(L(labelKey), font, labelBounds)
                .AddInteractiveElement(toggle, key);
            switchValues.Add((key, value && available));
        }

        // A second, short switch in the same row, to the right of the row's own switch (e.g. "°F").
        void AddInlineSwitch(GuiComposer composer, int row, string labelKey, Action<bool> onToggle, string key, bool value)
        {
            double labelX = ControlX + RowHeight + InlineGap;
            ElementBounds labelBounds = ElementBounds.Fixed(labelX, RowY(row) + 5, InlineLabelWidth, RowHeight);
            ElementBounds switchBounds = ElementBounds.Fixed(labelX + InlineLabelWidth, RowY(row), RowHeight, RowHeight);
            bgBounds.WithChildren(labelBounds, switchBounds);

            composer
                .AddStaticText(L(labelKey), CairoFont.WhiteSmallText(), labelBounds)
                .AddSwitch(onToggle, switchBounds, key);
            switchValues.Add((key, value));
        }

        // The presets, plus "Custom" while the field has a dragged position
        // (choosing a preset goes back to it with the default margin).
        void AddPositionRow(GuiComposer composer, int row, HudField field)
        {
            AddPlacementRow(composer, row, "settings-position", "position-" + field.ToString().ToLowerInvariant(),
                system.GetArea(field), system.IsCustomPosition(field), area => system.SetPosition(field, area));
        }

        // A list of the presets, plus "Custom" while something was dragged (compact mode:
        // "Arrange tiles", choosing a corner lays all the tiles out there again).
        void AddPlacementRow(GuiComposer composer, int row, string labelKey, string key, EnumDialogArea current,
            bool custom, Action<EnumDialogArea> onSelect)
        {
            ElementBounds labelBounds = LabelBounds(row);
            ElementBounds listBounds = ElementBounds.Fixed(ControlX, RowY(row), ControlWidth, RowHeight);
            bgBounds.WithChildren(labelBounds, listBounds);

            // A line between the switches above and the position, in the middle of the row gap.
            if (row > 0)
            {
                ElementBounds lineBounds = LineBounds(RowY(row) - RowGap / 2, ControlX + ControlWidth);
                bgBounds.WithChildren(lineBounds);
                composer.AddStaticCustomDraw(lineBounds, HudTempStorm.DrawSeparator);
            }

            EnumDialogArea[] positions = TempStormHudSystem.Positions;
            int count = positions.Length + (custom ? 1 : 0);
            string[] values = new string[count];
            string[] names = new string[count];
            for (int i = 0; i < positions.Length; i++)
            {
                values[i] = positions[i].ToString();
                names[i] = L("position-" + values[i].ToLowerInvariant());
            }
            int selected;
            if (custom)
            {
                values[count - 1] = "Custom";
                names[count - 1] = L("position-custom");
                selected = count - 1;
            }
            else
            {
                selected = Math.Max(0, Array.IndexOf(positions, current));
            }

            composer
                .AddStaticText(L(labelKey), CairoFont.WhiteSmallText(), labelBounds)
                .AddDropDown(values, names, selected, (code, on) =>
                {
                    // "Custom" is not an EnumDialogArea name, so selecting it changes nothing.
                    if (on && Enum.TryParse(code, out EnumDialogArea area)) onSelect(area);
                }, listBounds, key);
        }
    }
}
