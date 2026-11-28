# LCARS Home for Windows 11

A modern rebuild of the 2012 Gluon/LCARS home computer software (the WinForms app in `../Source`)
as a native Windows 11 app on WPF and .NET 8.

## What it looks like

The screens are the original ones. `tools/generate_xaml.py` reads the WinForms designer files in `../Source`
(`*.Designer.cs`) and writes each screen as XAML with the same positions, sizes, fonts (Impact), colours,
curved corners and texts. The panel code (`Panels/*.xaml.cs`) is ported line by line from the original
`.cs` files, and `Gluon/` has WPF versions of the original display controls (DisplayButton, DisplayBar,
DisplayLabel, the corner curves, the flashing, the build-up animation when a screen opens, and so on).

The colours are those of the original Settings.cfg. To change them, put a Settings.cfg in the original format
(`colors { 0 = -16777216; ... }`) next to `LcarsHome.exe` or in `%LOCALAPPDATA%\LcarsHome`.

The original ran at 1280×1024; the whole screen is scaled to fit the monitor, with black bars on wider screens.

## Screens

| Screen | Notes |
| --- | --- |
| **Overview** | Clock, the agenda for the coming days and the notes, with the access, environment, multimedia and technical menus. The tech panel shows a live traceroute (NET) and disk and memory use (SYS) |
| **Access** | The PIN pad (code 0000) the original asked for before the agenda, notes and groceries |
| **Agenda** | Week view, day view and the item editor, with Pascal/Marlies/birthday colours, repeats and alarms |
| **Notes** | Notes list, editor and on-screen keyboard |
| **Groceries** | Three lists, the most used items for quick adding, and the Add screen |
| **Buienradar** | The radar loop recoloured as in the original, with rain incoming and clear times |
| **System failure** | Shown when something goes wrong, with restart buttons |

New compared with the original: agenda alarms now go off. The overview comes up, the agenda button flashes
with the appointment and the alarm sound plays until the screen is touched.

Buienradar's old `loop.gif` address no longer exists, so the current Buienradar animation is used. Rain at home
is checked at the pixel under the crosshair (as in the original). To move the crosshair to your own location, set
the pixel on the 500×512 radar image in Settings.cfg, for example `buienradar.x = 235;` and `buienradar.y = 338;`.
`buienradar.name`, `buienradar.lat` and `buienradar.lon` change the place name and coordinates shown beside it,
and `buienradar.url`, `buienradar.rainurl` and `buienradar.frameminutes` can be set too.

Not ported, so their buttons are shown disabled as in the original when something was unavailable:
NS train times, the media player and library, internet, downloads, map, Bluetooth transfer, the web remote
and the power scripts.

Data lives in one SQLite file at `%LOCALAPPDATA%\LcarsHome\lcars.db`, so no MySQL server is needed anymore.

## Running

Download the `LcarsHome-win-x64` artifact from the latest **Windows 11 app** GitHub Actions run, unzip it and
start `LcarsHome.exe`. It's self-contained, so .NET doesn't need to be installed.

Options:

- It starts full screen, like the original. `--windowed` starts in a window. **F11** toggles full screen,
  **Esc** leaves it and **Ctrl+Shift+X** closes the program (as in the original).
- `--db <path>` uses a different database file, for example one in a synced folder.

## Building

```
cd win11
dotnet test tests/LcarsHome.Core.Tests
dotnet run --project src/LcarsHome
```

Needs the .NET 8 SDK. The app itself only runs on Windows; `LcarsHome.Core` (storage, recurrence, alarms) and its
tests run anywhere.

## Layout

- `src/LcarsHome.Core`: SQLite repositories, recurrence, alarms and the radar image processing (no UI)
- `src/LcarsHome/Gluon`: the original display controls, palette, sounds and data classes, in WPF
- `src/LcarsHome/Panels`: the screens. `*.xaml` is generated, `*.xaml.cs` is the ported panel code
- `tools/generate_xaml.py`: regenerates the XAML from `../Source` (`python3 win11/tools/generate_xaml.py`)
- `tests/LcarsHome.Core.Tests`: xUnit tests for the core

The CI run also saves a screenshot of every screen in the `screenshots` artifact.
