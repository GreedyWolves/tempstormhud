using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace TempStormHud
{
    // One HUD field: a text block and, below a thin line, an optional second block.
    // Used for the combined field and for each of the separate fields.
    // Placement and dragging: DraggableHud.
    public class HudTempStorm : DraggableHud
    {
        // Extra width so rounding never makes the text wrap.
        const double WidthReserve = 4;
        // The box narrows only when the text gets this much shorter, so it doesn't
        // twitch (e.g. at the right edge) every time a digit of the countdown changes.
        const double ShrinkThreshold = 30;
        // Height of one text line, and the space above and below the separator line.
        const double LineHeight = 20;
        const double SeparatorGap = 5;

        // Two text blocks: the main lines and, below a separator line, an optional bottom block.
        int lineCount;
        int bottomLineCount;
        double textWidth;
        string text = "Temporal Storm HUD";
        string bottomText;

        readonly string composerName;

        // Set while two separate fields share a position: extra vertical shift (GUI units),
        // and whether a top-right field must not take the vanilla coordinates box along.
        double stackShiftY;
        bool stackAvoidCoordinates;

        public HudTempStorm(ICoreClientAPI capi, string composerName, EnumDialogArea area, double? offX, double? offY)
            : base(capi, area, offX, offY)
        {
            this.composerName = composerName;
            ComposeFor(text, null, MeasureWidth(text));
        }

        // A new position: the stacking is worked out again on the next update.
        protected override void OnPlacementChanged()
        {
            stackShiftY = 0;
            stackAvoidCoordinates = false;
        }

        protected override void Recompose() => ComposeFor(text, bottomText, textWidth);

        // Text width doesn't scale exactly with the GUI scale (e.g. at a smaller scale
        // the text takes relatively more room and wrapped), so it is measured again.
        protected override void OnLayoutChanged() => ComposeFor(text, bottomText, MeasureWidth(Combined(text, bottomText)));

        // Height of the whole field in GUI units (background included).
        public double Height => SingleComposer == null ? 0 : SingleComposer.Bounds.OuterHeight / Scale;

        // Stacking with the other separate field; recomposes only when something changed.
        public void SetStack(double shiftY, bool avoidCoordinates)
        {
            if (shiftY == stackShiftY && avoidCoordinates == stackAvoidCoordinates) return;
            stackShiftY = shiftY;
            stackAvoidCoordinates = avoidCoordinates;
            if (!Dragging) ComposeFor(text, bottomText, textWidth);
        }

        // Width (in GUI units) the text needs without wrapping. Lays out each line
        // with the game's own richtext components, the same way GuiElementRichtext does
        // (CalcHeightAndPositions), but in a practically unlimited width.
        double MeasureWidth(string vtml)
        {
            CairoFont font = CairoFont.WhiteSmallText();
            TextFlowPath[] flowPath = { new TextFlowPath(100000) };
            double maxX = 0;

            foreach (string line in vtml.Split("<br>"))
            {
                if (line.Length == 0) continue;

                RichTextComponentBase[] comps = VtmlUtil.Richtextify(capi, line, font);
                double posX = 0;
                foreach (RichTextComponentBase comp in comps)
                {
                    comp.CalcBounds(flowPath, 0, posX, 0, out double nextPosX);
                    if (comp.Float == EnumFloat.Inline) posX = nextPosX;

                    if (comp.BoundsPerLine != null)
                    {
                        foreach (LineRectangled b in comp.BoundsPerLine) maxX = Math.Max(maxX, b.X + b.Width);
                    }
                    comp.Dispose();
                }
            }

            // Component bounds are in screen pixels; ElementBounds.Fixed takes GUI units.
            return Math.Ceiling(maxX / Scale) + WidthReserve;
        }

        static int CountLines(string vtml) => vtml == null ? 0 : vtml.Split("<br>").Length;

        static string Combined(string top, string bottom) => bottom == null ? top : top + "<br>" + bottom;

        // The background only fits the text when composing, so the HUD is rebuilt
        // whenever the number of lines, the needed width or the position changes.
        void ComposeFor(string newText, string newBottom, double width)
        {
            text = newText;
            bottomText = newBottom;
            lineCount = CountLines(newText);
            bottomLineCount = CountLines(newBottom);
            textWidth = width;
            SingleComposer?.Dispose();

            ElementBounds textBounds = ElementBounds.Fixed(0, 0, width, LineHeight * lineCount);

            ElementBounds bgBounds = ElementBounds.Fill.WithFixedPadding(8);
            bgBounds.BothSizing = ElementSizing.FitToChildren;
            bgBounds.WithChildren(textBounds);

            ElementBounds separatorBounds = null;
            ElementBounds bottomBounds = null;
            if (newBottom != null)
            {
                double separatorY = LineHeight * lineCount + SeparatorGap;
                separatorBounds = ElementBounds.Fixed(0, separatorY, width, 1);
                bottomBounds = ElementBounds.Fixed(0, separatorY + 1 + SeparatorGap, width, LineHeight * bottomLineCount);
                bgBounds.WithChildren(separatorBounds, bottomBounds);
            }

            double[] bgColor = (double[])GuiStyle.DialogDefaultBgColor.Clone();
            bgColor[3] = 0.5;

            // Non-empty text: the richtext computes its height from the content,
            // and with "" the background ended up with zero height.
            GuiComposer composer = capi.Gui.CreateCompo(composerName, DialogBounds(stackShiftY, stackAvoidCoordinates))
                .AddGameOverlay(bgBounds, bgColor)
                .BeginChildElements(bgBounds)
                    .AddRichtext(Richtextify(newText), textBounds, "text");
            if (newBottom != null)
            {
                composer
                    .AddStaticCustomDraw(separatorBounds, DrawSeparator)
                    .AddRichtext(Richtextify(newBottom), bottomBounds, "bottomtext");
            }
            SingleComposer = composer
                .EndChildElements()
                .Compose();

            AfterCompose();
        }

        // A thin, semi-transparent line across the bounds' width (also used by the settings window).
        internal static void DrawSeparator(Cairo.Context ctx, Cairo.ImageSurface surface, ElementBounds b)
        {
            ctx.SetSourceRGBA(1, 1, 1, 0.3);
            ctx.Rectangle(b.drawX, b.drawY, b.InnerWidth, Math.Max(1, Math.Round(b.InnerHeight)));
            ctx.Fill();
        }

        // bottom = null: no separator line and no bottom block.
        public void SetText(string newText, string newBottom)
        {
            if (newText == text && newBottom == bottomText) return;
            double width = MeasureWidth(Combined(newText, newBottom));
            bool resize = width > textWidth || width < textWidth - ShrinkThreshold;

            if (CountLines(newText) != lineCount || CountLines(newBottom) != bottomLineCount || resize)
            {
                ComposeFor(newText, newBottom, width);
            }
            else
            {
                text = newText;
                bottomText = newBottom;
                SetRichtext("text", newText);
                if (newBottom != null) SetRichtext("bottomtext", newBottom);
            }
        }

        // The game draws an SVG icon (<icon path=...>) at 0.7 of the font size, its bottom 2 px
        // below the baseline (IconComponent.sizeMulSvg, ComposeElements). The sun icon was too
        // small, so it is drawn larger; it grows upwards. The icon's width in the line stays
        // the font size, so the measured width (MeasureWidth) doesn't change.
        const double IconSize = 0.9;

        RichTextComponentBase[] Richtextify(string vtml)
        {
            RichTextComponentBase[] comps = VtmlUtil.Richtextify(capi, vtml, CairoFont.WhiteSmallText());
            foreach (RichTextComponentBase comp in comps)
            {
                if (comp is IconComponent icon) icon.sizeMulSvg = IconSize;
            }
            return comps;
        }

        // As GuiElementRichtext.SetNewText(vtml, font), which disposes the old components first.
        void SetRichtext(string key, string vtml)
        {
            GuiElementRichtext element = SingleComposer.GetRichtext(key);
            if (element.Components != null)
            {
                foreach (RichTextComponentBase comp in element.Components) comp?.Dispose();
            }
            element.SetNewText(Richtextify(vtml));
        }
    }
}
