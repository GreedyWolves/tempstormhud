# <img src="modicon.png" alt="" width="64" height="64" align="absmiddle"> Weather & Temporal Storm Forecast

![Weather & Temporal Storm Forecast – title image with a gear-shaped clock over a Vintage Story landscape and four compact mode tiles in the corner](docs/card.png)

A **Vintage Story 1.22.x** mod, also working with 1.23.0-rc.1 (tested on 1.22.8 and 1.23.0-rc.1). Client-side only, so it also works on other people's servers. Formerly *Temporal Storm HUD* (the mod id `tempstormhud` is unchanged).

Shows a persistent HUD on screen (top-left corner by default, see [Settings](#settings)):

```
5. May, 14:30 · 12°C · (sunset icon) 18:54
Precipitation ends in 3 h 20 min
Speed: 4.3 m/s
Wind: 45%, change in 2 h 10 min
───────────────────────────────────
Temporal storm (light) in 18.0 days
Rift activity: calm, for 9 h 40 min
Temporal stability: 87%
```

The weather and temporal parts can also be shown as two separate fields, each placed anywhere on screen – or, in [compact mode](#compact-mode), as small tiles with icons.

- **Date and time** (weather part, on top): day, month (the game's own translation) and time; the year is left out – the game's *Environment* window shows the full date.
- **Temperature** where you stand, the same value as *Outside temperature* in the *Environment* window. Optionally in °F (rounded to the nearest degree; the game itself shows only °C).
- **Sunrise / sunset**: during the day a sunset icon with the time of the next sunset, at night a sunrise icon with the time of the next sunrise (the sun above or below the horizon, as the game counts day and night). It depends on how far north or south you are; with no sunset or sunrise within a day (polar day or night) the time is shown as `—`.
- **Precipitation forecast**: when the precipitation at your position starts or ends, up to 24 in-game hours ahead (`more than 1 day` beyond that). The forecast is made for the place where you stand – the rain pattern drifts across the world – so after you move more than about 24 blocks away the line says `Stop to check the precipitation forecast`, and a new forecast is made once you stop for a moment. "Precipitation" because the forecast doesn't tell rain from snow or hail.
- **Speed**: how fast you are moving horizontally, in meters (blocks) per real second, averaged over about the last second; `0 m/s` when you stand still. In compact mode it is shown on the precipitation tile, only while there is no forecast to show.
- **Wind**: the wind strength where you stand, in percent, as the game computes it for windmills (stronger high above sea level, much weaker below it), and the time until the wind pattern of your weather region changes. The next pattern is chosen at random by the server, so it can't be forecast – the wind may also stay about the same after the change.
- **Temporal storm**: strength and time until the next storm (one decimal place in days from one day up, game hours and minutes below that); during a storm, the time until it ends. Hidden when temporal storms or temporal stability are off in the world settings (the game runs no storms without temporal stability).
- **Rift activity**: the current level (name taken from the game's translation) and how many in-game hours it will last.
- **Temporal stability**: the stability of the place where you stand, 0–150% (lower underground, during a storm and right next to a rift). Hidden when temporal stability is off in the world settings.

All times are in-game time.

## Compact mode

With **Compact mode** on (settings, General page) the same data is shown as tiles instead of text lines: the weather tiles in one row, the temporal tiles below them. Each tile can also be dragged anywhere on its own (see [Settings](#settings)).

![Compact mode close-up: 2 Aug, 18:01, 24°C, sunset at 19:15, no precipitation for more than a day, wind 15% changing in 19h 32m; temporal stability 150%, heavy temporal storm in 12.0 days, medium rift activity for 10h 24m](docs/tiles.jpg)

| Icon | Tile | Shows |
|:-:|---|---|
| | **Date** | Day, short month name and time. |
| | **Temperature** | The temperature where you stand, in °C or °F. |
| <img src="docs/legend/sunset.svg" width="32" height="32" alt="Sunset icon"> | **Sun** | During the day: the time of the next sunset. |
| <img src="docs/legend/sunrise.svg" width="32" height="32" alt="Sunrise icon"> | | At night: the time of the next sunrise (`—` with no change within a day). |
| <img src="docs/legend/precip-sun.svg" width="32" height="32" alt="Sun icon"> | **Precipitation** | Dry now: the time until precipitation starts. |
| <img src="docs/legend/precip-rain.svg" width="32" height="32" alt="Rain cloud icon"> | | Raining or snowing now: the time until it stops. |
| <img src="docs/legend/precip-cloud.svg" width="32" height="32" alt="Cloud icon"> | | `?` – you have moved away from where the forecast was made; stop for a moment to get a new one. |
| <img src="docs/legend/speed.svg" width="32" height="32" alt="Speed icon"> | | Your speed, instead of `?` while you are moving. |
| <img src="docs/legend/wind.svg" width="32" height="32" alt="Wind icon"> | **Wind** | The strength in percent and the time until the wind pattern changes. |
| <img src="docs/legend/stability.svg" width="32" height="32" alt="Temporal stability icon"> | **Temporal stability** | The stability of the place where you stand. |
| <img src="docs/legend/storm.svg" width="32" height="32" alt="Temporal storm icon"> | **Temporal storm** | The strength and, after an arrow, the time until the next storm. During a storm: the time until it ends (no arrow). |
| <img src="docs/legend/rift.svg" width="32" height="32" alt="Rift icon"> | **Rift activity** | The level (the game's own name) and how long it lasts. |

Times are shown as `12h 05m`; the time until a storm from one day up in days (`11.7d`); `>1d` means no change within a day.

The temporal tiles get darker the more dangerous it is:

| Background | Temporal stability | Temporal storm | Rift activity |
|:-:|---|---|---|
| <img src="docs/legend/shade0.svg" width="40" height="20" alt="Lightest shade"> | 100% and more | light | calm, low |
| <img src="docs/legend/shade1.svg" width="40" height="20" alt="Second shade"> | 50–99% | medium | medium |
| <img src="docs/legend/shade2.svg" width="40" height="20" alt="Third shade"> | 20–49% | heavy | high, very high |
| <img src="docs/legend/shade3.svg" width="40" height="20" alt="Darkest shade"> | below 20% | storm now | apocalyptic |

## Screenshots

| | |
|---|---|
| **Before a storm (separate fields)** | **During a storm** |
| ![Weather and temporal fields one below the other in the top-left corner at dusk: 2 August, 19:46, 24°C, sunrise at 4:47; heavy temporal storm in 11.9 days, medium rift activity, temporal stability 150%](docs/tempstormhud_01.jpg) | ![The same fields during a temporal storm, the world dark red: heavy temporal storm still active for 3 h 25 min, temporal stability 11%](docs/tempstormhud_07.jpg) |
| **Settings: General** | **Settings: Temporal** |
| ![Settings window, General page: show HUD and show speed on, compact mode and separate fields off, position top left; the single field in the top-left corner](docs/tempstormhud_02.jpg) | ![Settings window, Temporal page: temporal stability switched off, the temporal field dragged next to the weather field (position Custom)](docs/tempstormhud_03.jpg) |
| **Settings: Weather** | **Settings: compact mode** |
| ![Settings window, Weather page: switches for date and time, temperature, temperature in °F, sunrise and sunset, precipitation forecast and wind; position top left](docs/tempstormhud_04.jpg) | ![Settings window, General page with compact mode on and Arrange tiles set to top left; the tiles in two rows in the top-left corner](docs/tempstormhud_05.jpg) |
| **Tiles dragged apart** | **Compact mode during a storm** |
| ![The weather tiles in the top row, the temporal tiles dragged one below the other at the left edge; Arrange tiles shows Custom](docs/tempstormhud_06.jpg) | ![Compact tiles during a temporal storm, the world dark red: temporal stability 11% and heavy storm for 3h 20m on the darkest tiles](docs/tempstormhud_08.jpg) |

## Languages

English (default) and Polish. The HUD follows the game's language setting; for other languages it falls back to English. Translations live in `assets/tempstormhud/lang/` – contributions are welcome.

## Installation

Download `tempstormhud_X.Y.Z.zip` from Releases and put it **without unpacking** into the `VintagestoryData/Mods` folder. Remove the previous version of the mod, if any.

## Controls

`Ctrl+L` – open/close the settings window (can be changed in the game's control settings).

Until 1.7.0 the default was `Ctrl+Shift+T`; it was changed because Shift (sneak) gets you off a boat. If you have ever changed this key or reset the game's controls with the mod installed, the game keeps your saved binding – change it in the control settings if you like.

## Settings

The settings window has a menu with three pages and a search field that looks through all of them (names and descriptions, also without diacritics). Drag the window by its title, resize it by its bottom-right corner; it remembers its place and size. `Escape` closes it.

With [Light Info](https://github.com/GreedyWolves/lightinfo) 0.4.0 or newer installed, both mods share one settings window. Each has its own group of pages in the menu – click the name of a mod to fold or unfold it – and its own hotkey, which opens the window on its pages. Neither mod needs the other.

- **General**
  - **Show HUD** – shows or hides the whole HUD.
  - **Compact mode** – tiles instead of text lines (see [Compact mode](#compact-mode)). Off by default. After switching, the HUD stays in the same corner, unless a field or a tile has been dragged to its own position.
  - **Show speed** – the speed line; in compact mode, the speed on the precipitation tile while you travel. With it off, that tile shows `?` instead.
  - **Arrange tiles** (compact mode) – lays all the tiles out again, in two rows from the chosen corner: top left, top right, middle left, middle right, bottom left or bottom right.
  - **Separate fields** (text mode) – off: one field, the weather part on top and the temporal part below a thin line. On: two fields, weather and temporal, each with its own position. When the fields are separated they start exactly where the single field was, one below the other.
  - **Position** (text mode, single field) – top left, top right, middle left, middle right, bottom left or bottom right.
- **Temporal** – show or hide the temporal storm, rift activity and temporal stability lines; **Position** of the temporal field (separate fields only). The storm and stability switches are locked when the world settings turn these features off; your own setting is kept for other worlds.
- **Weather** – show or hide the date and time, temperature (**Temperature in °F** switches the unit), sunrise and sunset, precipitation forecast (no forecast is computed while it is hidden) and wind lines; **Position** of the weather field (separate fields only).

The switches on the Temporal and Weather pages apply to the tiles too: a hidden line also hides its tile, and the other tiles close up.

While the settings window is open, you can also drag a field anywhere with the mouse; its position list then shows **Custom**. A dragged field keeps its distance from the nearest screen edge, so it stays in place when the window is resized. Choosing a position from the list moves it back to that edge. Two separate fields given the same position from the list are placed one below the other (weather on top) instead of overlapping. Joining the fields again puts the single field back at its own position.

In compact mode each tile is dragged on its own. While you drag, it snaps to the tiles next to it (touching them with the usual gap, or lined up with their edges) and to the default distance from the window edge; the other tiles close the gap it leaves. A dragged tile keeps its distance from the top or bottom edge, and a tile snapped to another one moves together with it when the window is resized. **Arrange tiles** then shows **Custom**; choosing a corner from the list puts all the tiles back into the layout.

Changes apply immediately and are saved in `VintagestoryData/ModConfig/tempstormhud.json`, so there is no need to edit the file by hand. If the file can't be read, the mod uses the default settings, logs a warning and leaves the file unchanged until a setting is changed in the window.

## Limitations

- After `/nexttempstorm now` the server does not send an update to clients, so the storm countdown shows the old value until the storm starts.
- The rift activity line appears only once the server sends its data (on joining the world).
- The precipitation forecast checks every in-game hour, then refines to 10 minutes, so a dry break shorter than an hour may be missed (the game's own `/whenwillitstopraining` works the same way). While `/weather setprecip` holds the precipitation fixed, the forecast line is hidden.
- The forecast covers the vanilla weather system; mods that change how precipitation is calculated may make it inaccurate.
- The wind in one place is a blend of the nearest weather regions, so near a region border the strength may change sooner than the shown time (a neighbouring region's pattern changes).

## Building

Requirements: .NET 10 SDK and the `VINTAGE_STORY` environment variable pointing to the game's installation folder:

```powershell
[Environment]::SetEnvironmentVariable("VINTAGE_STORY", "$Env:AppData\Vintagestory", "User")
```

```powershell
dotnet build                  # compile check + zip in bin/release/
dotnet build -p:Deploy=true   # also replaces the mod in %AppData%\VintagestoryData\Mods
```

The mod is distributed as a zip containing the `.cs` source and assets – the game compiles it itself on startup. The `.csproj` project is used to check the code against the game's libraries and to package the zip.

`src/lib/` is a copy of [ModUi](https://github.com/GreedyWolves/modui), the settings window library shared by the GreedyWolves mods. If the original is in `../modui/src`, the build warns when the copy differs from it.

## License

MIT – see [LICENSE](LICENSE).
