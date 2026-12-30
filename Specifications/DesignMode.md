# Design Mode

**Drawing and editing a station in the web page instead of in its text file**

Status: stages 1 to 3 (§13) and the routes of stage 5 implemented, the rest a proposal · Applies to: `YardController.Model`, `YardController.Web`

---

## 1. Purpose and scope

A station is described in a text file. Editing it by hand is tedious because everything is tied
together by coordinates and numbers: moving one junction means finding every line that names it. This
specification proposes a **design mode** in the web page, where the tracks are drawn, objects are
placed on them, and a right-click edits the properties of an object.

Three principles govern everything below.

1. **The text file remains the only source.** Its format is unchanged, and it can still be edited by
   hand. Design mode is another editor of the same file, not a new storage format.
2. **An edit changes only the lines it concerns.** Comments, blank lines, the order of lines and
   sections design mode does not know about are left as they were.
3. **The running yard is not affected until the designer says so.** All editing is done in a draft.

Out of scope: changing the station file format, editing `appsettings.json` (§12, Q4), several people
editing the same draft together, and operating the yard from the design page.

---

## 2. Decisions

D1, D9 and D10 are confirmed. The others are implemented as proposed, and can still be changed; those marked
**Q** depend on an open question in §12.

| # | Proposed decision |
|---|---|
| D1 | The station file is edited **line by line**. It is not regenerated with `UnifiedStationWriter.Write` (§3). *Confirmed.* |
| D2 | Design mode is a page of its own, `/{station}/design`, not a mode of the operating view. |
| D3 | Editing happens in a **draft** in memory. **Apply** writes the file, and the existing file watcher reloads the station. |
| D4 | Apply is **refused** while a route is set or queued, or a shunting area is released, in that station. **Q2** |
| D5 | Design mode is available only where `AllowDesign` is `true`; the default is `false`. **Q3** |
| D6 | The previous file is kept as a backup at every Apply. |
| D7 | Problems in the draft are **shown, not prevented**. A half-drawn yard is always inconsistent. Only a draft that cannot be read back is refused at Apply. |
| D8 | The design view always shows the yard the normal way round, never inverted. |
| D9 | Design mode is mainly for **changing existing stations**, so editing properties (stage 2) comes before drawing (stage 3). *Confirmed.* |
| D10 | A row or column inserted through a diagonal **stretches it**; no track is redrawn to keep it at 45 degrees. The designer is told which routes would lose their path or get other points, before accepting (§7.2). *Confirmed.* |

---

## 3. Why the file is not simply rewritten

`UnifiedStationWriter.Write` produces a whole station file, but only tests use it. Reading each
station in `YardController.Web/Data`, writing it and reading it back gave this:

| Lost | Stations |
|---|---|
| All comments | all four |
| `[Buttons]` | Munkeröd, Rotebro |
| Parentheses marking uncontrolled track | Öxnered (78 links), Rotebro (17 links) |
| 6 of 58 points, and changes to two routes | Öxnered |

The six points are three pairs whose lines name each other's switch points: 441/448, 463/464 and
343/148. The writer takes each pair for a crossover and writes one line with one address, and that
line gives neither point an address when it is read.

An empty `[OccupancySections]` is also left out. An empty section means that the station has no
detection, so leaving it out makes the application deduce stretches the author has said are not there.

These could be repaired, except that comments and the order of lines are not in the model at all.
Hence D1.

---

## 4. Workflow

1. Open `/{station}/design`, or press **Design** in the footer of the dispatcher's view. The button
   is there only when `AllowDesign` is on.
2. The page reads the station file into a draft and draws it with the grid.
3. Every edit is shown at once and can be undone.
4. **Apply** checks the draft, saves a backup and writes the file. The station reloads as it does
   today when the file is edited by hand.
5. **Discard** returns to the file as it is on disk.

If the file has been changed on disk since the draft was opened, Apply does not overwrite it. The
designer chooses to discard the draft or to overwrite the file; the backup then holds the
other version.

A draft belongs to its browser page and is lost if the application restarts or the page is closed.
The page warns before it is left with unsaved edits.

---

## 5. Page layout

```
┌ Select Track Point Signal Label Platform Gap Stretch │ Undo Redo │ Apply Discard ┐
├──────────────────────────────────────────────────┬───────────────────────────────┤
│                                                  │ Properties: Signal 31         │
│            diagram with grid                     │ Type      [Main dwarf ▾]      │
│                                                  │ Direction [◄ left]            │
│                                                  │ Address   [    ] Feedback [ ] │
├──────────────────────────────────────────────────┴───────────────────────────────┤
│ ⚠ Route 21-31: no path         ⚠ No stretch ends at signal 65                    │
└──────────────────────────────────────────────────────────────────────────────────┘
```

- **Toolbar**: the chosen tool stays chosen until another is taken. `Esc` ends what is being drawn,
  and a second `Esc` returns to **Select**.
- **Diagram**: uses the same symbols and colours as the operating view, at rest. Hidden signals are
  drawn too, dimmed, since they must be possible to select.
- **Coordinate under the pointer** is always shown, so the diagram and the text file can be compared.
- **Properties**: the selected object, and the text line or lines that describe it.
- **Problem list**: a click selects and shows the object concerned (§8).

---

## 6. Drawing and placing

| Object | How | What is suggested |
|---|---|---|
| Track | Click from coordinate to coordinate. `Esc` or double-click ends the run. | A run along one row becomes one line. Links are written left to right whichever way they are drawn. |
| Uncontrolled track | Select links and choose **Outside controlled area**. | |
| Point | Click a coordinate where three links meet. | Direction and diverging arm, from the geometry. |
| Crossover | Click a diagonal link between two junctions. | Labels `a` and `b` with the same number. |
| Slip | Click a coordinate where four links meet. | Asks which arms belong to which point. |
| Plain crossing | Offered where two tracks cross without a point. | The two ways and their conditions. |
| Signal, information point | Click a coordinate, then choose direction and type. | Next free number of the right parity. |
| Buffer stop | Click the end of a track. | Direction. |
| Label | Click the start and end coordinate, then type the text. | |
| Platform | Click the start and end along a track, then choose side. | The bends between them. |
| Gap | Click a link or a coordinate. | |
| Track detection stretch | See §6.1. | |
| Route | See §6.2. | The short routes on the way. |

What is suggested is placed at once and selected, so that it can be changed in the properties.

- **Track is joined where it is clicked.** Between the places clicked, a slanting track passes over what it
  meets, as a long link in the file does: 3.16-5.18 at Rotebro runs over track 4 without touching it.
- **Which track of a point is straight** cannot always be told from the drawing. Where a level track leaves a
  slanting one, Munkeröd and Rotebro take the level one as straight and Öxnered the slanting one. The
  suggestion does as the station has done before, and otherwise takes the one that runs in line.
- **Signal numbers** follow the highest one, odd or even as the station has for that direction. Type and
  direction are those of the signal placed or changed last.

### 6.1 Track detection stretches

Stretches follow from the signals, and Munkeröd declares 88 of them, so they are not drawn one by
one. One is deduced between every two ends that a train can run between

- without passing another end,
- without reversing at a point or turning at a plain crossing,
- over controlled track only, since track in parentheses has no detection.

An end is a signal, whichever way it faces, or a place where track leaves the station. A dead end
without a signal is not an end, so the track up to it gets no stretch.

**Update from signals** compares the declared stretches with those
`DeriveOccupancySections()` finds, and lists

- missing stretches, to be added with new numbers,
- declared stretches that are no longer deduced, to be kept or removed.

Existing stretches keep their number, addresses and `!` mark. Nothing is removed without being
confirmed, since a stretch may have been written by hand on purpose.

A single stretch can also be added by clicking its two ends, and selected to give it addresses.

### 6.2 Routes

A **short route** runs from a signal to the next one facing the same way, and names its points. A **long
route** is a chain of short ones and names only their signals.

`DeriveAdjacentRoutes()` finds every way between two such signals, shortest first, and
`MissingShortRoutes()` takes the first that can be set and is not declared. Whether it can be set is found
out by reading the station with the routes added, since coupled points and plain crossings are applied then.
A route is never changed or removed by this.

Measured against Munkeröd, which was written by hand:

| | |
|---|---|
| Pairs of adjacent signals | 125 |
| of them impossible because of coupled points, and not declared | 13 |
| the other 112, all declared | 111 as short routes, and 38-42 as a long one |
| Short routes that are not between adjacent signals | 99-87 and 99-89, which pass the hidden signal 11 |
| Pairs where coupled points rule out the shortest way | 4: 22-34, 38-42, 51-63 and 67-71 |
| Declared by a way that passes another signal, where one without exists | 38-42 past 30, and 67-71 past 69 |

So nothing is missing there. Rotebro lacks 4 routes and Öxnered 190. What cannot be deduced is flank
protection (`x`), which is left to the designer. Points the file marks with `x` although the route runs over
them, such as 25 in 35-41, are deduced as on the route.

A long route is made by clicking signals. Between two clicked, it takes the fewest short routes and among
those the fewest diverging points; a signal clicked on the way decides otherwise. It is refused where its
parts need the same point in two positions. Short routes are added before the first long one in the file,
because a long route can only name routes declared before it.

A station without a `[Routes]` section gets its short routes when it is loaded, as it does its stretches.

---

## 7. Editing

### 7.1 Right-click

A right-click selects the object and opens a menu; on a tablet a long press does the same. Where
several objects share a coordinate, the menu first lists them.

| Object | Properties | Actions |
|---|---|---|
| Point | Number, sub-points, direction, diverging or straight arm, motor and feedback addresses, coupled points | Swap arms, renumber, delete |
| Signal | Number, displayed label, type, direction, address, feedback address | Reverse direction, renumber, move, delete |
| Link | Inside or outside the controlled area | Delete it, or the track to the next junction or signal |
| Coordinate | Forced necessary (`!`) | Move, with the **Move** tool |
| Crossing | Ways and conditions | Delete |
| Stretch | Number, addresses, freed by hand | Delete |
| Label | Text | Move, delete |
| Platform | Side, coordinates | Delete |
| Route, chosen among those of its first signal | Points, or the signals of a long one | Delete |
| Empty grid | | Insert or delete row or column |

Address fields accept the notation of the station file, such as `14;1000+1001-` or
`(830a,-836b)+(830a,-836b,835)-`, and say in words how it was understood. Separate fields for every
variant would be harder to use than the notation.

### 7.2 Edits that reach several lines

These are where design mode saves most work, because each is one action here and many in the file.

| Edit | What follows |
|---|---|
| Move a coordinate | Every track, point, crossing, signal, label, platform, gap and stretch naming it |
| Insert or delete a row or column | Every coordinate beyond it |
| Renumber a point | Labels, routes, shunting areas, coupled points, crossing conditions |
| Renumber a signal | Routes, including composite ones |
| Delete a point or signal | Lists what refers to it, and asks before removing those too |

Four things need care:

- **The edges.** Column 0 and the last column are where track leaves the station. An edit that moves
  either changes what counts as an edge, and with it stretches, buffer stops and train numbers. The
  designer is told when this happens.
- **Intermediate coordinates.** A track line names only some of the coordinates along a row; the
  rest are filled in when it is read. Moving one that is not written out means writing it out first.
- **Left to right.** A move that would turn a link the other way round is refused.
- **Diagonals.** A row or column inserted through a diagonal stretches it, which changes its slope. A
  route may turn by anything less than 90 degrees, and goes on along the opposite track at a crossing
  without points, so it normally keeps its path; no single row or column inserted in the four stations
  takes one away. A derived route may still get other points, because another way has become the
  shortest, as at Öxnered. The designer is told which routes are concerned before accepting.

### 7.3 Undo

Every action is one step, however many lines it changed. Undo and redo are in the toolbar and on
`Ctrl+Z` / `Ctrl+Y` (`Cmd` on a Mac).

---

## 8. Checking the draft

The draft is read by the real `UnifiedStationParser` after every edit, so design mode and the running
yard cannot understand a file differently. `Read()` returns every warning with its line number and,
where there is one, the coordinate, and never throws for a faulty file. A line that cannot be understood
has a warning in every section that describes the yard, and a point or signal number used twice is an
error, since the station does not load with one.

The routes are checked by `RouteConsistency`, which `YardDataService` uses as well when a station loads.
The texts of the problems are in English only, as they are in the log.

A change is also read back before it is kept. One that the file would not repeat exactly as asked, such as
a signal text containing `]`, is refused where it was typed.

Reading a whole station after every edit is fast enough. Measured in a Release build on the
development Mac, the median is 9 ms for Munkeröd and 16 ms for Öxnered, which is the slowest. The edit
itself takes about a millisecond.

---

## 9. Applying to a running yard

A reload replaces the points, routes and topology of the station while locks, set routes, train
numbers and queued routes remain from before. That is so today when the file is edited by hand, but
design mode makes it far more likely to happen in the middle of operation. Hence D4: Apply names what
is standing in the way and does nothing.

Train numbers and held stretches do not block Apply, but they are tied to stretch numbers. The designer
is warned if a stretch that carries either is removed.

---

## 10. Access

The application listens on every network interface and has no login, so everyone on the layout network
can open every page. `AllowDesign` in `appsettings.json` therefore decides whether design mode exists:

```json
"AllowDesign": false
```

With `false` the page is not available, the button is not shown, and Apply is refused by the service
as well as by the page. It is meant to be on while building and off during a meeting.

---

## 11. Architecture

### 11.1 New components

| Component | Project | Responsibility |
|---|---|---|
| `StationDocument` | Model | The lines of a station file, which object each describes, and the edit operations. Immutable: an edit gives a new document, which makes undo a list of documents. |
| `StationDocumentHistory` | Model | The current document, undo and redo. |
| `StationReading` | Model | The station read from a document, its problems, and the line each object came from. |
| `StationDiagnostic` | Model | One problem: severity, message, line number, coordinate. |
| `StationDesignSession` | Web, scoped | The draft of one page: its `StationDocumentHistory`, selection, problems. |
| `RouteConsistency` | Model | Which routes cannot be set, and why. |
| `YardGeometry` | Web | Where things are in the diagram, shared by `YardView` and `DesignView`. |
| `StationFileStore` | Web, singleton | Reads and writes station files, keeps backups, detects changes on disk, and enforces D4 and D5. |
| `Design.razor` | Web | The page: toolbar, properties, problem list. |
| `DesignView.razor` | Web | The diagram, with tools and selection. |
| `AdjacentRouteExtensions`, `StationDocumentRoutes` | Model | The short routes the tracks and signals give, and adding and changing routes. |
| `StationDocumentDrawing`, `PointSuggestion` | Model | Adding and removing track and objects, and what the tracks say about a point. |
| `DrawingPreview`, `CoordinateGrid` | Web | The place under the pointer, and what is being drawn. |

### 11.2 Existing components

| Component | Change |
|---|---|
| `UnifiedStationParser` | Returns diagnostics, and the line each object came from. |
| `UnifiedStationWriter` | Its formatting of single lines is reused by `StationDocument`. |
| `YardView` | The drawing of grid, tracks at rest, gaps, platforms and labels is moved to components shared with `DesignView`. It looks exactly as before. |
| `YardDataService` | The route checks are moved out so the draft can use them. |
| `NumericKeypadControllerInputs` | Says how many routes are queued, in `TrainRouteLockings.QueuedRouteCount`. |

`DesignView` is separate from `YardView` because `YardView` is large and nearly all of
its logic concerns operation: routes, occupancy, train numbers and commands.

### 11.3 Pointer handling

In Blazor Server every pointer event travels to the server and back. The page therefore only asks to be
told when the pointer comes to another coordinate, not of every movement, and redraws nothing but the
preview then. Things are moved by clicking from and to rather than by dragging, which works on a tablet
too. No JavaScript is needed.

---

## 12. Open questions

Q1 (line-by-line editing), Q5 (existing or new stations) and Q7 (diagonals when a row or column is
inserted) are answered; see D1, D9 and D10.

| # | Question | Proposed answer |
|---|---|---|
| Q2 | When may a draft be applied? | Only when no route is set or queued and no shunting area is released. |
| Q3 | Who may design? | Anyone on the network, but only where `AllowDesign` is on. |
| Q4 | Should design mode create new stations? That also means adding them to `appsettings.json`. | Yes, but after stage 3. |
| Q6 | How many backups are kept, and where? | The latest ten, in a `Backup` folder beside the station files. |

---

## 13. Stages

Each stage is usable on its own.

| Stage | Content | Done when |
|---|---|---|
| 1 ✔ | `StationDocument`, diagnostics from the parser, line numbers | An unedited document gives back all four station files byte for byte, and tests show that each edit changes only the expected lines |
| 2 ✔ | The page, selection, right-click, properties, undo, Apply, backup, `AllowDesign` | Addresses, types and directions can be changed without opening the text file |
| 3 ✔ | Drawing track, points, signals and labels; moving, inserting rows and columns | A small station such as Steinsnes can be drawn from an empty grid, except its stretches and routes |
| 4 | Stretches, crossings, slips, platforms, gaps, uncontrolled track | The diagram of Munkeröd and Öxnered can be fully edited |
| 5 | Routes ✔ (§6.2) and shunting areas: click from and to signal, see the path, choose flank protection, pick the points of an area | The text file is needed only for translations, buttons, settings and the turntable |
