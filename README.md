# Yard Control Application

A .NET Blazor Server application for controlling model train yard points (turnouts) via either the **LocoNet** protocol over a serial interface or a **Roco/Fleischmann Z21** command station over UDP.
It provides a graphical web UI with interactive signal-based train route setting, as well as two hands-free input devices: a numeric keypad, or an Elgato Stream Deck button panel.

The application supports individual point control, train routes between signals with automatic route derivation from topology, point locking to prevent conflicting movements, signal control, and real-time position feedback from the command station.

## Features

### Operations
- **Main and shunting routes** — Set main train routes or shunting routes between signals. Main routes are highlighted in green; shunting routes in yellow (EBICOS palette, TRVINFRA-00305 §6.2.1). Shunting routes only clear signals that have a dwarf part — a main signal on the route stays at stop — skip destination signal go-aspects, and release locks immediately — matching real railway shunting operations. A route that starts at a shunting dwarf signal (`d`) is always set as a shunting route, even when a main route was requested, since such a signal cannot authorise a train movement.
- **Automatic route derivation** — Just specify the from and to signals; the application finds the shortest path through the topology and determines the required point positions automatically.
- **Routes wait for their points** — A route is set, and its signals show go, only when every point it needs, flank protection included, is reported in the right position. Until then the status area names the points it waits for.
- **Outbound signals follow the line** — A train route to an outbound signal gives that signal go too, unless the detection stretch beyond it is occupied. See [Outbound Signals](#outbound-signals).
- **Train route queueing** — When a route conflicts with an active route, it is automatically queued and executed as soon as the blocking route is cleared. Queued routes are displayed in the UI and can be cancelled before they execute.
- **Clear vs cancel semantics** — Clearing a route (`/`) advances the train number to the detection stretch in front of the destination signal, confirming the train has arrived; cancelling (`ESC`) removes the train numbers instead. Both hold the point locks for the configured safety delay (`LockReleaseDelay`) before releasing them. The distinction between the two commands is what happens to the train number, not to the locks. Locks are released without the delay in two cases only: a shunting route, and a route ended by reporting the train at its final signal (`=[trainnumber]⏎`, `[signal]=⏎`), where the train is known to be standing clear of the points.
- **Signal control** — Signals are set to go/stop automatically when routes are set or cleared, with hardware integration via LocoNet accessory addresses. Five signal types are supported: OutboundMain, InboundMain, MainDwarf, ShuntingDwarf, and Hidden. The buffer stop is declared the same way and closes a dead-end track: a movement can end there but never start there, and it shows no proceed aspect. Fictitious signals (information points) mark places where a route may start or end without a physical signal.
- **Two views, two roles** — A station is worked from a *dispatcher view* and, when a shunting yard master is on duty, a *shunter view*. Both show the whole yard; what differs is what may be touched. While a shunting area is released, its points and the routes inside it are the shunter's alone and the dispatcher is refused them; everything outside stays the dispatcher's. The shunter view is meant for a tablet, so every operation is a tap: throwing a point, setting a route, clearing one, and asking for or handing back an area.
- **Train number labels** — A train number stands on a *detection stretch*, the piece of track a train can be on, and is written centred above it in a monospaced five-digit field. With no hardware reporting where a train is, its position is deduced from the commands given: it is accepted from the previous station onto the run in from the layout edge, moves up the route as the operator confirms arrival, steps out onto the run to the edge when it departs, and leaves the diagram when the next station reports it arrived. EBICOS repeats the number the length of the route the train is running, so every piece of track shows which movement it has been given to.

### Configuration and options
- **Single file configuration** — Define your entire station (topology, points, signals, routes, translations) in a single text file with a human-readable format.
- **Multiple station support** — Configure several stations and switch between them at runtime from the UI.
- **Live configuration reload** — Edit data files while the application is running; changes are detected and applied automatically.
- **Localisation** — UI and track labels available in English, Swedish, Danish, Norwegian, and German.
- **Choice of input device** — Work a station from a numeric keypad or from a 32-key Elgato Stream Deck, switched on with `InputDevice` in `appsettings.json`. See [Stream Deck panel](#stream-deck-panel).
- **Choice of command station** — Drive accessories over LocoNet (serial) or via a Roco/Fleischmann Z21 over UDP. Point and signal feedback work identically on both.

![Munkeröd yard](Specifications/Munkeröd.png)

## Installation

### Download a release

Download the archive for your platform from the [GitHub Releases](https://github.com/tellurianinteractive/Tellurian.Trains.YardControl.Application/releases) page:

| Platform | Archive |
|----------|---------|
| Windows x64 | `YardControlApplication-vX.X.X-win-x64.zip` |
| Windows ARM64 | `YardControlApplication-vX.X.X-win-arm64.zip` |
| Linux x64 | `YardControlApplication-vX.X.X-linux-x64.tar.gz` |
| Linux ARM 32-bit | `YardControlApplication-vX.X.X-linux-arm.tar.gz` |
| Linux ARM 64-bit | `YardControlApplication-vX.X.X-linux-arm64.tar.gz` |

The releases are self-contained — no .NET runtime installation is required. On a Raspberry Pi, the 32-bit version (`linux-arm`) needs Raspberry Pi OS 12 (Bookworm) or later; the 64-bit version (`linux-arm64`) also runs on Raspberry Pi OS 11. Each archive also holds `Tellurian.Trains.YardController.Keys` (`.exe` on Windows), a small command-line tool for testing a Stream Deck — see [Key diagnostic tool](#key-diagnostic-tool).

### Install and run

**Windows:**

1. Extract the zip archive to a folder of your choice (e.g., `C:\YardControl`).
2. Connect your command station (LocoNet interface via USB, or Z21 via Ethernet).
3. Edit `appsettings.json` to configure your stations and command station — see the [Command station](#command-station) section for details. A minimal LocoNet-over-serial configuration:
   ```json
   {
     "Stations": [
       { "Name": "Munkeröd", "DataFolder": "Data\\Munkeröd.txt" }
     ],
     "CommandStation": {
       "Type": "Serial",
       "SerialPort": { "PortName": "COM5", "BaudRate": 57600 }
     }
   }
   ```
4. Run `YardController.Web.exe`.
5. Open `http://localhost:5180` in a browser, or one of the network addresses the application logs at startup — see [Network access](#network-access).

**Linux:**

1. Extract the archive:
   ```bash
   tar -xzf YardControlApplication-vX.X.X-linux-x64.tar.gz -C /opt/yardcontrol
   ```
2. Make the executable runnable:
   ```bash
   chmod +x /opt/yardcontrol/YardController.Web
   ```
3. Connect your command station (LocoNet interface via USB, or Z21 via Ethernet).
4. Edit `appsettings.json` to configure your stations and command station — see the [Command station](#command-station) section for details. A minimal LocoNet-over-serial configuration:
   ```json
   {
     "Stations": [
       { "Name": "Munkeröd", "DataFolder": "Data/Munkeröd.txt" }
     ],
     "CommandStation": {
       "Type": "Serial",
       "SerialPort": { "PortName": "/dev/ttyUSB0", "BaudRate": 57600 }
     }
   }
   ```
   The serial port is typically `/dev/ttyUSB0` for USB-to-serial adapters or `/dev/ttyACM0` for devices with built-in USB. Run `ls /dev/tty*` to find the correct device name.
5. Run the application:
   ```bash
   /opt/yardcontrol/YardController.Web
   ```
6. Open `http://localhost:5180` in a browser, or one of the network addresses the application logs at startup — see [Network access](#network-access).

### Network access

The application listens on **port 5180 on every network interface**, so the yard can be worked from a
second computer or from a tablet on the same local network — one operator at the dispatcher's view,
another at the shunter's. Open `http://<the computer's address>:5180`; the addresses the application
answers on are written to the log when it starts:

```
info: YardController.Web[0]
      Open the yard control in a browser at http://localhost:5180, http://192.168.1.2:5180
```

Only plain HTTP is served. A certificate for HTTPS would have to be valid for whatever address the
operator types, which on a layout network is an address handed out by the router's DHCP, so the
browser would warn about it on every device. The application is meant for a closed layout network,
never for the open internet.

The port and the interfaces are set in `appsettings.json`:

```json
{
  "Kestrel": {
    "Endpoints": {
      "Http": { "Url": "http://0.0.0.0:5180" }
    }
  }
}
```

`0.0.0.0` means *every network interface*. Replace it with `localhost` to keep the application to the
computer it runs on.

The first start on **Windows** raises a Windows Defender Firewall prompt — allow the application on
*private networks*. If the prompt was dismissed, the rule can be added from an elevated PowerShell:

```powershell
New-NetFirewallRule -DisplayName "Yard Control" -Direction Inbound -Protocol TCP -LocalPort 5180 -Profile Private -Action Allow
```

On **Linux**, open the port in the firewall, for example `sudo ufw allow 5180/tcp`.

### Station data files

Copy your station `.txt` files into the `Data` folder next to the executable and reference them in `appsettings.json`. See the [Configuration](#configuration) section for the file format. The application watches the data files for changes, so you can edit them while the application is running.

## Usage

### Web Interface

The browser-based GUI displays the full yard topology as an interactive SVG diagram:

- **Signals** follow the EBICOS symbol set: a chevron is a dwarf signal, a pierced triangle is a main signal, and a main dwarf signal draws both with the dwarf part on the approach side. The symbol sits on the track line, breaks it, and points in the direction of travel.
- **Signal colour is state, not type** — grey at stop (the normal state), green for proceed, red for the destination signal of an active route (green for an outbound signal with a free line beyond it), magenta while a route is releasing. On a main dwarf signal a shunting route shows a green dwarf part against a grey main part, at the origin signal and at every signal the route passes through.
- **Signal numbers** are yellow, placed above the symbol for a signal facing right and below it for one facing left.
- **Points** display their current position with colour coding (straight/diverging/unknown); point numbers are magenta, placed beside the straight track, opposite the side the diverging track leaves to.
- **Active main routes** are highlighted in green along the track path; **shunting routes** in yellow; inactive track is grey; routes being cancelled are shown in magenta (locks still held).
- **Train numbers** appear as bare monospaced text centred above the detection stretch they stand on, padded with leading zeroes to five digits, and repeated along every stretch of the route the train is running. Each copy wears the colour of the stretch beneath it: red where the train actually stands (that stretch is occupied), otherwise the colour of the route.
- **Labels** identify tracks, signals, and points.

#### Working the diagram by hand

Everything can be done by pointing, so a tablet needs no keyboard:

- **Set a route** — tap a signal to select the *from* signal; a blinking green flag appears beneath it, marking the stored start point. Tap a second signal for the *to* signal. The route is set, the points are moved and locked, and the from signal turns green.
- **Clear a route** — tap the signal the route starts from. The status line asks for confirmation; tap the same signal again to clear it. The question lapses after a few seconds, so a stray tap cannot arm it.
- **Throw a point** — tap its label. The label carries a hit area wider than the text so a finger finds it, and each tap throws the point to the other position. While the position is unknown, the first tap sends it straight and the next one diverging.
- **Give an end signal go** — tap the destination signal of an active route that no other signal follows, and it toggles between stop and go. Those are the signals a movement can only end at, so a tap there cannot mean anything else. Whether a signal is followed is read from the route table: a signal that never starts a route and never lies inside one has nothing beyond it.

At the desk, the keyboard shortcuts remain: CTRL+click on a green signal cancels its route, and Shift+click toggles any signal between stop and go.

#### Dispatcher view

The dispatcher view is at `/` (default station) or `/{station}`, and works the whole yard. Above the diagram is an **All Signals Stop** emergency button that immediately sets all green signals to red. It is the only view that takes keyboard input.

The footer provides:
- **Show Grid** checkbox to toggle coordinate grid overlay (useful for editing topology files).
- **Show point numbers** checkbox to show or hide the point numbers. While they are hidden, points cannot be thrown by tapping the diagram.
- **Shunter view** button to switch roles — handy for testing, or for letting the yard master run the whole station while the dispatcher steps away.
- **Query Point States** button to request current positions from hardware (or simulate random positions in development mode).
- **Reset All Points** button to set all unlocked points to straight position (locked points are skipped).
- **Language selector** to switch the UI language.

When a shunter asks for an area, its name appears in blinking blue below the diagram until the dispatcher answers with `A[area]+`.

#### Shunter view

The shunter view is at `/{station}/shunter`, and shows everything that happens in the yard while permitting only what belongs to the released shunting areas. It takes no keyboard input at all.

Along the top is one chip per shunting area, with a button to **ask for** an area, to **withdraw** the request while it is still unanswered, or to **hand back** an area that has been released. Only the dispatcher can release an area; the shunter can always hand one back.

Inside a released area the shunter may throw the area's points and set routes that stay within the released areas — a route may cross from one released area into another. Such a route is always set as a shunting route, whatever its signals would otherwise allow. Everything else is visible but refused, with the reason in the status line.

### Numeric Keypad

A numeric keypad is required for full operation — it enables hands-free control of all yard functions. Either a wired USB keypad or a wireless keypad works; a wireless keypad is notably easier to move around with during operations.

#### Point Commands

| Command | Description |
|---------|-------------|
| `[number]+` | Set point to straight (e.g., `1+`) |
| `[number]-` | Set point to diverging (e.g., `1-`) |

A point number can represent a single point or multiple coupled points (e.g., opposing crossover points) that move together.

#### Signal Commands

| Command | Description |
|---------|-------------|
| `S[signal]+` | Give the signal go (e.g., `S22+`) |
| `S[signal]-` | Put the signal to stop (e.g., `S22-`) |

This is the keypad's form of what shift-clicking a signal on the diagram does, and it asks the same
of the interlocking: nothing. The signal is set as told, so a signal no route covers can be worked
too. A buffer stop is refused go — §6.2.9 gives it no proceed colour. Signals are the dispatcher's
alone.

#### Train Route Commands

| Command | Description |
|---------|-------------|
| `[from][to]⏎` | Set main train route (e.g., `2131⏎` sets path from signal 21 to 31). A route starting at a shunting dwarf signal is always set as a shunting route |
| `[from][to]*` | Set shunting route |
| `[from].[to]⏎` | When signal numbers have different digit counts, use `.` as divider (e.g., `121.33⏎`) |
| `[from].[via].[to]⏎` | Multi-signal route (e.g., `21.31.35⏎`) |
| `[signal]/` | Clear the route that ends at a signal (e.g., `31/`) or, where none ends there, the one that starts at it (e.g., `21/`) |
| `[signal]ESC` | Cancel the route, named by either end in the same way |
| `//` | Clear all train routes and release all locks. Train numbers remain visible until you advance them with the train-number commands below |
| `ESC ESC` | Cancel all train routes, release all locks, and remove all train numbers |
| `**` | Set all signals to stop |
| `==` | Set all unlocked points to straight |

**Note:** Clearing up to a signal can be used to manually confirm that a train has reached its destination signal, releasing the locks on points used in the route. This is useful when occupancy detection is not available.

#### Train Number Commands

Train numbers stay where the train physically is, standing on the detection stretch that leads up
to a signal rather than at the signal itself. When a route is set with `=[trainnumber]`, the number
appears on the stretch in front of the **origin** (from) signal — for a train accepted from the
previous station, the run in from the layout edge. As the train moves through the yard, advance the
number with one of the arrival commands.

| Command | Description |
|---------|-------------|
| `[from][to]=[trainnumber]⏎` | Set route and put the train number on the stretch in front of the origin signal (e.g., `2131=1234⏎`) |
| `[from].[to]=[trainnumber]⏎` | Same with `.` divider (e.g., `121.33=1234⏎`) |
| `[signal]=[trainnumber]⏎` | Put a train number that is not running a route on the stretch in front of a signal (e.g., `21=1234⏎`) |
| `[signal]/` | Clear the route that ends (or else starts) at that signal **and** move the train number up to the stretch in front of the route's final signal — confirms arrival |
| `[signal]=⏎` | Move the train number up to the stretch in front of that signal. The signal must lie on the route the train is running and ahead of where it stands. An intermediate signal leaves the route standing; the route's own final signal confirms arrival and clears it |
| `=[trainnumber]⏎` | Advance that train number one step: to the end of the route it is running, then out onto the run between the last signal and the layout edge (departed), and finally off the diagram (the next station reports it arrived) |

A route is set for one movement, so reporting the train at the end of it clears the route — with
`[signal]/`, with `[signal]=⏎` up to the route's own final signal, or with `=[trainnumber]⏎`. The
same happens when the train is reported departed: the outbound route it left on is cleared, and the
number stands on the run between the last signal and the layout edge, which is drawn occupied.

Where the track branches, several stretches lead up to the same signal. The route the train is
running decides which one it stands on; without a route the shortest approach stretch is taken —
the track alongside the signal rather than a run across the whole throat.

Cancelling a route with `ESC` removes the train number.

The `⏎` symbol throughout these tables is the **Enter** key on the numpad.

#### Turntable Commands

| Command | Description |
|---------|-------------|
| `+[track number]⏎` | Move turntable to the specified track position |

#### Shunting Area Commands

A shunting area is a named group of points that can be handed over to a shunter as a unit. While an
area is released, its points are drawn in EBICOS blue to show that the shunter — not the interlocking
— decides where they stand. The area's flank protection points are set and held locked for as long as
the area is released, so nothing can run into it; they stay grey, because they are not the shunter's
to move.

| Command | Description |
|---------|-------------|
| `A[area]+` | Release the area to a shunter (e.g., `A2+`) |
| `A[area]-` | Take the area back under the interlocking's control |

A release is refused while any of the area's points is locked by an active train route. Taking an
area back clears any route still standing inside it, so it returns to the interlocking in a known
state. Areas are declared in the station file's `[ShuntingAreas]` section.

While an area is released, its points belong to the shunter: the dispatcher is refused both a direct
point command and any route that would use one of them, and so is a point coupled to one of them by a
slave cascade, since it cannot move independently. `A[area]+` is the dispatcher's command alone —
a shunter can only ask for an area, and hand it back with `A[area]-`.

#### Track Detection Commands

A detector only notices rolling stock that draws current, so wagons left behind when the locomotive
drives away can make an occupied track look free. A stretch can therefore be held occupied until
someone has looked and frees it.

| Command | Description |
|---------|-------------|
| `T[number]+` | Hold the detection stretch occupied by hand (e.g., `T3+`) |
| `T[number]-` | Free a held stretch (e.g., `T3-`) |
| `T-` | Free every held stretch of the station |

A stretch marked with `!` in the station file is held automatically when its detector reports it
free. `T[number]+` holds any stretch that has a detector address, marked or not. A held stretch is
drawn red with a magenta dot, and clicking it also frees it. Freeing a stretch only ends the hold: it
stays red while its detector still reports it occupied. A new occupied report also ends the hold; when
the stretch is then reported free, one marked with `!` is held again and any other goes free. Holds are lost when the application is
restarted. These commands are the dispatcher's alone.

#### Other

| Command | Description |
|---------|-------------|
| `⌫` | Clear current input buffer |
| `+-` | Reload configuration |

## Stream Deck panel

An Elgato Stream Deck can be used instead of the numeric keypad. The left half is a command pad (set
point, set route, assign train and so on), the right half is a numeric keypad. A command is entered
**command first** — press the command, then its numbers, then `⏎` — so the intent shows on the diagram
from the first press. The commands end up in exactly the same pipeline as the keypad's, so locking,
validation and queueing behave identically.

### Supported devices

The panel needs a Stream Deck with **32 keys in an 8 × 4 grid**. These models are recognised:

| Model | USB product ID | Supported |
|-------|----------------|-----------|
| Stream Deck XL | `0x006C` | Yes |
| Stream Deck XL (second generation) | `0x008F` | Yes |
| Stream Deck Module, 32 keys | `0x00BA` | Yes |
| Any other Stream Deck (Original, MK.2, Mini, Neo, Plus, Pedal …) | — | No — different key count and protocol |

A complete Stream Deck XL works out of the box. The Module is a bare board meant to be built into a
panel, so it is the one that may be mounted upside down — see [Orientation](#orientation).

### Setting it up

1. Plug the Stream Deck into the computer running the application.
2. **Close the Elgato Stream Deck application**, and anything else that talks to the device. It takes
   exclusive control of the keys and the application will not find the panel while it runs.
3. Select the panel for the station in `appsettings.json`:
   ```json
   {
     "Stations": [
       { "Name": "Munkeröd", "DataFolder": "Data\\Munkeröd.txt", "InputDevice": "StreamDeck" }
     ]
   }
   ```
   `InputDevice` is `NumericKeypad` (the default when left out) or `StreamDeck`. One panel serves the whole application: it is created when any station says `StreamDeck`, and it follows the station shown in the browser. The keypad keeps working alongside it.
4. Start the application. The panel lights up with the command keys.

The application never fails to start because of the panel: with no device attached it logs a warning
and carries on, and it polls for the device, so a panel plugged in later is picked up without a
restart. On **Linux** the device must be readable by the user running the application, which normally
means a udev rule for Elgato's vendor ID `0fd9`.

### Panel settings

The `Panel` section of `appsettings.json` describes the device:

```json
"Panel": {
  "Rotate180": false,
  "InvertKeys": false,
  "Brightness": 80,
  "ReconnectSeconds": 5
}
```

| Setting | Default | Meaning |
|---------|---------|---------|
| `Rotate180` | `false` | Turn every key picture a half turn |
| `InvertKeys` | `false` | Count the keys from the opposite corner |
| `Brightness` | `80` | Backlight, 0 to 100 |
| `ReconnectSeconds` | `5` | How often to look for a device that is not there yet |

Key labels are in the language set by `"Language"` in `appsettings.json`, and follow the language chosen
in the browser, so what is on the screen and what is under the fingers agree.

#### Orientation

The defaults suit a Stream Deck standing the right way up: the key at your top left is key 0, the
command pad is on your left, and the labels read upright. A panel built **upside down** — typically a
bare Module — sets both `Rotate180` and `InvertKeys` to `true`.

If only one thing is wrong, change only that setting: `Rotate180` turns the pictures, `InvertKeys`
renumbers the keys. Pictures upside down but each key doing what it shows means `Rotate180`; the
pictures right but the wrong command being sent means `InvertKeys`. The [Key diagnostic
tool](#key-diagnostic-tool) shows which, without starting the application.

### Choosing the keys

The arrangement of the command pad is set per station, in an optional `[Buttons]` section of the
station file: a set header, then rows of icon names, `-` for a blank key. Without the section a built-in
arrangement is used. The file is watched, so changes show on the panel without a restart. The
command pad holds two sets of sixteen keys — a main set for what is used while trains run, and an
alternate set switched to with the key at the bottom right of the pad, which returns to the main set by
itself after one command. The full design is in `Specifications/InputDevices.md`.

A dark key is one that cannot be pressed at that moment — once a command is chosen, the others go out.

## Key diagnostic tool

`Tellurian.Trains.YardController.Keys` is a command-line program in the same folder as
`YardController.Web`. It is for checking a Stream Deck before — or without — running the application.
It is part of every release archive, for Windows and Linux alike. Open a command prompt (Windows) or a
terminal (Linux) in that folder:

```
Tellurian.Trains.YardController.Keys.exe --panel      (Windows)
./Tellurian.Trains.YardController.Keys --panel        (Linux; run chmod +x on it first if needed)
```

The examples below show the Windows name; on Linux leave out `.exe` and start it with `./`.

It looks for the device and prints every key press with its row and column. **Stop the Yard Control
application and close the Elgato Stream Deck application first**: only one program should hold the
panel, and both would otherwise see every press.

| Command | What it does |
|---------|--------------|
| `--panel` | Open the Stream Deck, paint the default key layout and report every press |
| `--panel --numbers` | Paint each key with its own number, to read the numbering off the device. The key at your top left should show 0 |
| `--panel --rotate --invert` | The same for a panel mounted upside down |
| `--panel --lang sv` | Paint the labels in another language |
| `--panel --brightness 50` | Change the backlight, 0 to 100 |
| `--panel --seconds 30` | Stop by itself after 30 seconds and print what was seen |
| `--fonts` | Say which font this machine letters the keys in |
| `--out <folder> [--lang sv] [--png]` | Draw the key pictures to files instead of a device |
| `--help` | List every option |

To check the orientation: run `--panel --numbers`. If the 0 is at the top left and reads upright, the
defaults in `appsettings.json` are right. If the pictures are upside down add `--rotate`; if the numbers
count from the wrong corner add `--invert`; then put what works into the `Panel` section.

The labels are drawn in a system font. On Linux, `fontconfig` and a font package such as
`fonts-dejavu-core` must be installed, or the labels come out blank.

## Configuration

Configuration files are located in `YardController.Web/Data/` (paths can be changed in `appsettings.json`). Files are watched for changes and automatically reloaded.

Multiple stations can be configured in `appsettings.json`:

```json
{
  "Stations": [
    { "Name": "Munkeröd", "DataFolder": "Data\\Munkeröd.txt" },
    { "Name": "Steinsnes", "DataFolder": "Data\\Steinsnes.txt" }
  ]
}
```

Each station is configured as a single text file with named sections. This keeps all station data together and enables automatic route derivation.

```
Munkeröd

[Settings]
LockOffset:1000
LockReleaseDelay:30

[Tracks]
1.1-1.2-1.3-1.4                         ' track segments (left-to-right)

[Points]
2.3(1a>)-2.4  @840a,843b                ' forward point with LocoNet address
2.5(<2)-2.6  @842                        ' backward point
3.7(4>)-4.8  @801;901                    ' motor on 801, position reported on 901
4.7(8a>)-7.10(<8b)  @-809a,812b   &+:10+   ' single-slip half: setting 8 to + also forces 10 to +
7.10(10a>)-9.12(<10b)  @-813a,822b   &-:8- ' the other half: setting 10 to - also forces 8 to -

[Signals]
1.1:21>:u  @900                          ' outbound main signal driving right
1.4:<31:i  @901;951                      ' inbound main signal with feedback address
2.1:<47s                                 ' buffer stop at the end of a dead-end track
3.4:>61f                                 ' fictitious signal (information point) for train and shunting routes
3.6:<63g                                 ' fictitious signal for shunting routes only

[Routes]
21-31                                    ' auto-derived from topology
21-31:x25+                               ' auto-derived + explicit flank protection
21-35:21.31.35                           ' composite route via intermediate signal

[Labels]
1.1[Goods track]1.4

[Platforms]
1.1,1.4:o                                ' platform over the track between the two coordinates
3.1,2.2,2.6:u                            ' platform under the track, following it round a bend at 2.2

[Gaps]
2.3|2.4                                  ' occupancy gap on a link

[OccupancySections]
1:2.0,2.2  @901                          ' track detection stretch with feedback address
2:2.2,2.4                                ' stretch not wired to a detector

[Translations]
en;sv;da;nb;de
Track;Spår;Spor;Spor;Gleis
Goods track;Godsspår;Godsspor;Godsspor;Güterspur

[Turntable]
Tracks:1-17
Offset:196
```

Comments start with a single quote (`'`). Section names are case-insensitive.

**Route auto-derivation:** When a route line contains only signal numbers (e.g., `21-31` without a colon), the application uses the topology graph to find the shortest path between the signals and automatically determines which points need to be set to straight or diverging. You can also specify only flank protection points (prefixed with `x`) and let the on-route points be auto-derived.

**Short and long routes:** A short route runs from one signal to the next one facing the same way and names its points. A long route (`21-35:21.31.35`) is a chain of short ones and names only the signals, so a correction to a short route reaches every long route it is part of. When a station file has no `[Routes]` section at all, the application deduces the short routes and writes them to the file. Signals facing the other way are passed, a buffer stop can end a route but not start one, and track in parentheses gets no routes. Where there are several ways between two signals, the route takes the shortest one that the coupled points allow. Flank protection (`x`) is not deduced, so add it where it is needed. A file that already has the section, even an empty one, is left alone.

**Point feedback addresses:** A point normally reports its position on the same address as its motor. Where a separate address reports it, write that address after the motor address with a semicolon: `@801;901`. The two are paired one by one, so each half of a paired point, and each address in a group, can have its own: `@840a;940,843b;-943` or `@(830a;930,-836b)+(830a;930,-836b,835)-`. See [Position Feedback](#position-feedback) for what it changes. For a decoder that reports each end position on an address of its own, such as Möllehem's, write both with their signs, `@14;1000+1001-` or `@14;1000-1001+`, or only the first: `@14;1000` means `@14;1000+1001-`.

**Slave clauses (point coupling):** Single-slip switches (and similar arrangements where two configured points are mechanically coupled) can declare that setting one position automatically sets another point. Append one or more whitespace-separated `&<masterPos>:<slave><slavePos>[,<slave><slavePos>...]` clauses after the address spec. For example, `&-:8-` on point `10` means *"when 10 is set to diverging, also set 8 to diverging"*. The cascade applies both to direct keypad commands and to routes that include the master point. If a route or a keypad command would force a single point to two different positions (its own master plus a contradictory slave), it is rejected at load or input time.

**Signal types:** `u`=OutboundMain, `i`=InboundMain, `h`=MainDwarf, `d`=ShuntingDwarf, `x`=Hidden, `s`=BufferStop, `f`=Fictitious, `g`=FictitiousShunting. The colon before the type marker may be left out, so `2.1:<47s` and `2.1:<47:s` are the same signal.

**Track detection stretches:** A stretch that is an isolated piece of track the hardware can report as occupied. It is declared as `number:from,to  @address`, where the two coordinates are its ends and the address is the detector's feedback address. A stretch has no direction — it detects a movement coming from either end — and the address may be left out while it is not wired to anything. When a station file has no `[OccupancySections]` section at all, the application deduces a first set from the topology and writes it back to the file, so the stretches only need their addresses filled in. The ends it uses are the signal coordinates and the coordinates where track leaves the layout; two signals standing back to back on one coordinate count as one end. Which way a signal faces makes no difference. Two ends get a stretch only if a train can run between them without passing another end and without reversing, and only over controlled track: track in parentheses in `[Tracks]` has no detection. Stretches overlap where the track branches, because a train on a throat is on every stretch that runs over it. A file that already declares the section — even an empty one — is left alone.

**Stretch numbers and addresses:**

- The number is the stretch's only identity: a whole number from 1 upwards, without letters or names, unique within the station. Gaps are allowed and the order does not matter. A number used twice gives a warning in the log and must be corrected, since the two stretches are then mixed up.
- The number is what `T[number]+` and `T[number]-` refer to. A `!` after it (`3!:3.0,3.2  @903`) marks a stretch that stays occupied until it is freed by hand; the mark is not part of the number, and it needs an address.
- A detector normally reports high when the stretch is occupied. For one that reports low, write a minus sign before the address: `@-1150`.
- A stretch can have several detectors, separated by commas: `@-1605,-1625`. It is occupied while at least one of them reports it.
- The address is the detector's number, 1 to 65535. For a Z21 CAN detector it is *module address × 8 + port*. See [Addresses that may not clash](#addresses-that-may-not-clash).
- Stretches may share an address, and are then reported occupied together. The log warns about it, but over points and crossings it is intended.
- Keep the stretches that end at signals even when they have no address. Train numbers need them: a train number is given for a signal, and is kept on the stretch leading up to that signal, with or without a detector.

**Stretches over a plain crossing:** Where the crossing is one isolated piece of rail, declare a stretch along each way through it and give both the same address. While one way is laid, an occupied crossing is shown red along that way. While neither is, it is shown red on both, so a vehicle left standing on it stays visible. If the ways have separate detectors with an address each, a vehicle on one way is not shown while the other way is laid. Stretches that would turn from one way to the other are not deduced; a file written by an earlier version may still list some, and they can be deleted.

**Buffer stops:** A buffer stop is declared like a signal but stands for the physical end of a dead-end track, so it can only be placed at a track end that is not at the edge of the layout, where the track leaves the station instead of ending. Its direction must be the direction of the track leading up to it, since the symbol is drawn facing that way, and it turns with that track so it stays square to the rails on a diagonal as well as on the level. It can only be the *destination* of a movement, never its start, and a route ending at one is always a shunting route.

**Fictitious signals (information points):** A signal of type `f` or `g` is a place a route can start or end at where no signal physically stands (*informationspunkt*). Unlike a hidden signal (`x`) it is drawn, as a diamond with a diamond-shaped hole centred on its coordinate, so it can be clicked to select a route start or end. It is coloured like other signals: green for the start of a train route, yellow for the start of a shunting route, red for the end of a route, magenta while releasing and grey at rest. An `f` takes part in train routes and shunting routes alike, as start or end. A `g` is for shunting routes only, so a route starting or ending at it is always a shunting route. Neither can be given go by hand, since there is no signal to give go.

## Changing a station from the web page

Instead of editing the text file, you can change much of a station in the web page. Set `"AllowDesign": true` in `appsettings.json` and restart. The dispatcher view then has a **Design** button.

- Click a signal, point, track, label or platform to see its properties and change them: addresses, type, direction, number, coupled points and so on. Right-click, or long-press on a tablet, for more.
- Nothing happens to the yard until you press **Apply**. It is refused while a route is set or queued, or a shunting area is released.
- Only the lines you change are touched. Comments and everything else in the file stay as they are, and the ten latest versions are kept in a `Backup` folder beside the station files.
- Problems in the station are listed at the bottom. Click one to see where it is.

To draw, choose a tool at the top:

- **Track**: click where it begins, at each bend, and at each place where it joins other track. Click the last place again to finish. Between the places you click, a slanting track passes over other track as on a bridge.
- **Point**: click where three tracks meet. Direction and diverging track are suggested, and a crossover gets both its points at once.
- **Signal**: click a place on a track. At the end of a track you get a buffer stop.
- **Text**: click where it begins and where it ends.
- **Route**: click the signal where a long route begins and then the one where it ends. It is made up of the short routes between them, as few as possible. To have it run another way, click a signal on that way first. Click the last signal again to finish.
- **Move**: click a place and then where it is to go. Everything there goes with it. To move only a signal or a text, right-click it.

Right-click the empty grid to insert or delete a row or column. You are told first if that affects any routes. Track leaves the station only at column 0 and at the last column, which is marked with a dashed line.

With the **Route** tool chosen, **Add missing short routes** lists the routes between adjacent signals that the station does not have yet, for you to choose from. Click a signal with the **Select** tool to see the routes from it, and one of those to see its track and to change its points, add flank protection or delete it.

Platforms, crossings, slips, detection stretches and shunting areas are still written in the text file. Anyone on your network can use the design page, so switch `AllowDesign` off during a meeting.

## Translations

The application UI is currently localised in English, Swedish, Danish, Norwegian, and German.

Track labels in the yard diagram (e.g., "Goods track", "Headshunt") can be translated per language. Translations are defined in the `[Translations]` section of the station file.

## Signals

When a train route is set, the from signal and any intermediate signals are set to go (green). A route derived from the topology (`21-31`, or `21-31:x25+`) finds the signals it passes by itself; for a route with its points spelled out, name them in a composite route (`21-35:21.31.35`). When a route is cleared, those signals are set back to stop (red), unless they are still needed by another active route.

The `//` command (cancel all routes) also sets all route signals to stop before releasing locks. The `**` command sets all signals to stop regardless of route state. A single signal is worked with `S[signal]+` (go) and `S[signal]-` (stop), which is the keypad's form of shift-clicking a signal on the diagram.

Detailed signal aspects are typically implemented in the yard's internal control system and are not part of this application.

## Occupation Feedback

Track detection stretches declared in the station file's `[OccupancySections]` section are drawn red when the hardware reports them occupied. Red is TRVINFRA-00305 §6.2.1 priority 2, above every route colour, so where a train stands the diagram says so before it says what the track was set for. Occupancy arrives as detector notifications — LocoNet `OPC_INPUT_REP` over serial, or the Z21's LocoNet and CAN detector broadcasts — and the feedback address is mapped back to the stretches declared on it. Over LocoNet the address is the sensor number the detector is set up with, 1–4096. Several stretches may share one address: where the track branches they are the ways through a single piece of isolated rail, and it is the points that tell them apart.

Because stretches overlap at the points, a detector there cannot say which way through them the movement went, and showing every overlapping stretch would light the whole throat. The points can say, though: a point standing straight is turned away from its diverging arm, and that is what tells one stretch through a throat from the others sharing its rails. So an occupied stretch is drawn where its points still connect it — whole where they are set for it end to end, and otherwise only the part a movement could still have reached, the arm they are turned away from and whatever it cuts off dropping out. This holds whether or not a route is set over the track, and needs nothing switched on to work. A point whose position is not known is turned away from nothing, because not knowing where a point stands must never hide a train.

In development there is no detector to report anything, so clicking a stretch in the diagram reports it occupied or free instead. Since stretches overlap, the click reports the shortest stretch covering the track under the pointer that the points still connect end to end — the same stretch the diagram then draws.

A stretch holding a train number is also drawn red, whether or not a detector reports it. The application moves train numbers by the commands given and the routes set, not by the detectors.

Occupancy is shown only. It does not stop a point from being thrown or a route from being set over an occupied stretch.

Automatically resetting a train route when the train reaches the final signal is still to come.

## Command station

The application talks to either a LocoNet command station over a serial interface or a Roco/Fleischmann Z21 (or Z21-compatible, e.g. TAMS mc², YaMoRC YD7010/YD7001) over UDP. Switching is done by the `CommandStation:Type` setting in `appsettings.json`:

```json
"CommandStation": {
  "Type": "Serial",
  "SerialPort": { "PortName": "COM5", "BaudRate": 57600 },
  "Z21": { "Address": "192.168.0.111", "CommandPort": 21105, "FeedbackPort": 21106 }
}
```

| `Type` | Transport | Settings used |
|---|---|---|
| `Serial` | LocoNet over a USB/serial interface (LocoBuffer-USB, PR3, PR4, etc.) | `SerialPort` |
| `LocoBufferUsb` | LocoNet over a LocoBuffer-USB, reached directly over USB without a serial port (macOS) | `LocoBufferUsb` |
| `Z21` | Z21 LAN UDP protocol | `Z21` |

Only the settings block matching the selected `Type` is used; the other is ignored but kept as a template.

### LocoBuffer-USB on macOS

The LocoBuffer-USB has a USB product ID of its own (`0403:C7D0`) that the FTDI driver in macOS does not list, so it gets no `/dev/cu.*` port and `Serial` cannot be used. `LocoBufferUsb` talks to it through FTDI's D2XX library instead. On Windows, use `Serial`.

1. Download the macOS **D2XX** package from [FTDI](https://ftdichip.com/drivers/d2xx-drivers/) and open it.
2. Copy `release/build/libftd2xx.dylib` to `~/.local/lib/` (or `/usr/local/lib/`).
3. macOS refuses to load a downloaded library. Allow it with `xattr -d com.apple.quarantine ~/.local/lib/libftd2xx.dylib`.
4. Configure the command station:
   ```json
   "CommandStation": {
     "Type": "LocoBufferUsb",
     "LocoBufferUsb": { "SerialNumber": "", "BaudRate": 57600 }
   }
   ```

Leave `SerialNumber` empty unless several are connected; it is shown in *System Information* under *USB*. Only one program at a time can use the LocoBuffer. If it is unplugged, plug it in again and restart the application.

### Z21 notes

When running against a Z21, the application sends accessory commands as native XpressNet (`LAN_X_SET_TURNOUT`) and subscribes to `RunningAndSwitching` broadcasts to receive turnout state changes, plus `OccupiedStretch` for the detector broadcasts the track detection stretches are read from. This makes the yard app fully interoperable with the Z21 App, WLANMaus, and other XpressNet clients — point changes from any client are visible in all others. The Z21 bridges XpressNet accessory commands to its internal LocoNet bus, so LocoNet-connected accessory decoders still receive commands.

UDP port 21106 (or whichever port is configured as `FeedbackPort`) must be allowed through Windows Firewall for feedback to work.

If you run multiple yards from separate Z21 units, each instance of the application subscribes independently to its own Z21.

## Accessory and feedback communication

### Addresses That May Not Clash

There are two separate kinds of address, and the same number may be used once in each:

| Kind | LocoNet messages | Used by |
|------|------------------|---------|
| Switch (accessory) | `OPC_SW_REQ`, `OPC_SW_REP` | Point motors, point feedback, point locks (*address + offset*), signals and their feedback, train routes, turntable tracks (*track + offset*) |
| Detector (sensor) | `OPC_INPUT_REP` | Track detection stretches |

So point 905 and detector 905 do not clash, but a point feedback address 905 and a signal on 905 do. Addresses of the same kind must differ between everything that uses them, in all stations on the same LocoNet or Z21. The exceptions are deliberate sharing: points that are to move together, and stretches reported by the same detector.

Some modules can be set to send their inputs as switch messages. Set track detectors to send sensor messages: a detector sending switch messages uses a switch address, and is not read as occupancy.

### Setting Points

Point commands are sent as protocol-agnostic accessory commands through the Tellurian communications adapter layer. Each point number maps to one or more hardware accessory addresses configured in the station file. A negative address inverts the direction: `Closed` becomes `Thrown` and vice versa.

When a train route is set, the application sends commands for all points in the route in sequence.

### Point Locking

When `LockOffset` is configured, hardware point locking is supported. Setting a train route:

1. Sends turnout commands to move points to the correct positions.
2. Sends lock commands (`Closed`) to each point's lock address (*address + offset*).
3. Waits until all points are reported in position. Only then is the route set and its signals given go.

When a train route is torn down by command — cleared with `/` or cancelled with `ESC`, one route or the whole yard:

1. Signals are immediately set to stop.
2. The route is shown in magenta on the UI, indicating that locks are still held.
3. After a configurable delay, unlock commands (`Thrown`) are sent to the lock addresses and the route is fully cleared.

This two-phase teardown mirrors real railway operations where point locks are held for a safety period after signal clearance. The delay is configured in the station file (`LockReleaseDelay` under `[Settings]`). In development mode, the delay is always 5 seconds.

The delay is skipped when the route ends because the train was reported at its final signal (`=[trainnumber]⏎`, `[signal]=⏎`): the train is then standing clear of the points, so the unlock commands go out with the stop signals. Shunting routes also release immediately, whatever ends them.

This feature is designed for **Möllehem** switch decoders that support individual point locks via a parallel address range. When a point is locked, it cannot be altered via LocoNet, XpressNet, or buttons connected to the decoder.

Logical locking is always active regardless of hardware support: the application prevents conflicting train routes from being set when the same point would need different positions, and when two routes run over the same track or cross each other. Tracks cross where both name the same coordinate in `[Tracks]`; leave the coordinate out of one of them for a bridge. A crossing without points is a plain crossing, where a route only goes on along the opposite track. With points it is a single or double slip, where a route can also change track. A route never turns 90 degrees or more.

### Waiting for Points

A route is not set until every point it needs, flank protection included, is reported in the right position:

- While it waits, the route is not drawn and its signals stay at stop, but its points are locked for it. The line under the diagram lists the route with the points still missing, e.g. *Waiting for points: 21.31 (3, 5)*.
- Some decoders, such as Möllehem's, report only when the point moves, not when it is commanded to where it already stands. After the application has started, such a point is unknown until it has moved once, and routes wait for it. Throw it away and back before setting the route, e.g. `3-` and then `3+`. If a route is already waiting for it, give the route up first, since the point is locked.
- There is no time limit. If a point does not answer, command it again to the same position, e.g. `3+`, or give the route up with `[signal]/`, `[signal]ESC` or by tapping its from signal twice. Its points are then released at once, and train numbers stay where they stand. `//`, `ESC ESC` and `**` give up every waiting route.
- What counts as a report depends on how the point is configured, see [Position Feedback](#position-feedback). A point with only a motor address is reported as soon as the command is seen on LocoNet or by the Z21, which does not prove that it has moved. Only a feedback address does that.
- A point without any address cannot report, and is not waited for.
- A route with an address of its own waits in the same way, so its points must be reported when the command station sets them.
- Once a route is set, a point that is reported out of position does not put the signals back to stop.

### Outbound Signals

A train route that ends at the last outbound main signal (`u`) lets the train out on the line, so that signal shows go as well when the line is free:

- The last signal is one that no route in the station file continues from. Where routes do continue, there may be points beyond the signal, so it shows go only when a route past it is set.
- The line is free when no detection stretch beginning at the signal is reported occupied, held occupied, or has a train number on it. Where no such stretch is declared, the signal shows go at once.
- If the stretch is occupied when the route is set, the signal stays at stop and shows go as soon as the stretch becomes free.
- When the train runs out on the stretch, the signal goes back to stop. It does not show go again for the same route.
- The signal also goes to stop when the route is cleared or cancelled, or when the train is reported arrived at the signal.
- `S[signal]-` and `**` put the signal to stop, and it is then not given go again for that route.
- A stretch without a detector is only known to be occupied by the train number on it.
- A shunting route never gives an outbound signal go.

### Position Feedback

The application listens for accessory state notifications from the command station to track the actual position of each point. When a notification is received, the hardware address is mapped back to the corresponding point number and the position is updated in real-time on the UI.

Point changes made from other sources — the Z21 App, WLANMaus, handsets on the LocoNet bus, or other throttles — are reflected in the yard display in real time.

**Separate feedback address:** A motor address only tells what was commanded. When it is paired with a feedback address (`motor;feedback` in `[Points]`):

- Commands and locks still go to the motor address. Nothing is sent to the feedback address.
- The position shown, and used where the application asks how a point stands, changes only when the feedback address reports. Notifications on the motor address are ignored for that point. Until the first report the position is unknown.
- The feedback address has its own sign, independent of the motor's: `901` means *closed* is straight, `-901` means *closed* is diverging.
- If a point, or one half of a paired point, has several motors and only some have a feedback address, only the feedback addresses are listened to.
- The feedback must arrive as an accessory (switch) report, such as LocoNet `OPC_SW_REP` in its *output status* form (closed/thrown). Sensor input messages (`OPC_INPUT_REP`, or `OPC_SW_REP` in its *input* form) are not read as point positions, except for end positions as described below.

**Decoders that report each end position:** Möllehem switch decoders report the two end positions on separate addresses, normally straight on one and diverging on the next. There are three ways to write them:

| Written | Straight | Diverging |
|---------|----------|-----------|
| `@14;1000` | 1000 | 1001 |
| `@14;1000+1001-` | 1000 | 1001 |
| `@14;1000-1001+` | 1001 | 1000 |

- The reports arrive as LocoNet `OPC_SW_REP` in its *input* form, for the *switch* input. A low input means the point is at that end, a high input that it is not.
- The position is known only while exactly one end reports it. While the point moves, or if both ends report it, it is unknown.
- When both are written, they need not be consecutive. A single negative address, `-1000`, means `1000-1001+`.
- The second address is taken also when it is not written: no other point may use it for feedback.

In simulation there is no detector, so a point takes its position from the command as before.

For paired points with sub-point suffixes (e.g., `1a`, `1b`), each sub-point tracks its position independently from the same or different hardware addresses. The point as a whole has a known position only while its sub-points agree; it is unknown while they differ or one of them has not reported.

An address follows the same sign rule wherever it is listed, also when only the diverging group has it: a positive address reports *closed* as straight and *thrown* as diverging.
