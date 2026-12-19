using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using static TempStormHud.TempStormHudSystem;

namespace TempStormHud
{
    // The compact mode: the HUD data as 8 tiles, each placed and dragged on its own.
    //
    // Default layout ("Arrange tiles"): two rows from the chosen corner with the default margin,
    // weather on top (with a bottom anchor the temporal row is at the bottom), aligned to the
    // corner's side. Laid out are the tiles switched on in the settings and not dragged away,
    // whether or not they have data right now: a tile switched off leaves no gap, and a tile that
    // gets its data later (rifts after the server's packet) doesn't land on another one.
    // A dragged tile keeps its own position (TempStormHudConfig.Tiles) and leaves the layout.
    public class CompactHud
    {
        // In the order of the default layout: the weather row, then the temporal row.
        public static readonly string[] Names = { "date", "temperature", "sun", "precipitation", "wind", "stability", "storm", "rifts" };
        static readonly int[] Spans = { 1, 1, 1, 2, 2, 1, 3, 3 };
        static readonly int[] Rows = { 0, 0, 0, 0, 0, 1, 1, 1 };
        const int TileCount = 8;

        const double Alpha = 0.75;
        static readonly double[] Olive = { 122 / 255.0, 138 / 255.0, 74 / 255.0, Alpha };
        // Temporal tiles: rust brown, darker the more dangerous (index 0 = lightest).
        static readonly double[][] Rust = { RustShade(0.36), RustShade(0.26), RustShade(0.17), RustShade(0.09) };
        // Icon scales (author, test board sample 3).
        const double SmallIcon = 0.64, TemporalIcon = 0.8, RiftIcon = 0.96;

        readonly ICoreClientAPI capi;
        readonly TempStormHudSystem system;
        readonly Func<bool> canDrag;
        readonly CompactIcons icons;
        // Created on first use, so the text mode composes no tiles.
        readonly CompactTile[] tiles = new CompactTile[TileCount];
        // The placement last given to each tile (null: not created yet).
        readonly Placement[] placed = new Placement[TileCount];

        // Snapping while a tile is dragged: an edge closer than this (GUI units) to an edge of another
        // tile (touching with the layout gap, or lined up) or to the window edge (default margin).
        const double SnapDistance = 8;
        // The tile being dragged (-1: none). It leaves the layout as soon as it is picked up, so the
        // other tiles close the gap before it is dropped and it snaps to where they will stay.
        int draggingTile = -1;
        // The anchor of the tile the dragged one is snapped to (null: none, see CompactTile.DropAnchor).
        EnumDialogArea? snappedAnchor;
        HudData lastData;

        // TEST ONLY (1.9.0-test.*): composing time of the tiles, logged once a minute.
        long statsStart;

        struct Placement
        {
            public EnumDialogArea Area;
            public double X, Y;
            public bool Equals(Placement o) => Area == o.Area && X == o.X && Y == o.Y;
        }

        public CompactHud(ICoreClientAPI capi, TempStormHudSystem system, Func<bool> canDrag)
        {
            this.capi = capi;
            this.system = system;
            this.canDrag = canDrag;
            icons = new CompactIcons(capi);
        }

        // data = null: all tiles hidden.
        public void Update(HudData data)
        {
            if (data == null)
            {
                Hide();
                return;
            }
            lastData = data;

            TempStormHudConfig config = system.Config;
            bool[] enabled =
            {
                config.ShowDate, config.ShowTemperature, config.ShowSun, config.ShowPrecipitation, config.ShowWind,
                config.ShowStability, config.ShowStorm, config.ShowRifts
            };
            TileContent[] contents = Build(data, config.Fahrenheit);
            Placement[] placements = Layout(enabled, out bool[] inLayout);
            int coordinatesTile = CoordinatesTile(inLayout, contents);

            for (int i = 0; i < TileCount; i++)
            {
                if (!enabled[i] || contents[i] == null)
                {
                    if (tiles[i] != null && tiles[i].IsOpened()) tiles[i].TryClose();
                    continue;
                }

                CompactTile tile = GetTile(i, placements[i]);
                if (!placements[i].Equals(placed[i]))
                {
                    placed[i] = placements[i];
                    tile.SetPlacement(placements[i].Area, placements[i].X, placements[i].Y);
                }
                tile.SetCoordinatesBelow(i == coordinatesTile);
                tile.SetContent(contents[i]);
                if (!tile.IsOpened()) tile.TryOpen();
                tile.CheckLayout();
            }

            LogStats();
        }

        public void Hide()
        {
            foreach (CompactTile tile in tiles)
            {
                if (tile != null && tile.IsOpened()) tile.TryClose();
            }
        }

        CompactTile GetTile(int i, Placement p)
        {
            if (tiles[i] != null) return tiles[i];
            string name = Names[i];
            var tile = new CompactTile(capi, name, Spans[i], icons, p.Area, p.X, p.Y);
            tile.CanDrag = canDrag;
            tile.OnDragStart = () =>
            {
                draggingTile = i;
                snappedAnchor = null;
                if (lastData != null) Update(lastData);
            };
            tile.Snap = (ref double x, ref double y) => SnapTile(i, ref x, ref y);
            tile.SnappedAnchor = () => snappedAnchor;
            tile.OnDragged = (area, x, y) =>
            {
                // The tile has placed itself already.
                draggingTile = -1;
                snappedAnchor = null;
                placed[i] = new Placement { Area = area, X = x, Y = y };
                system.SetTilePosition(name, area, x, y);
            };
            placed[i] = p;
            tiles[i] = tile;
            return tile;
        }

        // Dragged tiles at their stored positions, the others in two rows from the chosen corner.
        Placement[] Layout(bool[] enabled, out bool[] inLayout)
        {
            var result = new Placement[TileCount];
            inLayout = new bool[TileCount];
            EnumDialogArea corner = system.TilesArea;

            for (int i = 0; i < TileCount; i++)
            {
                if (system.Config.Tiles.TryGetValue(Names[i], out TilePlacement own))
                {
                    result[i] = new Placement { Area = ParseAnchor(own.Position), X = own.OffsetX ?? 0, Y = own.OffsetY ?? 0 };
                }
                else if (i == draggingTile)
                {
                    result[i] = placed[i]; // out of the layout, placed by the drag
                }
                else
                {
                    inLayout[i] = enabled[i];
                }
            }

            bool[] rowUsed = new bool[2];
            for (int i = 0; i < TileCount; i++) if (inLayout[i]) rowUsed[Rows[i]] = true;
            int rowCount = (rowUsed[0] ? 1 : 0) + (rowUsed[1] ? 1 : 0);

            int anchorIndex = Array.IndexOf(DraggableHud.Anchors, corner);
            int column = anchorIndex % 3;   // 0 left, 1 center, 2 right
            int band = anchorIndex / 3;     // 0 top, 1 middle, 2 bottom
            const double Step = CompactTile.Size + CompactTile.Gap;

            for (int row = 0; row < 2; row++)
            {
                if (!rowUsed[row]) continue;
                // Slot from the top: a row alone takes the first one.
                int slot = row == 1 && rowUsed[0] ? 1 : 0;
                double y = band == 0 ? DraggableHud.Margin + slot * Step
                    : band == 2 ? -(DraggableHud.Margin + (rowCount - 1 - slot) * Step)
                    : (slot - (rowCount - 1) / 2.0) * Step;

                double rowWidth = -CompactTile.Gap;
                for (int i = 0; i < TileCount; i++)
                {
                    if (inLayout[i] && Rows[i] == row) rowWidth += CompactTile.WidthOf(Spans[i]) + CompactTile.Gap;
                }

                // The offset is added after alignment: from the left edge, from the right edge
                // (negative) or from the centered position.
                double done = 0;
                for (int i = 0; i < TileCount; i++)
                {
                    if (!inLayout[i] || Rows[i] != row) continue;
                    double w = CompactTile.WidthOf(Spans[i]);
                    double x = column == 0 ? DraggableHud.Margin + done
                        : column == 2 ? -(DraggableHud.Margin + rowWidth - done - w)
                        : -rowWidth / 2 + done + w / 2;
                    result[i] = new Placement { Area = corner, X = x, Y = y };
                    done += w + CompactTile.Gap;
                }
            }
            return result;
        }

        // The nearest snapping target on one axis.
        struct SnapAxis
        {
            public double Value, Distance;
            public int Tile;        // -1: the window edge or nothing
            public bool Contact;    // touching the tile (not only lined up with it)

            public SnapAxis(double value)
            {
                Value = value;
                Distance = SnapDistance;
                Tile = -1;
                Contact = false;
            }

            public void Consider(double target, double current, int tile, bool contact)
            {
                double d = Math.Abs(target - current);
                if (d >= Distance) return;
                Distance = d;
                Value = target;
                Tile = tile;
                Contact = contact;
            }
        }

        // x, y: top-left corner of the dragged tile i in GUI units (screen); moved to the nearest
        // snapping target on each axis, if any. Remembers the anchor of the tile it snaps to.
        void SnapTile(int i, ref double x, ref double y)
        {
            CompactTile me = tiles[i];
            double scale = DraggableHud.Scale;
            double w = CompactTile.WidthOf(Spans[i]);
            double h = CompactTile.Size;
            const double Gap = CompactTile.Gap;

            var sx = new SnapAxis(x);
            var sy = new SnapAxis(y);
            sx.Consider(me.EdgeLeft, x, -1, false);
            sx.Consider(me.EdgeRight, x, -1, false);
            sy.Consider(me.EdgeTop, y, -1, false);
            sy.Consider(me.EdgeBottom, y, -1, false);

            for (int j = 0; j < TileCount; j++)
            {
                CompactTile other = tiles[j];
                if (j == i || other == null || !other.IsOpened() || other.SingleComposer == null) continue;
                ElementBounds b = other.SingleComposer.Bounds;
                double ox = b.absX / scale;
                double oy = b.absY / scale;
                double ow = CompactTile.WidthOf(Spans[j]);
                double oh = CompactTile.Size;

                // Side by side (the rows overlap or nearly): touching on the left or right.
                if (y < oy + oh + SnapDistance && y + h > oy - SnapDistance)
                {
                    sx.Consider(ox + ow + Gap, x, j, true);
                    sx.Consider(ox - Gap - w, x, j, true);
                }
                // One above the other: touching at the top or bottom.
                if (x < ox + ow + SnapDistance && x + w > ox - SnapDistance)
                {
                    sy.Consider(oy + oh + Gap, y, j, true);
                    sy.Consider(oy - Gap - h, y, j, true);
                }
                // Lined up with a tile it nearly touches on the other axis (only then, so lining up
                // never puts one tile onto another): left or right edges, top or bottom edges.
                if (Math.Abs(y - (oy + oh + Gap)) < SnapDistance || Math.Abs(y + h + Gap - oy) < SnapDistance)
                {
                    sx.Consider(ox, x, j, false);
                    sx.Consider(ox + ow - w, x, j, false);
                }
                if (Math.Abs(x - (ox + ow + Gap)) < SnapDistance || Math.Abs(x + w + Gap - ox) < SnapDistance)
                {
                    sy.Consider(oy, y, j, false);
                    sy.Consider(oy + oh - h, y, j, false);
                }
            }

            x = sx.Value;
            y = sy.Value;

            // The anchor comes from a touched tile first, then from a lined-up one.
            int anchorTile = sx.Contact ? sx.Tile
                : sy.Contact ? sy.Tile
                : sx.Tile >= 0 ? sx.Tile
                : sy.Tile;
            snappedAnchor = anchorTile >= 0 ? placed[anchorTile].Area : (EnumDialogArea?)null;
        }

        // In the top right corner the vanilla coordinates box places itself below the first opened
        // GUI aligned exactly RightTop. Only one shown tile of the lowest laid-out row keeps that
        // alignment (the others use RightFixed), so the box goes below the whole layout.
        int CoordinatesTile(bool[] inLayout, TileContent[] contents)
        {
            if (system.TilesArea != EnumDialogArea.RightTop) return -1;
            for (int row = 1; row >= 0; row--)
            {
                for (int i = 0; i < TileCount; i++)
                {
                    if (inLayout[i] && Rows[i] == row && contents[i] != null) return i;
                }
            }
            return -1;
        }

        static EnumDialogArea ParseAnchor(string value)
        {
            foreach (EnumDialogArea area in DraggableHud.Anchors)
            {
                if (area.ToString() == value) return area;
            }
            return EnumDialogArea.LeftTop;
        }

        // The content of every tile; null = no data (the tile is hidden).
        TileContent[] Build(HudData d, bool fahrenheit)
        {
            var c = new TileContent[TileCount];

            if (d.Date != null)
            {
                c[0] = TextTile(Olive,
                    L("compact-date", d.Date.Day.ToString(Culture), L("compact-month-" + d.Date.Month)),
                    WeatherInfo.FormatClock(d.Date.HourOfDay));
            }

            if (d.Temperature.HasValue)
            {
                c[1] = TextTile(Olive, L(fahrenheit ? "compact-temperature-f" : "compact-temperature",
                    WeatherInfo.Degrees(d.Temperature.Value, fahrenheit)));
            }

            if (d.Sun != null)
            {
                // Polar day or night: no change within a day.
                c[2] = new TileContent
                {
                    Color = Olive,
                    Layout = TileLayout.IconAbove,
                    Icon = d.Sun.Day ? "compact-sunset" : "compact-sunrise",
                    Lines = new[] { double.IsNaN(d.Sun.Clock) ? "—" : WeatherInfo.FormatClock(d.Sun.Clock) }
                };
            }

            if (d.Precipitation != null)
            {
                PrecipState p = d.Precipitation;
                // Away from the last forecast: a cloud and "?" until the player stops.
                string icon = p.StandStill ? "precip-cloud" : p.Raining ? "precip-rain" : "precip-sun";
                string time = p.StandStill ? "?" : double.IsNaN(p.HoursLeft) ? L("compact-time-over-day") : Hours(p.HoursLeft);
                c[3] = IconLeftTile(Olive, icon, SmallIcon, time);
            }

            if (d.Wind != null)
            {
                string percent = d.Wind.Percent.ToString(Culture) + "%";
                c[4] = d.Wind.HoursLeft.HasValue
                    ? IconLeftTile(Olive, "wind", SmallIcon, percent, Hours(d.Wind.HoursLeft.Value))
                    : IconLeftTile(Olive, "wind", SmallIcon, percent);
            }

            if (d.Stability.HasValue)
            {
                int s = d.Stability.Value;
                // 100% = balance; below it the player's own stability drops.
                int shade = s >= 100 ? 0 : s >= 50 ? 1 : s >= 20 ? 2 : 3;
                c[5] = new TileContent
                {
                    Color = Rust[shade],
                    Layout = TileLayout.IconAbove,
                    Icon = "stability",
                    IconScale = TemporalIcon,
                    Lines = new[] { s.ToString(Culture) + "%" }
                };
            }

            if (d.Storm != null)
            {
                StormState st = d.Storm;
                int shade = st.Active ? 3 : st.Strength == "Heavy" ? 2 : st.Strength == "Medium" ? 1 : 0;
                TileContent storm = IconLeftTile(Rust[shade], "storm-active", TemporalIcon,
                    Capitalize(TemporalInfo.Strength(st.Strength)), Days(st.DaysLeft));
                storm.CenterText = true;
                // An arrow before the time to an upcoming storm; none while it lasts.
                if (!st.Active) storm.LineIcons = new[] { null, "arrow" };
                c[6] = storm;
            }

            if (d.Rifts != null)
            {
                string code = d.Rifts.Code;
                int shade = code == "apocalyptic" ? 3
                    : code == "high" || code == "veryhigh" ? 2
                    : code == "medium" ? 1 : 0;
                // The game's own name of the level.
                TileContent rifts = IconLeftTile(Rust[shade], "rift", RiftIcon,
                    Lang.Get("rift-activity-" + code), Hours(d.Rifts.HoursLeft));
                rifts.CenterText = true;
                c[7] = rifts;
            }

            return c;
        }

        static TileContent TextTile(double[] color, params string[] lines)
            => new TileContent { Color = color, Layout = TileLayout.Text, Lines = lines };

        static TileContent IconLeftTile(double[] color, string icon, double scale, params string[] lines)
            => new TileContent { Color = color, Layout = TileLayout.IconLeft, Icon = icon, IconScale = scale, Lines = lines };

        // "12h 05m"; "0m" instead of a negative time (until the server sends new data).
        static string Hours(double hours)
        {
            if (hours <= 0) return L("compact-time-moment");
            int h = (int)hours;
            int m = Math.Clamp((int)((hours - h) * 60), 0, 59);
            return L("compact-time-hm", h.ToString(Culture), m.ToString("00", Culture));
        }

        // "1.2d" from a day up, otherwise hours and minutes.
        string Days(double days)
        {
            if (days >= 1) return L("compact-time-days", days.ToString("0.0", Culture));
            return Hours(days * capi.World.Calendar.HoursPerDay);
        }

        static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], Culture) + s.Substring(1);

        // "Rudy brąz" (author): HSL 18°, 55%, the given lightness.
        static double[] RustShade(double l)
        {
            const double h = 18, s = 0.55;
            double chroma = (1 - Math.Abs(2 * l - 1)) * s;
            double x = chroma * (1 - Math.Abs(h / 60 % 2 - 1));
            double m = l - chroma / 2;
            return new[] { chroma + m, x + m, m, Alpha };
        }

        // TEST ONLY: once a minute, how often the tiles were composed and how long it took.
        void LogStats()
        {
            long now = capi.ElapsedMilliseconds;
            if (statsStart == 0) statsStart = now;
            if (now - statsStart < 60000) return;
            int n = TileStats.Count;
            if (n > 0)
            {
                // Average per composition; "other" = composing without drawing (bounds, surface, texture upload).
                double other = TileStats.TotalMs - TileStats.DisposeMs - TileStats.DrawMs;
                double text = TileStats.DrawMs - TileStats.BackgroundMs - TileStats.IconMs;
                var perTile = new List<string>();
                foreach (var pair in TileStats.PerTile) perTile.Add(pair.Key + " " + pair.Value);
                capi.Logger.Notification(
                    "[tempstormhud] compact test: {0} tile compositions ({12} recomposed in place) in {1:0} s, avg {2:0.000} ms, max {3:0.000} ms; " +
                    "avg parts: dispose {4:0.000}, draw {5:0.000} (background {6:0.000}, icons {7:0.000} for {8} icons, text {9:0.000}), other {10:0.000}; " +
                    "per tile: {11}",
                    n, (now - statsStart) / 1000.0, TileStats.TotalMs / n, TileStats.MaxMs,
                    TileStats.DisposeMs / n, TileStats.DrawMs / n, TileStats.BackgroundMs / n, TileStats.IconMs / n, TileStats.Icons,
                    text / n, other / n, string.Join(", ", perTile), TileStats.Reused);
            }
            if (TileStats.Moved > 0)
            {
                capi.Logger.Notification(
                    "[tempstormhud] compact test: {0} tile moves without composing, avg {1:0.000} ms",
                    TileStats.Moved, TileStats.MoveMs / TileStats.Moved);
            }
            TileStats.Reset();
            statsStart = now;
        }

        public void Dispose()
        {
            foreach (CompactTile tile in tiles)
            {
                tile?.TryClose();
                tile?.Dispose();
            }
        }
    }
}
