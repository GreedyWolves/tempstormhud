using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace TempStormHud
{
    public enum TileLayout { Text, IconAbove, IconLeft }

    // What one compact tile shows. Tiles are redrawn only when the Key changes.
    public class TileContent
    {
        public double[] Color;          // background, RGBA
        public TileLayout Layout;
        public string Icon;             // tempstormhud:textures/icons/<Icon>.svg
        public double IconScale = 1;
        public string[] Lines;
        public string[] LineIcons;      // optional small icon in front of a line (IconLeft only)
        public bool CenterText;         // IconLeft: the text block centered in the space behind the icon

        public string Key => string.Join("|", Layout, Icon, IconScale.ToString(CultureInfo.InvariantCulture), CenterText,
            string.Join(";", Color), string.Join("\n", Lines), LineIcons == null ? "" : string.Join(";", LineIcons));
    }

    // The tile icons (SVG assets) and their width / height from the viewBox, loaded once.
    public class CompactIcons
    {
        readonly ICoreClientAPI capi;
        readonly Dictionary<string, (IAsset asset, double aspect)> cache = new Dictionary<string, (IAsset, double)>();

        public CompactIcons(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        public (IAsset asset, double aspect) Get(string name)
        {
            if (cache.TryGetValue(name, out var cached)) return cached;
            IAsset asset = capi.Assets.TryGet(new AssetLocation("tempstormhud", "textures/icons/" + name + ".svg"));
            double aspect = 1;
            if (asset != null)
            {
                // No Regex: the game compiles source mods without System.Text.RegularExpressions.
                string text = asset.ToText();
                const string Key = "viewBox=\"";
                int start = text.IndexOf(Key, StringComparison.Ordinal);
                int end = start < 0 ? -1 : text.IndexOf('"', start + Key.Length);
                string[] parts = end < 0 ? new string[0]
                    : text.Substring(start + Key.Length, end - start - Key.Length).Split(' ');
                if (parts.Length == 4
                    && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double vw)
                    && double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double vh)
                    && vw > 0 && vh > 0)
                {
                    aspect = vw / vh;
                }
            }
            else
            {
                capi.Logger.Warning("[tempstormhud] icon {0} not found", name);
            }
            cache[name] = (asset, aspect);
            return (asset, aspect);
        }
    }

    // TEST ONLY (1.9.0-test.*): where the composing time goes, logged by CompactHud once a minute.
    internal static class TileStats
    {
        internal static int Count, Reused, Icons, Moved;
        internal static double TotalMs, MaxMs, DisposeMs, DrawMs, BackgroundMs, IconMs, MoveMs;
        internal static readonly Dictionary<string, int> PerTile = new Dictionary<string, int>();

        internal static long Now() => Stopwatch.GetTimestamp();
        internal static double Since(long start) => (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;

        internal static void Reset()
        {
            Count = Reused = Icons = Moved = 0;
            TotalMs = MaxMs = DisposeMs = DrawMs = BackgroundMs = IconMs = MoveMs = 0;
            PerTile.Clear();
        }
    }

    // One tile of the compact mode: a square, or a rectangle of 2 or 3 squares, placed and dragged
    // on its own (DraggableHud). The look comes from the test board (branch compact-test, sample 3).
    //
    // Drawn as a static custom draw. New content: ReCompose (the same texture, see SetContent);
    // a new placement or window size only moves it (DraggableHud.Reposition); a new composer only
    // when the GUI scale changes. Not the
    // dynamic custom draw (GuiElementCustomDraw with Redraw): it renders its texture with
    // Render2DTexture, not the premultiplied variant used for the composer's static texture
    // (vsapi 1.22.7 and 1.23), so the semi-transparent background would come out darker than on
    // the test board; and in 1.22.7 its texture is never freed when the composer is disposed.
    // The static texture is freed with the composer.
    public class CompactTile : DraggableHud
    {
        public const double Size = 52;
        public const double Gap = 4;
        const float FontSize = 14;
        const double IconShare = 0.62;

        readonly string name;
        readonly string composerName;
        readonly CompactIcons icons;
        public readonly int Span;

        TileContent content;
        string contentKey;
        bool coordinatesBelow;

        public static double WidthOf(int span) => span * Size + (span - 1) * Gap;

        public CompactTile(ICoreClientAPI capi, string name, int span, CompactIcons icons,
            EnumDialogArea area, double offX, double offY) : base(capi, area, offX, offY)
        {
            this.name = name;
            composerName = "tempstormhud-tile-" + name;
            Span = span;
            this.icons = icons;
            Recompose();
        }

        public void SetContent(TileContent newContent)
        {
            string key = newContent.Key;
            if (key == contentKey) return;
            content = newContent;
            contentKey = key;

            // Same size and place, only new content: draw it again into the composer's own texture
            // (GuiComposer.ReCompose, vsapi 1.22.7 and 1.23; the static custom draw calls Draw again).
            // Disposing the composer deletes its texture, which took 5-30 ms on average and up to
            // 200 ms in game (1.9.0-test.10), twice a second.
            if (SingleComposer == null)
            {
                Recompose();
                return;
            }
            long start = TileStats.Now();
            SingleComposer.ReCompose();
            CountComposition(start, true);
        }

        // Set by CompactHud: the anchor of the tile this one is snapped to while dragged (null: none).
        public Func<EnumDialogArea?> SnappedAnchor;

        // Snapped to a tile: that tile's anchor, so both keep together when the window size changes.
        // Otherwise the column from the 3x3 grid, but only a top or a bottom anchor (no middle band):
        // a tile below the minimap or the coordinates box then keeps its distance from the top, as
        // they do, instead of following the middle of the screen into them (1.9.0-test.9).
        protected override EnumDialogArea DropAnchor(double centerX, double centerY, double width, double height)
        {
            EnumDialogArea? snapped = SnappedAnchor?.Invoke();
            if (snapped.HasValue) return snapped.Value;
            return Anchors[(centerY < height / 2 ? 0 : 2) * 3 + GridIndex(centerX, width)];
        }

        // See DraggableHud.DialogBounds; moves the tile only when it changes.
        public void SetCoordinatesBelow(bool below)
        {
            if (below == coordinatesBelow) return;
            coordinatesBelow = below;
            ApplyPlacement();
        }

        // A tile looks the same wherever it is: a new placement only moves it.
        protected override void ApplyPlacement()
        {
            long start = TileStats.Now();
            Reposition(DialogBounds(coordinatesBelow: coordinatesBelow));
            TileStats.Moved++;
            TileStats.MoveMs += TileStats.Since(start);
        }

        // A new window size only moves the tile (KeepOnScreen); a new GUI scale needs a new texture.
        protected override void OnLayoutChanged()
        {
            if (ScaleChanged) Recompose();
            else ApplyPlacement();
        }

        protected override void Recompose()
        {
            long start = TileStats.Now();

            double width = WidthOf(Span);
            ElementBounds container = ElementBounds.Fixed(0, 0, width, Size);
            long disposeStart = TileStats.Now();
            SingleComposer?.Dispose();
            TileStats.DisposeMs += TileStats.Since(disposeStart);
            SingleComposer = capi.Gui.CreateCompo(composerName, DialogBounds(coordinatesBelow: coordinatesBelow))
                .BeginChildElements(container)
                    .AddStaticCustomDraw(ElementBounds.Fixed(0, 0, width, Size), Draw)
                .EndChildElements()
                .Compose();
            AfterCompose();

            CountComposition(start, false);
        }

        void CountComposition(long start, bool reused)
        {
            double ms = TileStats.Since(start);
            TileStats.Count++;
            if (reused) TileStats.Reused++;
            TileStats.TotalMs += ms;
            TileStats.MaxMs = Math.Max(TileStats.MaxMs, ms);
            TileStats.PerTile.TryGetValue(name, out int n);
            TileStats.PerTile[name] = n + 1;
        }

        static double S(double v) => GuiElement.scaled(v);

        static CairoFont Font() => CairoFont.WhiteSmallText().WithFontSize(FontSize).WithWeight(FontWeight.Bold);

        // The font for one line, shrunk by the game's AutoFontSize when the line doesn't fit the
        // width (scaled pixels; AutoFontSize reads bounds.InnerWidth = absInnerWidth), never enlarged.
        static CairoFont LineFont(string text, double width)
        {
            CairoFont font = Font();
            ElementBounds fit = ElementBounds.Fixed(0, 0, 0, 0);
            fit.absInnerWidth = width;
            font.AutoFontSize(text, fit);
            return font;
        }

        void Draw(Context ctx, ImageSurface surface, ElementBounds b)
        {
            double x = b.drawX, y = b.drawY, w = S(WidthOf(Span)), h = S(Size);
            TileContent t = content;
            if (t == null) return;
            long drawStart = TileStats.Now();
            try
            {
                DrawContent(ctx, surface, t, x, y, w, h);
            }
            finally
            {
                TileStats.DrawMs += TileStats.Since(drawStart);
            }
        }

        void DrawContent(Context ctx, ImageSurface surface, TileContent t, double x, double y, double w, double h)
        {
            long bgStart = TileStats.Now();

            // Background as GuiElementGameOverlay (AddGameOverlay): fill, then the border shade.
            ctx.NewPath();
            ctx.Rectangle(x, y, w, h);
            ctx.SetSourceRGBA(t.Color);
            ctx.FillPreserve();
            ctx.Operator = Operator.Atop;
            ctx.SetSourceRGBA(GuiStyle.DialogBorderColor);
            ctx.LineWidth = 2;
            ctx.Stroke();
            ctx.Operator = Operator.Over;
            TileStats.BackgroundMs += TileStats.Since(bgStart);

            CairoFont font = Font();
            FontExtents fe = font.GetFontExtents();
            double lineH = fe.Ascent + fe.Descent;
            int color = ColorUtil.ColorFromRgba(font.Color);

            switch (t.Layout)
            {
                case TileLayout.Text:
                {
                    double top = y + (h - t.Lines.Length * lineH) / 2;
                    for (int i = 0; i < t.Lines.Length; i++)
                    {
                        DrawCentered(ctx, LineFont(t.Lines[i], w - 2 * S(4)), t.Lines[i], x + w / 2, top + i * lineH);
                    }
                    break;
                }
                case TileLayout.IconAbove:
                {
                    double pad = h * 0.08, gap = S(2);
                    var (asset, aspect) = icons.Get(t.Icon);
                    double iconH = Math.Min(h - 2 * pad - lineH - gap, h * IconShare);
                    double iconW = iconH * aspect;
                    if (iconW > w - 2 * pad)
                    {
                        iconW = w - 2 * pad;
                        iconH = iconW / aspect;
                    }
                    iconW *= t.IconScale;
                    iconH *= t.IconScale;
                    double top = y + (h - (iconH + gap + lineH)) / 2;
                    DrawIcon(surface, asset, x + (w - iconW) / 2, top, iconW, iconH, color);
                    DrawCentered(ctx, LineFont(t.Lines[0], w - 2 * pad), t.Lines[0], x + w / 2, top + iconH + gap);
                    break;
                }
                case TileLayout.IconLeft:
                {
                    double pad = h * 0.12;
                    var (asset, aspect) = icons.Get(t.Icon);
                    double iconH = h * IconShare * t.IconScale;
                    double iconW = iconH * aspect;
                    DrawIcon(surface, asset, x + pad, y + (h - iconH) / 2, iconW, iconH, color);

                    double textX = x + pad + iconW + pad;
                    double avail = x + w - pad - textX;
                    double top = y + (h - t.Lines.Length * lineH) / 2;

                    // Per line: the small icon in front (the arrow before the time to an upcoming
                    // storm) and the font fitted to what is left; the widest line sets the block width.
                    int n = t.Lines.Length;
                    var marks = new (IAsset asset, double w, double h)[n];
                    var fonts = new CairoFont[n];
                    double blockW = 0;
                    for (int i = 0; i < n; i++)
                    {
                        string lineIcon = t.LineIcons != null && i < t.LineIcons.Length ? t.LineIcons[i] : null;
                        double markSpace = 0;
                        if (lineIcon != null)
                        {
                            var (lineAsset, lineAspect) = icons.Get(lineIcon);
                            double markH = fe.Ascent * 0.7;
                            marks[i] = (lineAsset, markH * lineAspect, markH);
                            markSpace = marks[i].w + S(3);
                        }
                        fonts[i] = LineFont(t.Lines[i], avail - markSpace);
                        blockW = Math.Max(blockW, markSpace + fonts[i].GetTextExtents(t.Lines[i]).XAdvance);
                    }

                    double startX = t.CenterText ? textX + Math.Max(0, (avail - blockW) / 2) : textX;
                    for (int i = 0; i < n; i++)
                    {
                        double lineX = startX;
                        if (marks[i].asset != null)
                        {
                            // Around the middle of the lowercase letters.
                            DrawIcon(surface, marks[i].asset, lineX, top + i * lineH + fe.Ascent * 0.62 - marks[i].h / 2,
                                marks[i].w, marks[i].h, color);
                            lineX += marks[i].w + S(3);
                        }
                        fonts[i].SetupContext(ctx);
                        capi.Gui.Text.DrawTextLine(ctx, fonts[i], t.Lines[i], lineX, top + i * lineH);
                    }
                    break;
                }
            }
        }

        void DrawCentered(Context ctx, CairoFont font, string text, double centerX, double top)
        {
            double width = font.GetTextExtents(text).XAdvance;
            font.SetupContext(ctx);
            capi.Gui.Text.DrawTextLine(ctx, font, text, centerX - width / 2, top);
        }

        void DrawIcon(ImageSurface surface, IAsset asset, double x, double y, double w, double h, int color)
        {
            if (asset == null) return;
            long iconStart = TileStats.Now();
            capi.Gui.DrawSvg(asset, surface, (int)Math.Round(x), (int)Math.Round(y),
                Math.Max(1, (int)Math.Round(w)), Math.Max(1, (int)Math.Round(h)), color);
            TileStats.IconMs += TileStats.Since(iconStart);
            TileStats.Icons++;
        }
    }
}
