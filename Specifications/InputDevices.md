# Operator Input Devices

**Stream Deck (32 keys) as an alternative to the numeric keypad**

Status: implemented, except where marked · Applies to: `YardController.Web`, `YardController.Panel`

---

## 1. Purpose and scope

The application is operated today with a standard USB numeric keypad. This specification defines
support for an **Elgato Stream Deck with 32 keys** (the XL and Module family, §3.1) as an *alternative* input device, and the
changes to the Blazor UI that both devices share.

Two principles govern everything below.

1. **The numeric keypad remains fully supported and its grammar is unchanged.** A Stream Deck is not
   a prerequisite for operating a yard. Every existing keystroke sequence continues to work exactly
   as it does today.
2. **`InputDevice` decides whether the application drives a panel at all.** One panel is created
   when any station says `StreamDeck`, and it works whichever station is on screen. It does not switch
   the keypad off, and no attempt is made to reconcile input from both. The panel is always the
   dispatcher's.

Out of scope: hardware signal control for the new signal commands (§12), physical panel construction,
and any change to LocoNet or Z21 communication.

---

## 2. Decisions

| # | Decision |
|---|---|
| D1 | The Stream Deck is driven over its **documented USB HID protocol**. The Elgato Stream Deck application is not installed and not required. |
| D2 | A panel is enabled by configuration (`InputDevice: StreamDeck` on any station). Default is `NumericKeypad`, which creates no panel. |
| D3 | The left 4×4 is a command pad carrying **two sets of buttons**, main and alternate; the right 4×4 replicates the **numeric keypad layout**. |
| D4 | Deck entry is **command-first**: `{command}{parameters}⏎`. The keypad keeps its existing postfix grammar. |
| D5 | `✳` entered where a number is expected means **all**, replacing the doubled commands `==`, `**`, `//`. |
| D6 | Signal numbers are matched **incrementally**; `.` is only needed to settle a number that is also the prefix of a longer one. |
| D7 | Partial command entry is published as an **event**, so the yard view can show it character by character. This applies to **both** input devices. |
| D8 | Point locks are released **immediately** when a train has cleared the route, and **after the configured delay** when an operator cancels. |
| D9 | The **alternate buttons** are reached with the key at position **4·4**. What they carry is deliberately not fixed — the name says nothing about their content. |
| D10 | The pad **returns to the main buttons automatically** once an alternate command is sent, so the alternate set is momentary from the operator's point of view. Cancelling an entry does not return. |

---

## 3. Hardware and protocol

### 3.1 Devices

| Model | USB product ID |
|---|---|
| Stream Deck XL | `0x006C` |
| Stream Deck XL, second generation | `0x008F` |
| Stream Deck Module, 32 keys | `0x00BA` |

All three share one protocol (vendor ID `0x0FD9`) and one geometry. Other Stream Decks have a
different key count or protocol and are not recognised.

| Property | Value |
|---|---|
| Key grid | 8 columns × 4 rows |
| Key image | 96 × 96 px, **JPEG**; the device shows it a half turn from the way it is sent |
| Connection | USB-C, USB 2.0 |

The Module is an OEM board intended for panel integration, so it is the one that may be mounted
upside down (§3.3, §4). Elgato publish the HID protocol at <https://docs.elgato.com/streamdeck/hid/>.

### 3.2 Protocol summary

| Operation | Report | Detail |
|---|---|---|
| Key state | Input `0x01` | One byte per key from offset `+0x04`; `0x00` released, `0x01` pressed. Read in a blocking loop; the device sends a report on every change. |
| Set key image | Output `0x02`, command `0x07` | Chunked: `+0x02` key index, `+0x03` transfer-done, `+0x04` chunk size, `+0x06` chunk index, `+0x08` data. |
| Backlight brightness | Feature `0x03`, command `0x08` | |
| Return to the logo | Feature `0x03`, command `0x02` | Sent when the driver is disposed. |

Report size limits: input ≤ 512 B, output ≤ 1024 B, feature ≤ 32 B. All multi-byte integers are
little-endian.

**Every key goes out as a JPEG**, a solid colour included: the driver has no fill-with-colour report
and does not use the unit-information report either, so the key count and image geometry are fixed
constants (8 × 4, 96 px) rather than read from the device. A single-colour picture compresses to
almost nothing, so `Clear()` is cheap all the same.

### 3.3 Library

The device is driven directly through **`HidSharp`** (2.6.4), not through `StreamDeckSharp`, which
pulls in `SixLabors.ImageSharp` (a licence from version 4, advisories on 3.x). The protocol is small
and lives in `StreamDeckButtonPanel`:

- Key picture: a 96×96 JPEG, quality 100, 4:4:4, encoded with Skia, cut into 1024-byte output
  reports `02 07 key last lenLo lenHi seqLo seqHi` + up to 1016 bytes. The device shows a picture a
  half turn from the way it is sent, so the driver turns it once on the wire; `Rotate180` is the
  mounting's own half turn on top, and the two cancel when it is true.
- Key states: input report `01`, one byte per key from offset 4.
- Brightness `03 08 percent` and return to the logo `03 02`: 32-byte feature reports.

The protocol was taken from StreamDeckSharp's `HidComDriverStreamDeckJpeg`. It is isolated behind
`IButtonPanel` (§11).

Two operational constraints:

- The Elgato Stream Deck application **must not be running**; it claims the device.
- Key labels require text rasterisation. Use **SkiaSharp**; `System.Drawing.Common` is Windows-only
  and unsupported for this purpose. On Linux that needs `fontconfig` and a font.

---

## 4. Configuration

The panel is enabled per station entry in `appsettings.json` (the first one that names it creates it):

```json
"Stations": [
  {
    "Name": "Munkeröd",
    "DataFolder": "Data\\Munkeröd.txt",
    "InputDevice": "StreamDeck"
  },
  {
    "Name": "Steinsnes",
    "DataFolder": "Data\\Steinsnes.txt",
    "InputDevice": "NumericKeypad"
  }
]
```

`InputDevice` accepts `NumericKeypad` (default when absent) and `StreamDeck`.

**Absence of the device never prevents start-up.** When `StreamDeck` is configured but no device is
present — development machines, CI, a disconnected cable — the panel logs a warning that it could not
open the device and looks again every `ReconnectSeconds`, so one plugged in later is picked up and
painted without a restart. Nothing else is affected. `NullButtonPanel` exists as a no-op
`IButtonPanel` but the web application does not use it: with no station configured for a panel, no
panel service is registered at all.

How the device is mounted is the `Panel` section of `appsettings.json`:

| Setting | Default | Meaning |
|---|---|---|
| `Rotate180` | `false` | Turns every key picture a half turn |
| `InvertKeys` | `false` | Counts keys from the opposite corner |
| `Brightness` | `80` | Backlight, 0 to 100 |
| `ReconnectSeconds` | `5` | How often to look for a device that is not there yet |

The defaults suit a complete Stream Deck standing upright: key 0 at the operator's top left, the
command pad on the left, labels upright. A panel built upside down — typically a bare Module — sets
`Rotate180` and `InvertKeys` both to `true`. The two are independent: `Rotate180` turns the
pictures, `InvertKeys` renumbers the keys, and turning one without the other would put every command
one press away from where it looks. The `--panel` mode of the Keys tool (`--rotate`, `--invert`,
`--numbers`) shows which is needed without starting the application.

Key assignment is defined in a new `[Buttons]` section of the unified station file rather than in
`appsettings.json`. It declares **both button sets** of the command pad. Key layout is
station-specific, and placing it in the station file inherits `YardDataService` file watching and
live reload, which makes laying out 32 keys across two sets iteratively practical.

---

## 5. Key layout

Sixteen keys cannot carry sixteen commands and a key to switch sets, and the numeric pad on the
right is not negotiable — every parameter is a number. The command pad therefore carries **two sets of buttons**, split by
*frequency* rather than by domain, with the alternate key at position **4·4**.

The two sets are named **main** and **alternate** — names that say nothing about what is on them.
Today the alternate set happens to hold locking commands, but nothing about the arrangement requires
that, and the naming must not imply it.

### 5.1 Main buttons

```
┌──────────────────────────────────────────────────┬─────────────────────────┐
│  POINT       POINT       SIGNAL      SIGNAL      │   7     8     9     −   │
│  Straight    Diverging   Set stop    Set go      │                    undo │
├──────────────────────────────────────────────────┼─────────────────────────┤
│  TRAIN RT    TRAIN RT    SHUNT RT    SHUNT RT    │   4     5     6     +   │
│  Set         Cancel      Set         Release     │                         │
├──────────────────────────────────────────────────┼─────────────────────────┤
│  TRAIN       TRAIN       —           —           │   1     2     3     ✳   │
│  Approved    Advance     spare       spare       │                     all │
├──────────────────────────────────────────────────┼─────────────────────────┤
│  SH AREA     SH AREA     —           BUTTONS     │   /     0     .     ⏎   │
│  Lock        Release     spare       Alternate   │ cancel        next  send│
└──────────────────────────────────────────────────┴─────────────────────────┘
```

Everything pressed while trains are running. Rows group by domain: elements, routes, train
reporting, shunting areas.

### 5.2 Alternate buttons

```
┌──────────────────────────────────────────────────┐
│  POINT       POINT       SIGNAL      SIGNAL      │
│  Lock        Unlock      Lock stop   Unlock stop │
├──────────────────────────────────────────────────┤
│  —           —           —           —           │
│                                                  │
├──────────────────────────────────────────────────┤
│  —           —           —           —           │
│                                                  │
├──────────────────────────────────────────────────┤
│  —           —           —           BUTTONS     │
│                                      Main        │
└──────────────────────────────────────────────────┘
```

Everything that is not needed while trains are running. Four commands today and **eleven keys
free**, which is the point of the split: operations added later land here without disturbing a key an
operator already has in their fingers, whatever those operations turn out to be.

### 5.3 Button-set rules

- **Counterparts keep their position.** Where an alternate button is the counterpart of a main one,
  it sits in the same place — Point · Lock where Point · Straight was, Signal · Lock stop where
  Signal · Set stop was. Nothing has to be hunted for. A button with no counterpart in the main set
  is free to go anywhere.
- **The pad returns to the main set by itself** as soon as an alternate command is sent, so the panel
  is never left sitting on the alternate set with Point · Lock under the finger that expects
  Point · Straight. From the operator's point of view the alternate set is **momentary**: it never
  persists past one command. Two alternate commands in a row cost one extra press. Cancelling an
  entry with `/` does **not** return, so a mistyped number can simply be retyped.
- **The alternate key is inert while a command is being entered.** Switching mid-entry could only
  mean abandoning the entry, so the key reports that rather than doing it silently.
- **The alternate set is announced redundantly.** All sixteen key images change, and every key on the
  pad carries the alternate tint. A wrong-set press is the one new error this arrangement can
  produce, so it is signalled twice over.
- Positions 3·3, 3·4 and 4·3 on the main set are **spare**. The first two came free when the
  three lifecycle keys collapsed into one — see §12.

### 5.4 Entry control lives on the right pad

`−` acts as undo and `/` as cancel *while a command is being entered*. Undo takes back the last
character, then the last settled parameter, and finally the command itself. This keeps all sixteen
keys of the command pad for commands and the alternate key.

`+` has no role once a command has been chosen and is unlit.

**Not implemented:** before a command is chosen, the right pad was meant to keep its postfix meanings
so that it alone behaves like a numeric keypad. `PanelEntry.Press()` reports `PassThrough` for those
presses, but `PanelControllerInputs` does nothing with it, so with no command chosen the right pad is
ignored. The pad is a number pad only inside a command.

---

## 6. Command grammar (Stream Deck)

### 6.1 Form

```
{command} {parameter} [. {parameter}]… ⏎
```

The command is chosen first. This is the property that makes the pending-action display possible: the
intent is known from the first press, before any parameter is entered.

### 6.2 The `✳` wildcard

`✳` entered where a number is expected means **all**. It must be the first press of the parameter and
takes no further parameters. It absorbs the doubled keypad commands:

| Deck | Keypad equivalent |
|---|---|
| Point Straight `✳` | `==` |
| Signal Set stop `✳` | `**` |
| Train route Cancel `✳` | `␛␛` |
| Shunting route Release `✳` | `//` |

Ten of the sixteen commands accept it in the entry. Four of them reach the pipeline — the four above.
The two shunting-area keys take a number but their wildcard form is refused as not built yet, and the
four locking commands are refused outright (§12). Without the wildcard the pad would need ten more
keys, which no arrangement of button sets would rescue.

`✳` is deliberately **not** accepted by Point Diverging or Signal Set go; neither "all points
diverging" nor "all signals go" is a meaningful operation.

### 6.3 Signal number entry

Each digit narrows the set of signals whose number starts with the digits entered so far.

> When exactly one signal remains **and** the digits entered are that signal's full number, entry
> advances to the next parameter automatically.

The dot is therefore **not a mandatory separator**. It is a tie-breaker, needed only when a complete
number is also the start of a longer one.

| Typed | Signals present | Result |
|---|---|---|
| `2131⏎` | all two-digit (Munkeröd) | `21 → 31`. No dot needed anywhere. |
| `111` | 11, 111, 113 | Resolves at once; nothing else starts with 111. |
| `11` | 11, 111, 113 | Holds — complete, but longer matches remain. |
| `11.31⏎` | 11, 111, 113 | The dot settles on 11. |
| `13` | 13 only | Resolves; complete and nothing longer begins with it. |

Auto-advance happens wherever another parameter may follow. A route takes signals beyond the two
required, each extra one a via and the last the destination, so `213135` enters `21.31.35` with no
dot, and the entry may be sent as soon as two distinct signals are in. A teardown names one signal and
takes no more. The entry never counts a stray empty parameter, and a route from a signal to itself is
not complete.

### 6.3.1 A teardown names one end of the route

Setting a route needs both ends — which movement, from where to where. **Tearing one down needs only
one of them.** The final signal names the route that ends there; where none does, the start signal
names the route that starts there. So at a signal where one route ends and the next begins, the one
that ends is torn down first. The keypad's `{signal}/` and `{signal}␛` follow the same rule, which is
applied in the pipeline (`DestinationOfRouteAt()`).

So Train route · Cancel and Shunting route · Release take one signal, and the divider is dark on
them — there is no second parameter for it to settle onto.

Entry is rejected as soon as no signal matches the digits entered.

### 6.4 Commands

| Key | Buttons | Parameters | `✳` | Keypad equivalent | Pipeline |
|---|---|---|---|---|---|
| Point · Straight | 1 | `{point}` | yes | `{point}+`, `==` | exists |
| Point · Diverging | 1 | `{point}` | — | `{point}−` | exists |
| Signal · Set stop | 1 | `{signal}` | yes | `S{signal}−`, `**` | exists |
| Signal · Set go | 1 | `{signal}` | — | `S{signal}+` | **partly new** |
| Train route · Set | 1 | `{from}{to}` | — | `{from}{to}⏎` | exists |
| Train route · Cancel | 1 | `{signal}` | yes | `{signal}␛`, `␛␛` | exists |
| Shunting route · Set | 1 | `{from}{to}` | — | `{from}{to}*` | exists |
| Shunting route · Release | 1 | `{signal}` | yes | `{signal}/`, `//` | exists |
| Train · Approved | 1 | `{signal}{train}` | — | `{signal}={train}⏎` | exists |
| Train · Advance | 1 | `{train}` | — | `={train}⏎` | exists |
| Shunting area · Lock | 1 | `{area}` | yes | `A{area}−` | exists |
| Shunting area · Release | 1 | `{area}` | yes | `A{area}+` | exists |
| Point · Lock | 2 | `{point}` | yes | none | **new** |
| Point · Unlock | 2 | `{point}` | yes | none | **new** |
| Signal · Lock stop | 2 | `{signal}` | yes | none | **new** |
| Signal · Unlock stop | 2 | `{signal}` | yes | none | **new** |

Rows are listed in physical key order, main buttons then alternate. The `✳` column says what the
entry accepts; the shunting-area wildcards and the four locking commands are not built (§12).

**Twelve of the sixteen reduce to character streams the existing parser already accepts**, and cost
only a translation table. The four locking commands on the alternate set are the ones with nowhere
to go (§12). Signal · Set go has its unconditional form but still wants condition evaluation.

`PanelCommandExtensions.ToKeypadKeys()` is that table. Routes are always spelled with the dot
divider even for the two-signal case: the undotted form works only because the keypad parser reads
a five-character command as two two-digit signals, and a panel that knows the real numbers has no
reason to inherit that assumption.

What the entry checks before it lets a command be sent:

- every point, signal and shunting area number exists at the station (digits that no number starts
  with are refused as they are typed);
- a route's signals are all different;
- a train number is accepted as typed — it matches nothing the station file knows.

The rest is the pipeline's, because the characters go through `NumericKeypadControllerInputs`: locks
and conflicts, queueing, which operator may do what, and a refusal reported on the status line. The
panel itself does not check that a route's signals share odd/even parity or that one is reachable
from the other; the diagram's clicks do, and the pipeline answers for a typed route.

---

## 7. Numeric keypad

**The existing keypad grammar does not change.** All existing sequences — `{point}+`, `{from}{to}⏎`,
`{from}{to}*`, `{from}{to}/`, `{from}.{via}.{to}⏎`, `+{track}⏎`, `//`, `**`, `==`, `+−`, `␛␛` — remain
exactly as specified in `CLAUDE.md`. Two pairs have been added since: `A{area}+` / `A{area}−` for
shunting areas, and `S{signal}+` / `S{signal}−` for a single signal.

The commands that exist only on the deck — the four locking commands — are **not offered on the
keypad**. That is a deliberate limitation, not an oversight: inventing keypad encodings for them would
complicate a grammar that works, for the benefit of stations that by definition have not bought the
hardware.

What the keypad *does* gain is §8.

---

## 8. Character-by-character entry display

Both devices depend on the same mechanism: `IEntryStateService` / `EntryStateService` publish the
pending entry, `YardView` renders the pending line and blinks the candidates, and both input devices
raise it.

### 8.1 Service

An entry-state notification service alongside the existing
`IPointNotificationService` / `ISignalNotificationService` / `ITrainRouteNotificationService`,
following the same singleton concrete-plus-interface registration pattern. In outline (the record
in the code carries a little more, such as the operator's role and a refusal):

```csharp
public interface IEntryStateService
{
    event Action<EntryState>? EntryChanged;
    EntryState GetEntry(string stationName);
    void NotifyEntryChanged(EntryState state);
    void NotifyEntryCleared(string stationName);
}

public sealed record EntryState(
    string StationName,
    OperatorRole Role,
    PanelCommand Command,           // None for postfix keypad entry
    ButtonSet ButtonSet,
    IReadOnlyList<string> Parameters,
    string Current,                 // the digits of the parameter being typed
    bool IsWildcard,
    IReadOnlyList<int> Candidates,  // numbers still matching Current
    bool IsComplete,
    string RawKeys,                 // the literal characters entered so far
    string? PendingText)            // "Set train route 21 → 31"
{
    public string? Rejection { get; init; }   // why the last press was refused
}
```

It is raised on **every** keystroke, not only on commit.

### 8.2 Yard view

`YardView.razor` subscribes in `OnInitialized()` and unsubscribes in `Dispose()`, exactly as it does
for `IPointPositionService`, and renders:

- a **pending-action line** stating in plain language what is about to happen;
- the **raw characters** entered so far, for keypad operators;
- **blinking signal icons** in the SVG for every signal still matching the digits entered, the cue
  EBICOS gives. Blinking stops as soon as the number resolves.

Blinking candidates are what make dropping the mandatory dot safe: they turn an invisible parser state
into something the operator can read.

### 8.3 Applies to both devices

A keypad station gets the same pending-action line and the same blinking candidates. The work sits in
the yard view and the input pipeline, not in the hardware.

---

## 9. Point lock release semantics

Real practice, confirmed with an operating signaller: a train route is released **immediately** once
the train has arrived at its final signal, or has departed — meaning it has passed the last outbound
signal. Locks are held for the configured delay when the operator tears the route down, because
nothing says where the train is.

| Cause | Entered as | Point locks |
|---|---|---|
| Train reported at the route's final signal | Train · Advance | released at once |
| Train reported past the last outbound signal | Train · Advance | released at once |
| Operator tore the route down | Train route · Cancel | held for `LockReleaseDelay` |
| Shunting movement finished | Shunting route · Release | released at once |

The delay is derived from **cause**, not from which key was pressed: the train-driven path
(`ClearArrivedRoute()`) releases at once, and every operator teardown, keypad `{signal}/` and `//`
included, keeps the delay while the route stays magenta. Shunting routes never wait.

---

## 10. Key feedback

The reason to prefer this hardware over a keypad is that every key is an LCD.

### 10.1 State reflected on keys

**The pad has no point keys or signal keys.** It has *command* keys — one Point · Straight, not one
key per point — so there is nothing for a per-object state table to be shown on. What a command key
can say is the state of **the object the entry currently names**: once the digits resolve to point
5, the Point · Straight key can say where point 5 is standing right now.

That is what is implemented. The chosen command's key carries an accent bar in the colour of the
state the named object is in:

| Command, once its parameter resolves | Accent |
|---|---|
| Signal · Set stop / Set go | green where the signal is at go, grey where it is at stop |
| Point · Straight / Diverging | grey where the position is known, white where it is not |
| Train route / Shunting route · Set, Cancel, Release | where that route is standing: green for a train route, yellow for a shunting route, magenta while releasing; none where no such route stands |
| Shunting area · Lock / Release | blue where the area is released to a shunter, none otherwise |

The route accent follows the *standing* route's state rather than the key, so a train-route key shows
yellow when the route named is a shunting route. The wildcard form, a number still being typed, Train ·
Approved / Advance and the locking commands carry no accent.

**The colours are `EbicosColours`**, the normative values from TRVINFRA-00305 §6.1 that `YardView`
draws with. A key showing an object in a different colour from the diagram showing the same object
is worse than a key showing nothing, so there is one source for the palette.

White for an unknown point position is deliberate: §6.2.1 gives white priority 1, the fault colour,
and a point whose position the interlocking cannot state is exactly that.

### 10.2 Illegal keys are unlit

During entry, keys that cannot legally be pressed next are darkened:

- once a command is chosen, the other command keys dim;
- a digit lights only where some number at the station continues the digits entered;
- `✳` lights only where the command accepts it, has a pipeline behind its wildcard form, and only as the first press of a parameter;
- `.` lights only when the current parameter is complete and another may follow;
- `⏎` lights only when the entry is complete and valid;
- `+` is unlit during command entry;
- the **alternate key** is unlit once a command is chosen, because the button set cannot change mid-entry (§5.3).

This is the strongest operational argument for the hardware: a malformed command cannot be entered,
because the keys that would malform it are dark.

---

## 11. Architecture

### 11.1 New components

| Component | Kind | Responsibility |
|---|---|---|
| `IButtonPanel` | interface | Abstracts the physical panel: key events in, key images out. |
| `StreamDeckButtonPanel` | singleton | `HidSharp` implementation of `IButtonPanel`. |
| `NullButtonPanel` | class | A no-op `IButtonPanel`. Not registered by the web application, which lets `StreamDeckButtonPanel` wait for its device instead. |
| `PanelControllerInputs` | `BackgroundService` | Key presses to the entry machine, completed entries to `IBufferedKeyReader`, key faces back. |
| `PanelEntry` | class (Model) | The entry state machine itself, knowing only the station's numbers. Holds the dot rule and the key-legality rules, and so is testable without a device or a yard. |
| `PanelKeyFaces` / `KeyFaceRenderer` | singleton | Composes key faces with SkiaSharp from the icons and label table embedded in `YardController.Panel`. |
| `IEntryStateService` / `EntryStateService` | singleton | Publishes partial entry (§8). |
| `ButtonLayout` | record | Parsed `[Buttons]` section from the station file — both button sets, and which key switches between them. |

### 11.2 Existing components

- `NumericKeypadControllerInputs` — **unchanged parsing**; gains calls to `IEntryStateService` so
  keypad entry is visible character by character.
- `BufferedKeyReader` — unchanged. `EnqueueKeys(keys, stationName, role)`
  is exactly what the panel needs: one completed entry becomes a complete character sequence with
  station context attached. The panel always sends it as the dispatcher.
- `YardView.razor` — subscribes to `IEntryStateService` and renders §8.2.

### 11.3 Command execution

Twelve commands are enqueued into `BufferedKeyReader` as keypad characters, reusing all existing
locking, validation, signal and queueing logic in `NumericKeypadControllerInputs` unchanged. The four
locking commands have no character representation and no pipeline yet, so they are refused at the key.
If building them makes duplicated locking logic awkward, the follow-up is to extract command execution
into a shared executor taking parsed commands, leaving two thin front-ends; that refactor is deferred
until those commands' real needs drive it.

---

## 12. Domain work

Of the sixteen commands, four are not input plumbing but domain operations the model does not have.
They are what remains of the effort:

| Command | State |
|---|---|
| Point · Lock / Unlock | **Outstanding.** `AlsoUnlock` and lock-address offsets exist in the model, but no command reaches them, and an operator-applied hold has nowhere to live. |
| Signal · Lock stop / Unlock stop | **Outstanding.** A signal held at stop irrespective of route state. `ISignalStateService` reports state; it does not hold one *against* route logic. Needs §13 Q6 answered first. |
| Shunting area · Lock / Release wildcard | **Outstanding.** The two keys take a number; `✳` is refused as not built yet. |
| Signal · Set go | **Unconditional form done.** `S{signal}+` sets the signal as told, which is what shift-clicking a signal on the diagram does; a buffer stop is refused. The conditional form still needs §13 Q2. |

### 12.1 Three lifecycle keys became one

The specification originally gave Train · Arrived, Train · Departed and Train · Arrived-next a key
each. All three reduce to the same characters: `AdvanceTrainNumber()` deduces *which* step is being
taken from where the number is standing — in front of the route's final signal, on the stretch
running off the layout, or nowhere at this station any more.

Three keys sending identical characters is three ways for an operator to be told they were wrong
about something the yard had already worked out. They are one key, **Train · Advance**, and two
keys came free.

Having the yard *verify* a separate "Departed" claim instead would be new domain behaviour, not input
plumbing, and is not attempted.

## 13. Open questions

| # | Question |
|---|---|
| Q2 | What conditions must hold for Signal · Set go to clear? Route set, points detected in position, no conflicting locks — the list needs to be explicit. |
| Q4 | Should Train · Approved and Train · Advance affect this station at all, or are they purely informational for the neighbouring station? |
| Q6 | Does a signal stop-lock block only that signal from clearing, or also the *setting* of any route that needs it? Needed before §12. |
