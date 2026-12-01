# <img src="modicon.png" alt="" width="64" height="64" align="absmiddle"> Temporal Storm HUD

A **Vintage Story 1.22.x** mod (tested on 1.22.7). Client-side only, so it also works on other people's servers.

Shows a persistent HUD on screen (top-left corner by default, see [Settings](#settings)):

```
Precipitation ends in 3 h 20 min
───────────────────────────────────
Temporal storm (light) in 18.0 days
Rift activity: calm, for 9 h 40 min
Temporal stability: 87%
```

The weather and temporal parts can also be shown as two separate fields, each placed anywhere on screen.

- **Precipitation forecast** (weather part, on top): when the precipitation at your position starts or ends, up to 24 in-game hours ahead (`more than 1 day` beyond that). The forecast is made for the place where you stand – the rain pattern drifts across the world – so after you move more than about 24 blocks away the line says `Stop to check the precipitation forecast`, and a new forecast is made once you stop for a moment. "Precipitation" because the forecast doesn't tell rain from snow or hail.
- **Temporal storm**: strength and time until the next storm (one decimal place in days from one day up, game hours and minutes below that); during a storm, the time until it ends.
- **Rift activity**: the current level (name taken from the game's translation) and how many in-game hours it will last.
- **Temporal stability**: the stability of the place where you stand, 0–150% (lower underground, during a storm and right next to a rift). Hidden when temporal stability is off in the world settings.

All times are in-game time.

## Screenshots

| | |
|---|---|
| **Before a storm** | |
| ![HUD close-up: precipitation ends in 9 h 49 min, heavy temporal storm in 3.2 days, calm rift activity, temporal stability 150%](docs/tempstormhud-scr02.jpg) | ![HUD in the top-left corner of the game screen on a rainy day](docs/tempstormhud-scr01.jpg) |
| **During a storm** | **Separate fields** |
| ![HUD close-up during a storm: still active for 6 h 27 min, temporal stability 4%](docs/tempstormhud-scr03.jpg) | ![Weather and temporal fields placed separately, with the settings window open on the Temporal tab](docs/tempstormhud-scr04.jpg) |

## Languages

English (default) and Polish. The HUD follows the game's language setting; for other languages it falls back to English. Translations live in `assets/tempstormhud/lang/` – contributions are welcome.

## Installation

Download `tempstormhud_X.Y.Z.zip` from Releases and put it **without unpacking** into the `VintagestoryData/Mods` folder. Remove the previous version of the mod, if any.

## Controls

`Ctrl+Shift+T` – open/close the settings window (can be changed in the game's control settings).

## Settings

The settings window has three tabs:

- **General**
  - **Show HUD** – shows or hides the whole HUD.
  - **Separate fields** – off: one field, the weather part on top and the temporal part below a thin line. On: two fields, weather and temporal, each with its own position. When the fields are separated they start exactly where the single field was, one below the other.
  - **Position** (single field) – top left, top center, top right, middle left, middle right, bottom left or bottom right.
- **Temporal** – show or hide the temporal storm, rift activity and temporal stability lines; **Position** of the temporal field (separate fields only).
- **Weather** – show or hide the precipitation forecast (no forecast is computed while it is hidden); **Position** of the weather field (separate fields only).

While the settings window is open, you can also drag a field anywhere with the mouse; its position list then shows **Custom**. A dragged field keeps its distance from the nearest screen edge, so it stays in place when the window is resized. Choosing a position from the list moves it back to that edge. Two separate fields given the same position from the list are placed one below the other (weather on top) instead of overlapping. Joining the fields again puts the single field back at its own position.

Changes apply immediately and are saved in `VintagestoryData/ModConfig/tempstormhud.json`, so there is no need to edit the file by hand. If the file can't be read, the mod uses the default settings, logs a warning and leaves the file unchanged until a setting is changed in the window.

## Limitations

- After `/nexttempstorm now` the server does not send an update to clients, so the storm countdown shows the old value until the storm starts.
- The rift activity line appears only once the server sends its data (on joining the world).
- The precipitation forecast checks every in-game hour, then refines to 10 minutes, so a dry break shorter than an hour may be missed (the game's own `/whenwillitstopraining` works the same way). While `/weather setprecip` holds the precipitation fixed, the forecast line is hidden.
- The forecast covers the vanilla weather system; mods that change how precipitation is calculated may make it inaccurate.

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
