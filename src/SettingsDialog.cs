using System;
using Vintagestory.API.Client;

namespace TempStormHud
{
    // Settings window, opened with the mod's hotkey. Every change is saved and applied right away.
    public class GuiDialogTempStormHudSettings : GuiDialog
    {
        readonly TempStormHudSystem system;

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

        // Shows the current settings again (e.g. "Custom" after the HUD was dragged).
        public void Refresh()
        {
            if (IsOpened()) Compose();
        }

        void Compose()
        {
            const double labelWidth = 230;
            const double controlX = 240;
            const double controlWidth = 220;
            const double rowHeight = 30;
            const double rowGap = 15;

            double y = GuiStyle.TitleBarHeight + 10;
            ElementBounds showLabelBounds = ElementBounds.Fixed(0, y + 5, labelWidth, rowHeight);
            ElementBounds showSwitchBounds = ElementBounds.Fixed(controlX, y, rowHeight, rowHeight);

            y += rowHeight + rowGap;
            ElementBounds stabilityLabelBounds = ElementBounds.Fixed(0, y + 5, labelWidth, rowHeight);
            ElementBounds stabilitySwitchBounds = ElementBounds.Fixed(controlX, y, rowHeight, rowHeight);

            y += rowHeight + rowGap;
            ElementBounds precipLabelBounds = ElementBounds.Fixed(0, y + 5, labelWidth, rowHeight);
            ElementBounds precipSwitchBounds = ElementBounds.Fixed(controlX, y, rowHeight, rowHeight);

            y += rowHeight + rowGap;
            ElementBounds positionLabelBounds = ElementBounds.Fixed(0, y + 5, labelWidth, rowHeight);
            ElementBounds positionBounds = ElementBounds.Fixed(controlX, y, controlWidth, rowHeight);

            y += rowHeight + rowGap;
            ElementBounds hintBounds = ElementBounds.Fixed(0, y, controlX + controlWidth, 20);

            y += 20 + rowGap + 10;
            // Left side, so the expanded position list doesn't cover it.
            ElementBounds closeBounds = ElementBounds.Fixed(0, y, 0, 0)
                .WithFixedPadding(10, 2);

            ElementBounds bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bgBounds.BothSizing = ElementSizing.FitToChildren;
            bgBounds.WithChildren(showLabelBounds, showSwitchBounds, stabilityLabelBounds, stabilitySwitchBounds,
                precipLabelBounds, precipSwitchBounds, positionLabelBounds, positionBounds, hintBounds, closeBounds);

            ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle);

            // The presets, plus "Custom" while the HUD has a dragged position
            // (choosing a preset goes back to it with the default margin).
            EnumDialogArea[] positions = TempStormHudSystem.Positions;
            bool custom = system.IsCustomPosition;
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
                selected = Math.Max(0, Array.IndexOf(positions, system.Position));
            }

            SingleComposer?.Dispose();
            SingleComposer = capi.Gui.CreateCompo("tempstormhud-settings", dialogBounds)
                .AddShadedDialogBG(bgBounds)
                .AddDialogTitleBar(L("settings-title"), () => TryClose())
                .BeginChildElements(bgBounds)
                    .AddStaticText(L("settings-show"), CairoFont.WhiteSmallText(), showLabelBounds)
                    .AddSwitch(system.SetShowHud, showSwitchBounds, "showhud")
                    .AddStaticText(L("settings-show-stability"), CairoFont.WhiteSmallText(), stabilityLabelBounds)
                    .AddSwitch(system.SetShowStability, stabilitySwitchBounds, "showstability")
                    .AddStaticText(L("settings-show-precipitation"), CairoFont.WhiteSmallText(), precipLabelBounds)
                    .AddSwitch(system.SetShowPrecipitation, precipSwitchBounds, "showprecipitation")
                    .AddStaticText(L("settings-position"), CairoFont.WhiteSmallText(), positionLabelBounds)
                    .AddDropDown(values, names, selected, OnPositionChanged, positionBounds, "position")
                    .AddStaticText(L("settings-drag-hint"), CairoFont.WhiteSmallText(), hintBounds)
                    .AddSmallButton(L("settings-close"), () => TryClose(), closeBounds)
                .EndChildElements()
                .Compose();

            SingleComposer.GetSwitch("showhud").SetValue(system.Config.ShowHud);
            SingleComposer.GetSwitch("showstability").SetValue(system.Config.ShowStability);
            SingleComposer.GetSwitch("showprecipitation").SetValue(system.Config.ShowPrecipitation);
        }

        void OnPositionChanged(string code, bool selected)
        {
            if (!selected) return;
            // "Custom" is not an EnumDialogArea name, so selecting it changes nothing.
            if (Enum.TryParse(code, out EnumDialogArea area)) system.SetPosition(area);
        }
    }
}
