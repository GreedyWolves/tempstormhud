using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace TempStormHud
{
    // One HUD field: a text block and, below a thin line, an optional second block.
    // Used for the combined field and for each of the separate fields.
    public class HudTempStorm : HudElement
    {
        const double Margin = 10;
        // Extra width so rounding never makes the text wrap.
        const double WidthReserve = 4;
        // The box narrows only when the text gets this much shorter, so it doesn't
        // twitch (e.g. at the right edge) every time a digit of the countdown changes.
        const double ShrinkThreshold = 30;
        // Height of one text line, and the space above and below the separator line.
        const double LineHeight = 20;
        const double SeparatorGap = 5;

        public override string ToggleKeyCombinationCode => null;

        // Anchors a dragged HUD can get: the 3x3 grid of screen areas, row by row.
        public static readonly EnumDialogArea[] Anchors =
        {
            EnumDialogArea.LeftTop, EnumDialogArea.CenterTop, EnumDialogArea.RightTop,
            EnumDialogArea.LeftMiddle, EnumDialogArea.CenterMiddle, EnumDialogArea.RightMiddle,
            EnumDialogArea.LeftBottom, EnumDialogArea.CenterBottom, EnumDialogArea.RightBottom
        };

        // Two text blocks: the main lines and, below a separator line, an optional bottom block.
        int lineCount;
        int bottomLineCount;
        double textWidth;
        float composedScale;
        int composedFrameWidth, composedFrameHeight;
        string text = "Temporal Storm HUD";
        string bottomText;

        readonly string composerName;

        // Placement: anchored to a screen area, shifted by an offset in GUI units.
        EnumDialogArea area;
        double offsetX, offsetY;
        bool customPosition;
        // Set while two separate fields share a position: extra vertical shift (GUI units),
        // and whether a top-right field must not take the vanilla coordinates box along.
        double stackShiftY;
        bool stackAvoidCoordinates;

        // Dragging. Allowed only while CanDrag() is true (the settings window is open:
        // the mouse cursor is free then, and nothing gets moved by accident in normal play).
        public Func<bool> CanDrag;
        public Action<EnumDialogArea, double, double> OnDragged;
        bool dragging;
        double dragX, dragY;            // top-left corner in GUI units
        int lastMouseX, lastMouseY;

        static double Scale => RuntimeEnv.GUIScale > 0 ? RuntimeEnv.GUIScale : 1;

        public HudTempStorm(ICoreClientAPI capi, string composerName, EnumDialogArea area, double? offX, double? offY) : base(capi)
        {
            this.composerName = composerName;
            SetPlacementFields(area, offX, offY);
            ComposeFor(text, null, MeasureWidth(text));
        }

        // Null offsets = a preset position with the default margin.
        void SetPlacementFields(EnumDialogArea newArea, double? offX, double? offY)
        {
            area = newArea;
            customPosition = offX.HasValue && offY.HasValue;
            // A new position: the stacking is worked out again on the next update.
            stackShiftY = 0;
            stackAvoidCoordinates = false;
            offsetX = offX ?? OffsetX(newArea);
            offsetY = offY ?? OffsetY(newArea);
        }

        // The vanilla coordinates box (HudElementCoordinates) places itself below the first
        // opened GUI aligned exactly RightTop (IGuiAPI.GetDialogBoundsInArea), wherever it is.
        // A dragged HUD anchored top-right uses RightFixed instead: the same position
        // (Y comes from the offset alone), but the coordinates box no longer follows it.
        // The "Top right" preset keeps RightTop, so with the minimap off the coordinates
        // box stacks below the HUD instead of overlapping it.
        static EnumDialogArea LayoutAlignment(EnumDialogArea anchor, bool custom)
        {
            return custom && anchor == EnumDialogArea.RightTop ? EnumDialogArea.RightFixed : anchor;
        }

        public void SetPlacement(EnumDialogArea newArea, double? offX, double? offY)
        {
            SetPlacementFields(newArea, offX, offY);
            ComposeFor(text, bottomText, textWidth);
        }

        // Height of the whole field in GUI units (background included).
        public double Height => SingleComposer == null ? 0 : SingleComposer.Bounds.OuterHeight / Scale;

        // Stacking with the other separate field; recomposes only when something changed.
        public void SetStack(double shiftY, bool avoidCoordinates)
        {
            if (shiftY == stackShiftY && avoidCoordinates == stackAvoidCoordinates) return;
            stackShiftY = shiftY;
            stackAvoidCoordinates = avoidCoordinates;
            if (!dragging) ComposeFor(text, bottomText, textWidth);
        }

        // Text width doesn't scale exactly with the GUI scale (e.g. at a smaller scale
        // the text takes relatively more room and wrapped), and the HUD must stay on screen
        // when the window gets smaller. The API has no event for either, so this is called
        // on every tick and rebuilds the HUD when the scale or the window size changed.
        public void CheckLayout()
        {
            if (dragging) return;
            if (RuntimeEnv.GUIScale != composedScale
                || capi.Render.FrameWidth != composedFrameWidth
                || capi.Render.FrameHeight != composedFrameHeight)
            {
                ComposeFor(text, bottomText, MeasureWidth(Combined(text, bottomText)));
            }
        }

        // The game passes mouse events to the GUIs one by one, in its own order rather than the
        // drawing order (GuiManager), until one marks them handled, and GuiDialog's own handlers
        // mark every event over a composer as handled. Up to 1.8.0 the HUD took the clicks meant
        // for the game's settings menu (Esc) above it (seen in the game's interaction log).
        // So the HUD gets mouse events only while it can be dragged (settings window open, or a
        // drag in progress), never calls the base handlers (it has nothing to click) and doesn't
        // start a drag under an opened dialog.
        public override bool ShouldReceiveMouseEvents() => dragging || (CanDrag != null && CanDrag() && IsOpened());

        // capi.OpenedGuis (IEnumerable<object>), not capi.Gui.OpenedGuis: that one is a List<>,
        // and the game's mod compiler has no reference to System.Collections (CS0012).
        internal static bool IsUnderDialog(ICoreClientAPI capi, int x, int y)
        {
            foreach (object gui in capi.OpenedGuis)
            {
                if (!(gui is GuiDialog dialog) || dialog.DialogType == EnumDialogType.HUD) continue;
                foreach (GuiComposer composer in dialog.Composers.Values)
                {
                    if (composer.Bounds.PointInside(x, y)) return true;
                }
            }
            return false;
        }

        public override void OnMouseWheel(MouseWheelEventArgs args) { }

        // Mouse handling follows the game's own dialog dragging (GuiElementDialogTitleBar):
        // switch the bounds to a fixed position, move it by the mouse delta / GUI scale.
        public override void OnMouseDown(MouseEvent args)
        {
            if (!args.Handled && args.Button == EnumMouseButton.Left && CanDrag != null && CanDrag()
                && SingleComposer != null && SingleComposer.Bounds.PointInside(args.X, args.Y)
                && !IsUnderDialog(capi, args.X, args.Y))
            {
                ElementBounds b = SingleComposer.Bounds;
                dragging = true;
                dragX = b.absX / Scale;
                dragY = b.absY / Scale;
                lastMouseX = args.X;
                lastMouseY = args.Y;
                ApplyDragPosition();
                args.Handled = true;
                return;
            }
        }

        public override void OnMouseMove(MouseEvent args)
        {
            if (dragging)
            {
                dragX += (args.X - lastMouseX) / Scale;
                dragY += (args.Y - lastMouseY) / Scale;
                lastMouseX = args.X;
                lastMouseY = args.Y;
                ApplyDragPosition();
                args.Handled = true;
                return;
            }
        }

        public override void OnMouseUp(MouseEvent args)
        {
            if (dragging)
            {
                dragging = false;
                args.Handled = true;
                FinishDrag();
                return;
            }
        }

        // Puts the HUD's top-left corner at dragX/dragY, kept inside the window.
        void ApplyDragPosition()
        {
            ElementBounds b = SingleComposer.Bounds;
            ElementBounds window = capi.Gui.WindowBounds;
            dragX = Math.Clamp(dragX, 0, Math.Max(0, (window.InnerWidth - b.OuterWidth) / Scale));
            dragY = Math.Clamp(dragY, 0, Math.Max(0, (window.InnerHeight - b.OuterHeight) / Scale));

            b.Alignment = EnumDialogArea.None;
            b.fixedOffsetX = 0;
            b.fixedOffsetY = 0;
            b.absMarginX = 0;
            b.absMarginY = 0;
            b.fixedX = dragX;
            b.fixedY = dragY;
            b.MarkDirtyRecursive();
            b.CalcWorldBounds();
        }

        // Anchors the dropped HUD to the screen area (3x3 grid) its center is in and stores
        // the offset from that anchor. A HUD near the right edge then stays at that edge when
        // the window is resized, and grows to the left when its text gets longer.
        void FinishDrag()
        {
            ElementBounds b = SingleComposer.Bounds;
            ElementBounds window = capi.Gui.WindowBounds;
            double x = b.absX;
            double y = b.absY;

            int col = GridIndex(x + b.OuterWidth / 2, window.InnerWidth);
            int row = GridIndex(y + b.OuterHeight / 2, window.InnerHeight);
            EnumDialogArea anchor = Anchors[row * 3 + col];

            // Where the game puts the HUD for this anchor with no offset.
            b.Alignment = LayoutAlignment(anchor, true);
            b.fixedX = 0;
            b.fixedY = 0;
            b.fixedOffsetX = 0;
            b.fixedOffsetY = 0;
            b.absMarginX = 0;
            b.absMarginY = 0;
            b.MarkDirtyRecursive();
            b.CalcWorldBounds();

            double offX = Math.Round((x - b.absX) / Scale);
            double offY = Math.Round((y - b.absY) / Scale);

            SetPlacement(anchor, offX, offY);
            OnDragged?.Invoke(anchor, offX, offY);
        }

        static int GridIndex(double center, double size)
        {
            if (center < size / 3) return 0;
            if (center > size * 2 / 3) return 2;
            return 1;
        }

        // Shifts the HUD back inside the window if it sticks out (e.g. a custom position
        // after the window got smaller). Only for display: the stored position is kept,
        // so the HUD returns to it when the window is big enough again.
        void KeepOnScreen()
        {
            ElementBounds b = SingleComposer.Bounds;
            ElementBounds window = capi.Gui.WindowBounds;
            if (window.InnerWidth <= 0 || window.InnerHeight <= 0) return; // e.g. minimized window
            double dx = 0;
            double dy = 0;

            if (b.absX + b.OuterWidth > window.InnerWidth) dx = window.InnerWidth - b.OuterWidth - b.absX;
            if (b.absX + dx < 0) dx = -b.absX;
            if (b.absY + b.OuterHeight > window.InnerHeight) dy = window.InnerHeight - b.OuterHeight - b.absY;
            if (b.absY + dy < 0) dy = -b.absY;

            if (dx == 0 && dy == 0) return;
            b.fixedOffsetX += dx / Scale;
            b.fixedOffsetY += dy / Scale;
            b.CalcWorldBounds();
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
            double scale = RuntimeEnv.GUIScale > 0 ? RuntimeEnv.GUIScale : 1;
            return Math.Ceiling(maxX / scale) + WidthReserve;
        }

        // The offset is added after alignment (ElementBounds.calcMarginFromAlignment),
        // so it points inwards: negative from the right/bottom edge, zero on a centered axis.
        static double OffsetX(EnumDialogArea a)
        {
            switch (a)
            {
                case EnumDialogArea.LeftTop:
                case EnumDialogArea.LeftMiddle:
                case EnumDialogArea.LeftBottom:
                    return Margin;
                case EnumDialogArea.RightTop:
                case EnumDialogArea.RightMiddle:
                case EnumDialogArea.RightBottom:
                    return -Margin;
                default:
                    return 0;
            }
        }

        static double OffsetY(EnumDialogArea a)
        {
            switch (a)
            {
                case EnumDialogArea.LeftTop:
                case EnumDialogArea.CenterTop:
                case EnumDialogArea.RightTop:
                    return Margin;
                case EnumDialogArea.LeftBottom:
                case EnumDialogArea.CenterBottom:
                case EnumDialogArea.RightBottom:
                    return -Margin;
                default:
                    return 0;
            }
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
            composedScale = RuntimeEnv.GUIScale;
            composedFrameWidth = capi.Render.FrameWidth;
            composedFrameHeight = capi.Render.FrameHeight;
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

            ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(LayoutAlignment(area, customPosition || stackAvoidCoordinates))
                .WithFixedAlignmentOffset(offsetX, offsetY + stackShiftY);

            double[] bgColor = (double[])GuiStyle.DialogDefaultBgColor.Clone();
            bgColor[3] = 0.5;

            // Non-empty text: the richtext computes its height from the content,
            // and with "" the background ended up with zero height.
            GuiComposer composer = capi.Gui.CreateCompo(composerName, dialogBounds)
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

            if (dragging) ApplyDragPosition();
            else KeepOnScreen();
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
