# <img src="modicon.png" alt="" width="64" height="64" align="absmiddle"> Weather & Temporal Storm Forecast

![Weather & Temporal Storm Forecast – title image with a clock face over a Vintage Story landscape](docs/card.png)

A **Vintage Story 1.22.x** mod, also working with 1.23.0-pre.2 (tested on 1.22.7 and 1.23.0-pre.2). Client-side only, so it also works on other people's servers. Formerly *Temporal Storm HUD* (the mod id `tempstormhud` is unchanged).

Shows a persistent HUD on screen (top-left corner by default, see [Settings](#settings)):

```
5. May, 14:30 · 12°C · (sunset icon) 18:54
Precipitation ends in 3 h 20 min
Wind: 45%, change in 2 h 10 min
───────────────────────────────────
Temporal storm (light) in 18.0 days
Rift activity: calm, for 9 h 40 min
Temporal stability: 87%
```

The weather and temporal parts can also be shown as two separate fields, each placed anywhere on screen.

- **Date and time** (weather part, on top): day, month (the game's own translation) and time; the year is left out – the game's *Environment* window shows the full date.
- **Temperature** where you stand, the same value as *Outside temperature* in the *Environment* window. Optionally in °F (rounded to the nearest degree; the game itself shows only °C).
- **Sunrise / sunset**: during the day a sunset icon with the time of the next sunset, at night a sunrise icon with the time of the next sunrise (the sun above or below the horizon, as the game counts day and night). It depends on how far north or south you are; with no sunset or sunrise within a day (polar day or night) the time is shown as `—`.
- **Precipitation forecast**: when the precipitation at your position starts or ends, up to 24 in-game hours ahead (`more than 1 day` beyond that). The forecast is made for the place where you stand – the rain pattern drifts across the world – so after you move more than about 24 blocks away the line says `Stop to check the precipitation forecast`, and a new forecast is made once you stop for a moment. "Precipitation" because the forecast doesn't tell rain from snow or hail.
- **Wind**: the wind strength where you stand, in percent, as the game computes it for windmills (stronger high above sea level, much weaker below it), and the time until the wind pattern of your weather region changes. The next pattern is chosen at random by the server, so it can't be forecast – the wind may also stay about the same after the change.
- **Temporal storm**: strength and time until the next storm (one decimal place in days from one day up, game hours and minutes below that); during a storm, the time until it ends.
- **Rift activity**: the current level (name taken from the game's translation) and how many in-game hours it will last.
- **Temporal stability**: the stability of the place where you stand, 0–150% (lower underground, during a storm and right next to a rift). Hidden when temporal stability is off in the world settings.

All times are in-game time.

## Screenshots

| | |
|---|---|
| **Before a storm** | |
| ![HUD close-up: 5 July, 9:24, 20°C, sunset at 21:52; precipitation starts in more than 1 day; wind 1%, change in 7 h; heavy temporal storm in 1.2 days, high rift activity, temporal stability 150%](docs/tsh02.jpg) | ![HUD in the top-left corner of the game screen, a cloudy day in a forest](docs/tsh01.jpg) |
| **During a storm** | |
| ![HUD close-up during a storm at night: 8 January, 17:55, sunrise at 6:22; medium temporal storm still active for 3 h 04 min, medium rift activity, temporal stability 37%](docs/tsh08.jpg) | ![Weather and temporal fields during a temporal storm, the sky dark red](docs/tsh07.jpg) |
| **Settings: General** | **Separate fields** |
| ![Settings window, General tab: show HUD, separate fields off, position top left](docs/tsh03.jpg) | ![Settings window, General tab with separate fields on: the weather and temporal fields one below the other](docs/tsh04.jpg) |
| **Settings: Temporal** | **Settings: Weather** |
| ![Settings window, Temporal tab: temporal stability switched off, the temporal field dragged to the bottom-left corner (position Custom)](docs/tsh05.jpg) | ![Settings window, Weather tab: switches for date and time, temperature with a °F switch, sunrise and sunset, precipitation forecast and wind](docs/tsh06.jpg) |

## Languages

English (default) and Polish. The HUD follows the game's language setting; for other languages it falls back to English. Translations live in `assets/tempstormhud/lang/` – contributions are welcome.

## Installation

Download `tempstormhud_X.Y.Z.zip` from Releases and put it **without unpacking** into the `VintagestoryData/Mods` folder. Remove the previous version of the mod, if any.

## Controls

`Ctrl+L` – open/close the settings window (can be changed in the game's control settings).

Until 1.7.0 the default was `Ctrl+Shift+T`; it was changed because Shift (sneak) gets you off a boat. If you have ever changed this key or reset the game's controls with the mod installed, the game keeps your saved binding – change it in the control settings if you like.

## Settings

The settings window has three tabs:

- **General**
  - **Show HUD** – shows or hides the whole HUD.
  - **Separate fields** – off: one field, the weather part on top and the temporal part below a thin line. On: two fields, weather and temporal, each with its own position. When the fields are separated they start exactly where the single field was, one below the other.
  - **Position** (single field) – top left, top center, top right, middle left, middle right, bottom left or bottom right.
- **Temporal** – show or hide the temporal storm, rift activity and temporal stability lines; **Position** of the temporal field (separate fields only).
- **Weather** – show or hide the date and time, temperature (with a **°F** switch next to it), sunrise and sunset, precipitation forecast (no forecast is computed while it is hidden) and wind lines; **Position** of the weather field (separate fields only).

While the settings window is open, you can also drag a field anywhere with the mouse; its position list then shows **Custom**. A dragged field keeps its distance from the nearest screen edge, so it stays in place when the window is resized. Choosing a position from the list moves it back to that edge. Two separate fields given the same position from the list are placed one below the other (weather on top) instead of overlapping. Joining the fields again puts the single field back at its own position.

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

## License

MIT – see [LICENSE](LICENSE).
