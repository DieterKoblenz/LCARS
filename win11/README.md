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

The original ran at 1280×1024 (5:4). On a wider monitor (16:9, 16:10, 21:9) every screen is laid out wider, the way
the original panels would have stretched: lists, bars and the browser get longer, pictures keep their shape. On
a 5:4 or 4:3 monitor it looks exactly like the original.

## Screens

| Screen | Notes |
| --- | --- |
| **Overview** | Clock, the agenda for the coming days and the notes, with the access, environment, multimedia and technical menus. The tech panel shows a live traceroute (NET) and disk and memory use (SYS) |
| **Access** | The PIN pad (code 0000) the original asked for before the agenda, notes and groceries |
| **Agenda** | Week view, day view and the item editor, with Pascal/Marlies/birthday colours, repeats and alarms |
| **Notes** | Notes list, editor and on-screen keyboard |
| **Groceries** | Three lists, the most used items for quick adding, and the Add screen |
| **Buienradar** | The radar loop recoloured as in the original, with rain incoming and clear times |
| **NS train times** | Departures from your station, delays, platform changes and cancellations (NS API) |
| **Media player** | Playlist, play/pause/stop/seek, shuffle, subtitles, and video on a second screen (or full screen) |
| **Library** | Browses the music/video library, searches it, plays or enqueues files and playlists |
| **Playlists** | Open, save, rename and delete `.m3u` playlists |
| **Internet** | Web browser (Edge WebView2) with the links, the on-screen keyboard, scrolling and a YouTube video on the second screen |
| **Downloads** | The library browser on the Downloads folder (new; the button was not in use in the original) |
| **Traffic** | Travel time, distance, arrival time and traffic jams for up to four routes, from Home Assistant's Waze Travel Time sensors. A route is a jam when it is well slower than normal (the usual time of the last week, from the sensor's history). Touch a route to see it on the map (new) |
| **Map** | OpenStreetMap around home in the browser (new; the button was not in use in the original) |
| **Bluetooth transfer** | Sends a library file to a phone (OBEX Object Push) |
| **System failure** | Shown when something goes wrong, with restart buttons |
| **Settings** (hidden) | Every Settings.cfg setting by page: weather location, rain radar, NS, traffic, Home Assistant, media, internet, system and colours |

### Hidden buttons

As in the original, the blue bar on the overview between **Overview** and the clock has hidden buttons:

- its **left end** (right next to Overview) closes the program. The original had this button in its debug builds;
- its **right end** (right next to the clock) opens the **settings** screen.

On a keyboard: **Ctrl+Shift+X** closes the program, **Ctrl+Shift+S** opens the settings and **Ctrl+Shift+C** opens them
on the colours (the original's colour dialog).

The settings screen edits everything below with the on-screen keyboard. An empty field means the default. **Save**
writes the changes to `Settings.cfg` (in `%LOCALAPPDATA%\LcarsHome`; the previous one is kept as `Settings.cfg.bak`),
keeping comments and anything else in the file, and the screens use the new values at once: the radar moves its
crosshair and loads again, the train times reload, Home Assistant is coupled again and the colours change. On the
**Rain Radar** page, **Pick On Radar** shows the radar: touch your home and the crosshair goes there.

New compared with the original: agenda alarms now go off. The overview comes up, the agenda button flashes
with the appointment and the alarm sound plays until the screen is touched.

Buienradar's old `loop.gif` address no longer exists, so the current Buienradar animation is used. The crosshair is
put on your home, worked out from the home coordinates (Munstergeleen when nothing is set); set the place name,
latitude and longitude on the settings screen (Weather) or in Settings.cfg (`buienradar.name`, `buienradar.lat`,
`buienradar.lon`). To put the crosshair on another pixel of the 500×512 radar picture, use **Pick On Radar** on the
settings screen, or `buienradar.x` and `buienradar.y`. When rain comes and goes at home is taken from Buienradar's
rain forecast for those coordinates (the next two hours per five minutes); only when that can't be had is the radar
picture under the crosshair checked, as the original did. `buienradar.url`, `buienradar.rainurl` and
`buienradar.frameminutes` can be set too.

Everything the original had is there. The web remote (the PHP site in `../Build/Web`) is now built in: open
`http://<computer>:8666/` on a phone to see what plays and pause, skip or stop it. Windows asks once whether to
allow it through the firewall.

### Settings

Everything can be set on the hidden settings screen, or added to `Settings.cfg` by hand; everything has a default.

```
// NS train times: a free key from https://apiportal.ns.nl (Ns-App product), your station code and walking time
ns.key = "<subscription key>";
ns.station = "STD";
ns.walk = 10;

// Traffic: Waze Travel Time sensors in Home Assistant (needs homeassistant.url and .token), names, and
// how many minutes slower than normal count as a traffic jam
traffic.route1 = "sensor.travel_time_work";
traffic.name1 = "To Work";
traffic.route2 = "sensor.travel_time_home";
traffic.name2 = "Back Home";
traffic.jamminutes = 5;

// Media: where the library, the playlists and the background videos for music are
libraryroot = "D:\Media";
playlistspath = "D:\Media\Playlists";
multiplexroot = "D:\Media\Video";
downloadspath = "C:\Users\you\Downloads";

// Internet: the link buttons (up to ten) and the map
internet.links = "Google=www.google.com; NS=www.ns.nl; Buienradar=www.buienradar.nl";
map.lat = 51.0;
map.lon = 5.87;
map.zoom = 15;

// Web remote port (0 turns it off)
remote.port = 8666;

// Every night at this time: sleep or shutdown (off when not set)
power.time = "01:00";
power.action = "sleep";
```

Data lives in one SQLite file at `%LOCALAPPDATA%\LcarsHome\lcars.db`, so no MySQL server is needed anymore.

## Running

Download the `LcarsHome-win-x64` artifact from the latest **Windows 11 app** GitHub Actions run, unzip it and
start `LcarsHome.exe`. It's self-contained, so .NET doesn't need to be installed.

Options:

- It starts full screen, like the original. `--windowed` starts in a window. **F11** toggles full screen,
  **Esc** leaves it and **Ctrl+Shift+X** closes the program (as in the original).
- `--db <path>` uses a different database file, for example one in a synced folder.

## Home Assistant

Notes, the three shopping lists and the agenda can be coupled to Home Assistant. Changes made on either side
show up on the other within the sync interval (30 seconds); a change here is sent within a couple of seconds.
The local database stays as a cache, so LCARS keeps working when Home Assistant is down.

Make a long-lived access token in Home Assistant (your profile, **Security**, **Long-lived access tokens**) and
add these lines to `Settings.cfg` (next to `LcarsHome.exe` or in `%LOCALAPPDATA%\LcarsHome`). Leave out what
should stay local only.

```
homeassistant.url = "http://homeassistant.local:8123";
homeassistant.token = "<long-lived access token>";
homeassistant.interval = 30;

homeassistant.notes = "todo.lcars_notities";
homeassistant.groceries1 = "todo.boodschappen";
homeassistant.groceries2 = "todo.shopping_list";
homeassistant.groceries3 = "";

// New appointments go to this calendar.
homeassistant.agenda = "calendar.your_calendar";
// Calendars to show, with the colour the original used for each person (pascal, marlies, both).
homeassistant.calendars = "calendar.your_calendar:pascal, calendar.partner:marlies, calendar.verjaardagen:both";
```

How it maps:

- **Notes** are items on a to-do list. The first line is the item, the other lines its description. Checking a
  note off in Home Assistant removes it here.
- **Groceries**: a count above one is written in front of the name (`3x Melk`); `3 x Melk` and `3X Melk` typed
  in Home Assistant work too. Removing an item here (or **Clear**) checks it off there. Items added in Home
  Assistant count towards **Most Used**.
- **Agenda**: events from a month back to 400 days ahead. Weekly, monthly and yearly series become one recurring
  appointment; other series (several weekdays, an end date) show per occurrence. Only the `homeassistant.agenda`
  calendar is changed from LCARS; edits to events of the other calendars are undone at the next sync. LCARS keeps
  its colour, alarm and the first year of yearly items on the last line of the event description
  (`LCARS: alarm=15`), only when they differ from the defaults. Calendars that can't update events (Google)
  are changed by deleting and recreating the event.
- When both sides changed the same item, Home Assistant wins. A sync that would delete more than ten items in
  Home Assistant at once deletes none and writes a line to `Log.txt` instead.

Problems (Home Assistant unreachable, a token that is refused, a list that doesn't exist) go to
`%LOCALAPPDATA%\LcarsHome\Log.txt`.

## Building

```
cd win11
dotnet test tests/LcarsHome.Core.Tests
dotnet run --project src/LcarsHome
```

Needs the .NET 8 SDK. The app itself only runs on Windows; `LcarsHome.Core` (storage, recurrence, alarms) and its
tests run anywhere.

## Layout

- `src/LcarsHome.Core`: SQLite repositories, recurrence, alarms, the radar image processing and the Home Assistant
  client and sync (`HomeAssistant/`, `Sync/`; no UI)
- `src/LcarsHome/Gluon`: the original display controls, palette, sounds and data classes, in WPF
- `src/LcarsHome/Panels`: the screens. `*.xaml` is generated, `*.xaml.cs` is the ported panel code
- `tools/generate_xaml.py`: regenerates the XAML from `../Source` (`python3 win11/tools/generate_xaml.py`)
- `tests/LcarsHome.Core.Tests`: xUnit tests for the core

The CI run also saves a screenshot of every screen in the `screenshots` artifact.
