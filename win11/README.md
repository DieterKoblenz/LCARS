# LCARS Home for Windows 11

A modern rebuild of the 2012 Gluon/LCARS home computer software (the WinForms app in `../Source`)
as a native Windows 11 app on WPF and .NET 8.

## What's in v1

| Page | What it does |
| --- | --- |
| **Overview** | Live clock and date, the next 7 days of appointments, counts for groceries/notes, the latest note |
| **Agenda** | Week view (Monday–Sunday), add/edit/delete appointments, all-day items, weekly/monthly/yearly repeats, alarms (at start, 15 min, 1 hour, 1 day before) and colour tags. Yearly items show the count, e.g. `Birthday - 46` |
| **Notes** | List of notes with an editor that autosaves |
| **Groceries** | Shopping list with counts, tap an item to remove one, quick-add from frequently or recently bought items, copy list to clipboard |
| **Radar** | Animated Buienradar rain forecast, refreshed every 5 minutes |

When an alarm goes off, a full-screen alert appears with the original alarm sound until you acknowledge it.
Every button plays the original LCARS beep; the sounds are taken from `../Build/Sounds`.

Data lives in one SQLite file at `%LOCALAPPDATA%\LcarsHome\lcars.db`, so no MySQL server is needed anymore.

## Running

Download the `LcarsHome-win-x64` artifact from the latest **Windows 11 app** GitHub Actions run, unzip it and
start `LcarsHome.exe`. It's self-contained, so .NET doesn't need to be installed.

Options:

- `--kiosk` starts full screen (for a wall-mounted touchscreen). **F11** toggles full screen, **Esc** leaves it.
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

- `src/LcarsHome.Core`: models, SQLite repositories, recurrence expansion and alarm scheduling (no UI)
- `src/LcarsHome`: the WPF app (LCARS theme in `Theme/Lcars.xaml`, the elbow frame in `Controls/Elbow.cs`, pages in `Views/`)
- `tests/LcarsHome.Core.Tests`: xUnit tests for the core

## Not ported (yet)

NS train departures (the NS API now needs a personal key), the media player and library, the built-in browser,
network ping/traceroute, Bluetooth OBEX transfers, the PIN access screen, the PHP web remote and the power scripts.
