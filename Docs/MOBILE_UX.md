# HORDE.EXE - Phone UX: audit and spec

Status: a spec to build from. It covers landscape phones from 812x375 CSS px up (812x375, 844x390, 915x412, 1024x600), touch only. Desktop is not redesigned here; section 10 lists what must not change there.

How it was made: every screen was put up in the Editor at each size (`Ui.TestDpr = 2`, `Ui.TestTouch = true`, Game view at twice the CSS size) and read as a screenshot, and the web build was driven in headless Chrome at 844x390, device pixel ratio 3, with real touch events (tap, hold, drag, pinch) and safe-area insets of 44 / 44 / 0 / 21. Numbers below are measured from those, or read from `Assets/Resources/UI/Hud.uss`.

Words used here:
- **u**: one interface unit, the unit `Hud.uss` is written in. Today on a phone 1 u is 0.96 to 1.06 CSS px. After section 2 it is at least 1 CSS px on every supported phone.
- **Safe canvas**: the screen minus the safe-area insets. On an 812x375 phone with a notch that is 724 x 354 u. Every position in this spec is in safe-canvas u, origin top left, unless it says otherwise.
- **Hit area**: where a finger counts, which may be larger than what is drawn.

---

## 1. What is wrong today (short version)

The phone layout is the desktop layout with the same parts moved. Five things make it feel bad:

1. **Panels open in the middle of the screen.** A Barracks card is 610 x 217 u, centred: 56% of the screen height, on top of the building it belongs to, over CALL WAVE and over the wave marks.
2. **The top centre is a pile.** Wave title, bar, countdown, CALL WAVE, UPGRADE, the coach line, the wave banner, toasts and world marks all land in the same 300 x 120 u.
3. **Troop control depends on a keyboard.** One soldier, add to selection, control groups and idle troops cannot be done by touch at all. Deselect is one button in the top right corner. A hold-and-drag means "box" with nothing picked and "line of men" with something picked.
4. **Buttons are the wrong sizes both ways.** ALL / BOX / LINE / CLEAR are 88 x 40 px each and take the whole right edge; meanwhile the pause, speed, queue and SKIP targets are 27 to 38 px, and text on the tech tree and train buttons is 8.6 to 9.6 px.
5. **1024x600 is not treated as a phone.** It gets the desktop layout at 0.8 scale with keyboard hints on every button and text down to 8.8 px.

The full list, with a fix for each, is section 9.

---

## 2. Screen fit: what counts as a phone, scale, safe area

All in `Ui.cs` (`Fit`, `Relayout` callers).

### 2.1 When the phone layout is used
`Ui.Compact` stays the one switch. New rule:

    coarse  = HordeCoarse() != 0 || TestTouch          // the device's main pointer is a finger
    Compact = (today's rule) || coarse && (cssH < 640 || cssW < 1080)

A mouse-driven window keeps today's rule exactly, so no desktop window changes layout. 1024x600 on a touch device becomes Compact.

### 2.2 Scale
On Compact:

    s = Clamp(Min(cssH / 375, cssW / 800), 0.8, 1.3)

| Phone (CSS px) | s | Panel (u) | Safe canvas with 44/44/0/21 px insets (u) |
|---|---|---|---|
| 812 x 375 | 1.00 | 812 x 375 | 724 x 354 |
| 844 x 390 | 1.04 | 812 x 375 | 727 x 355 |
| 915 x 412 | 1.10 | 833 x 375 | 753 x 356 |
| 1024 x 600 | 1.28 | 800 x 469 | 800 x 469 (no notch assumed) |

So the layout has to work from **724 to 833 u wide and 354 to 469 u high**. It is designed at 724 x 354 and stretches: the two bottom corners and the top bar stay pinned, the clear field in the middle grows. The Interface size setting keeps doing nothing on Compact.

### 2.3 Sizes that hold everywhere on a phone
- No text under **11 u**. Body 12 u (Roboto), labels 12 to 14 u (Oswald), numbers 14 to 18 u, titles 20 to 24 u (Anton).
- Every hit area at least **40 x 40 u**, 44 where there is room, 4 u between neighbours. A thing may be drawn smaller than its hit area (the top bar buttons are); give `Btn` a transparent margin for that, do not shrink the hit area.
- Nothing a finger must press closer than 8 u to the safe canvas edge at the sides, except the bottom strip, which sits on the bottom safe edge.

### 2.4 Safe area
- `play`, `markLayer`, `sight` and every menu's content are inset by `Ui.Safe` (as `Relayout` and `RelayoutSight` do now). Add the same to the draft, the end screen and the film's subtitle and skip prompt, which are not inset today.
- **Backdrops are full bleed.** The top and bottom shades, the draft / tech / pause / end scrims, `flash` and `fade` run to the physical screen edge. Today the shades are children of `play`, so on a notched phone they stop 44 px short of each side and 21 px short of the bottom with a hard edge (seen in the web build). Move the two shades out of `play` to root, or give them negative margins equal to the insets.
- Minimum padding when the insets are zero (most Android): 8 u at the sides, 6 u at the bottom.
- Only the shade is drawn in the home-bar strip. Nothing pressable.
- Add `Ui.TestInset` (a `Vector4` in CSS px: left, right, top, bottom) so the Editor can show a notch; `HordeInset` returns 0 there today, so safe-area bugs can only be seen in a browser.

---

## 3. Layout map at 812 x 375 (safe canvas 724 x 354 u)

    x: 0                                                                              724
    y: 0   +---------------------------------------------------------------------------+
           | SUPPLY +inc  FORCE  [UPGRADE]   PREPARE/WAVE n   [CALL NOW +49]  POST 1x || |  A  top bar, 34 high
       34  +-------+-----------------------------------------------------------+-------+
           | MAP   |              banner or coach line (one, never both)       | alert |
           | 88x88 |                                                           | pills |
      128  +-------+                                                           +-------+
           | notices (2 lines)                                                         |
           |                                                                           |
           |                          CLEAR FIELD                                      |
           |                  (nothing is drawn here but the world                     |
           |                   and marks that belong to the world)                     |
           |                                                                           |
      258  |                                    n PICKED [LINE UP][TAKE ROOF][..][DESELECT]  G  order row, 44 high
      306  +---------------------------------------------+-----------------------------+
           | [ALL][IDLE][rifle 8][truck 1] ... [1][2][3]  | RECRUIT BUILD SUPPORT TECH  |  F  bottom strip, 48 high
      354  +---------------------------------------------+-----------------------------+
           (home bar: shade only)

Left thumb: who is picked (army bar). Right thumb: what to do (orders, menus). Top: read-only status and the two things that are pressed rarely (speed, pause). Middle: the fight.

### A. Top bar (y 0 to 34)
One row, no plates, on the top shade. Left to right:

| Part | x | Drawn | Hit area | Text |
|---|---|---|---|---|
| Supply | 0 to 104 | icon 16, number 18 u, income 11 u green | none | `644  +2.5/s` |
| Force | 110 to 176 | icon 14, number 15 u | none | `10 / 20` |
| UPGRADE (only when a draft is owed) | 180 to 258 | pill 78 x 30, amber outline | 78 x 40 | `UPGRADE` |
| Wave block | 262 to 462 | title 14 u Anton, bar 180 x 3, line 11 u | none | `PREPARE` / `Wave 1 in 50 s`, or `WAVE 3` / `405 hostiles` |
| CALL NOW (only when it can be called) | 468 to 568 | pill 100 x 30, the gold button | 100 x 40 | `CALL NOW +49` |
| Post | 576 to 640 | `POST 100%` 11 u over a bar 64 x 5 | 64 x 40 | tap: centre on the post and open its card |
| Speed | 644 to 684 | 40 x 30 | 40 x 40 | `1x` `2x` `3x` |
| Pause | 684 to 724 | 40 x 30, pause glyph | 40 x 40 | |

Hit areas reach up to the screen's top edge. On wider canvases the left group stays at x 0, the right group stays at the right edge, the wave block and its two pills stay centred as a group.

Gone from the bar on a phone: KILLS (it is on pause > THIS RUN and the end screen), FULL SCREEN (PLAY already asks for it; the toggle stays in SETTINGS), STATS (section 7.6), BUILD DEPOT (becomes an alert pill).

### B. Minimap (x 0 to 88, y 40 to 128)
88 x 88 u, 3 u padding. Tap or drag moves the view (as now). When the view has been turned, a 28 u compass sits on its top right corner (hit 40 x 40): tap turns the view back to north.

### C. Notices (toasts): x 0 to 300, from y 134 down
12 u with the shadow, newest on top, at most **2** shown on a phone, each wrapping to at most 2 lines. They no longer start at x 124, y 44, where they ran under the wave block.

### D. Banner or coach line (centred, from y 38)
- Banner: title 24 u, one line of 12 u under it, at most 420 u wide.
- Coach line: one plate 30 u high, 12 u text, pips, and SKIP with a 56 x 40 hit area.
- Never both (already so), and neither while a building card, the tech tree or a draft is up.

### E. Alert pills (right-aligned at x 724, from y 40 down)
Each 40 u high, up to 170 wide, 12 u, at most two at once, in this order of importance:
1. `REBUILD AND REPAIR ALL  299` / `REPAIR ALL  299` (today's restore button, which floats above the deck).
2. `FORCE FULL: BUILD DEPOT` (today's `depotBtn`, which sits in the top left and collides with the force readout).

This column replaces today's ALL / BOX / LINE / CLEAR column, which is removed (section 4 and 5 say where each went).

### F. Bottom strip (y 306 to 354)
- **Army bar**, x 0 to 444: a `Slide` of chips, 44 u high. Section 5.
- **Menu tabs**, x 452 to 724: RECRUIT, BUILD, SUPPORT, TECH, each 64 x 44 with a 4 u gap: icon 16 u above an 11 u label. Tapping the open tab closes its drawer (as now).

### G. Order row (y 258 to 302, right-aligned), only while troops are picked
Section 6.1. Hidden while a drawer is open, a building card is up or something is being placed.

### H. Drawer (y 236 to 302) when a tab is open
One row of cards, **64 x 60 u** each with a 4 u gap (today 80 x 67). Ten recruit cards are 676 u: they fit 724 without scrolling. Nine build cards are 608 u. It stays a `Slide` for anything narrower.

A card, top to bottom: icon 40 x 22, name 11 u Oswald, price 13 u amber. Top right corner: `+2` queued or `x2` (as now). A locked card: icon and name at 45%, and where the price was, a padlock glyph followed by the missing building in 11 u (`[lock] BARRACKS`), so it does not read as "ASSAULT BARRACKS" as it does now. Tap on a locked card: the toast with the full sentence and the tech tree with the way lit (as now).

The drawer stays open until its tab is tapped again, a building or support card is picked (it folds while placing, as now), or a building card opens.

### I. Mode strip (y 306 to 354, full width) while placing or aiming
While `ctrl.mode != None` the bottom strip (army bar and tabs) is replaced by the prompt: text on the left (12 u, up to 2 lines, up to 380 u wide, red when it is the reason a spot is refused), buttons on the right, 44 u high: `ROTATE` / `TURN`, `UNDO`, `BUILD` / `CONFIRM` (gold), `CANCEL` / `DONE`. Today the prompt is a second bar floating at y 270 to 318 above the tab row, on top of the ghost.

### J. Building card: a sheet on the bottom edge
Section 7.1. Replaces the bottom strip while it is up. 160 u high for a building that trains, 92 u for anything else.

### K. The clear field
Everything else: y 38 to 302 with the strip, y 38 to 254 with troops picked, y 38 to 232 with a drawer, y 38 to 190 with a trainer's card. **No panel ever opens inside it.** World marks (roof counts, SEARCH, supply drops, edge arrows) are clamped to it: `Hud.Field()` must return this rectangle minus the minimap, the alert pills and whatever bottom panel is open, instead of today's fixed numbers, so no mark is drawn under a button (today the supply-drop arrow sits under CLEAR and SEARCH sits under UPGRADE).

### The view follows the panels
- A run starts with the Command Post at the centre of the clear field, not the centre of the screen (today the post is in the lower third and the first drawer covers it). Start at camera distance 72 on a phone (today 96, where a soldier is 5 px tall).
- When a building's card opens, or a ghost is first shown, and the thing would be under the bottom panel or the top bar, the view slides (0.2 s) so it sits at the centre of what is left of the clear field. A new ghost appears at that centre.
- Selection rings on a phone are at least 14 px across on screen whatever the zoom.

---

## 4. Touch grammar

One table for the world. "Unit" means a finger within 26 u of a soldier or on a vehicle (today's `UnitAt` reach).

| Gesture | Nothing picked | Troops picked |
|---|---|---|
| **Tap a unit** | Pick his squad. | Pick his squad instead. If he is in the one squad already picked: pick only him. |
| **Double-tap a unit** (0.35 s) | Pick every one of his kind on screen. | Same. |
| **Long-press a unit** (0.35 s, no move) | Pick his squad. | Add his squad to what is picked, or take it out if it is in. A tick and a ping confirm. |
| **Drag from a unit** (moves 12 u before 0.35 s) | Pick his squad and draw an order arrow to the finger. Let go: they move there. Over a city building the arrow says `TAKE ROOF 3 / 10`; let go: they go in. Let go within 20 u of the start, or on the interface: nothing. | Same, but if he is one of the picked, the whole selection gets the order. |
| **Tap the ground** | Close an open card. Nothing else. | Move there (ping, voice). |
| **Tap a city building** | Open its card. | Foot troops go in and up to the roof. If it is full: a toast says `Full`. |
| **Tap your own building, wall or gun** | Open its card. | Open its card; the troops stay picked. |
| **Long-press a building of either kind** | Open its card. | Open its card (the way to reach Demolish without deselecting). |
| **Long-press the ground, then drag** | Box select. The box starts where the finger went down; a ping and a tick mark the moment it arms. Let go: pick what is inside. | **The same: box select**, replacing what is picked. (Today it draws a line of men here. That moves to the LINE UP button.) |
| **Drag on the ground** | Move the view. | Move the view. |
| **Two fingers** | Move the view with the midpoint, pinch to zoom, twist to turn. Turning starts only after the pair has twisted 15 degrees in one gesture, so a pinch does not also spin the city. | Same. |

Rules that go with it:
- **A finger that starts on the interface never reaches the world** (already so), and a second finger landing while the first is doing a box, arrow, wall or ghost drag cancels that drag and becomes a two-finger view gesture (already so for most; make it so for all).
- **Edge push.** During a box, an order arrow, a wall drag or a ghost drag, a finger within 28 u of the safe canvas edge moves the view that way, faster the nearer the edge. This is what makes long walls and long orders possible on a small screen.
- **Deselect** is the DESELECT button on the order row, or tapping a lit army chip, or picking something else. Tapping the ground twice does **not** deselect (GAME_DESIGN 3.12 said it would; two quick taps are two move orders, and the first would stand).
- **Timing.** Long-press 0.35 s. Double-tap 0.35 s and within 24 u, for units and for `Btn.dbl` on a phone (today 0.4 and 0.32). Tap slop 10 u (as now).
- **Taps shorter than a frame.** In the web test a 70 ms tap on a card was sometimes lost when the frame was longer than the tap; 150 ms taps always landed. Check on a slow phone that a press and release arriving in the same frame still clicks a `Btn`.

While placing a building (`Siting`): tap the ground moves the ghost there; drag the ghost adjusts it; drag elsewhere moves the view; two fingers as always; ROTATE, BUILD, CANCEL on the mode strip. All as now.
While drawing a wall: one finger drags the line; two fingers move the view; TURN, UNDO, DONE on the mode strip. As now.
While aiming support: tap sets the spot, drag adjusts, TURN for the airstrike line, CONFIRM, CANCEL. As now.
Rally: the card's button, then a tap. As now.

On the interface:
- **Tap** a button: it acts on release if the finger is still on it (as now).
- **Long-press any card, train button, order button or army chip** (0.45 s): the info sheet, section 7.5. It does not press the button. One exception: an army chip's long-press adds to the selection (section 5) and its info is not needed.
- **Drag** along a row that is wider than its room slides it (the `Slide`). A drag that starts on a card and stays under 9 u is still a tap.

---

## 5. The army bar: picking troops with one thumb

Bottom left, x 0 to 444, one row of chips 44 u high in a `Slide`. Left to right:

| Chip | Size | Shows | Tap | Double-tap | Long-press |
|---|---|---|---|---|---|
| **ALL** | 52 x 44 | `ALL` 12 u, count 14 u | Pick every soldier and vehicle. | Pick and centre the view on them. | - |
| **IDLE** | 52 x 44 | `IDLE` 12 u, count 14 u. Only there when the count is above 0; it pulses once when the count rises. | Pick every idle unit. | Pick, and centre on the idle unit nearest the middle of the view. | - |
| **One per kind you have** (rifleman, assault, ...) | 52 x 44 | icon 24 u, count 14 u, a health bar 3 u along the bottom (average of the kind). When some but not all are picked the count reads `3/8`. | Pick all of that kind. Tapping it while all of them are picked takes them out of the selection. | Pick and centre on them. | Add that kind to what is picked, or take it out. |
| **Groups 1, 2, 3** | 44 x 44 | the number 14 u, count 11 u under it. Only the ones that are set. | Pick the group. | Pick and centre. | With troops picked: replace the group with them (`Group 2 set`). With nothing picked: clear it. |
| **+ GROUP** | 64 x 44 | `+ GROUP` 12 u. Only while troops are picked and a slot is free. | Store what is picked in the first free slot. | - | - |

Notes for the builder:
- **Idle** means: alive, on the street or in the air, not walking and with nothing queued, not on a roof or inside, and has not fired for 5 s. Men who have just walked to their rally point count, which is the main use. Counted in the 10 Hz `Hud.Refresh` loop that already walks `game.units` for the chips: no new loop, no allocation.
- **Centre** means the view moves to the unit of that set nearest the set's middle, not to the bare average (the average of two squads at opposite ends of town is an empty street).
- A lit chip has the amber edge **and** its count changes to `n/n`, so "picked" is not told by colour alone.
- The three phone groups are `groups[0..2]` in `RtsController`, the same lists Shift+1..3 and Alt+1..3 use, so a keyboard plugged into a tablet agrees with the chips.
- Chips that do not fit slide. With ALL, IDLE, six kinds and one group the row is about 490 u: one chip slides off at 724. That is acceptable; ALL and IDLE are first so they never slide away.
- The bar is hidden while a mode strip or a building card has the bottom edge.

---

## 6. Giving orders without a keyboard

### 6.1 The order row (troops picked)
Right-aligned at x 724, y 258 to 302, buttons 44 u high, 4 u apart, 12 u Oswald. Left of the buttons, a plain label on the shade: `4 RIFLEMEN`, `1 GUN TRUCK` or `12 TROOPS` in 13 u with a 60 x 4 health bar under it.

| Button | Width | Shown when | Does |
|---|---|---|---|
| `LINE UP` | 64 | any picked | Arms one drag: drag on the ground draws the line of men (today's LINE tool and `PlanLine`), let go and they form it. The button stays lit until the drag ends; tapping it again disarms. |
| `TAKE ROOF` | 76 | foot troops on the street | The nearest building with room (`OccupyNearest`). |
| `COME OUT` | 72 | any picked are inside or on a roof | Back to the street (`ComeOut`). |
| `FALL BACK` | 72 | any picked | To the nearest post (`FallBack`). |
| `STOP` | 48 | any picked are moving | `StopAll`. |
| `DESELECT` | 72 | always | `ClearAll`. Always the rightmost, so it is always in the same place under the right thumb. |

The usual five (LINE UP, TAKE ROOF, FALL BACK, STOP, DESELECT) are 348 u: x 376 to 724.

The game has no attack-move, hold or unit abilities today (men always fire at what is in reach, moving or not, and never chase). GAME_DESIGN 3.12 plans **ATTACK-MOVE** and **HOLD**. When they are built they go at the **left** end of this row: `ATTACK-MOVE` (88 u) arms the next ground tap, like LINE UP arms the next drag; `HOLD` (56 u) is a toggle whose label reads `HOLDING` while on. With both the row is 500 u and still fits 724.

### 6.2 Every order, by touch

| Task | How |
|---|---|
| Pick one soldier | Tap him, then tap him again. |
| Pick a squad | Tap one of them. |
| Pick everything | ALL chip. |
| Pick all of a kind | Its chip; or double-tap one of them for those on screen. |
| Add to the selection | Long-press a unit, or long-press a chip. |
| Take out of the selection | The same again. |
| Pick an area | Long-press the ground, then drag. |
| Deselect | DESELECT. |
| Find idle troops | IDLE chip (double-tap to go there). |
| Move | Tap the ground, or drag from a unit. |
| Line of men | LINE UP, then drag. |
| Into a building | Tap the building, drag from a unit onto it, tap its roof mark, or TAKE ROOF for the nearest. |
| Out of a building | COME OUT; or the building's card: `Everyone out`. |
| Retreat | FALL BACK. |
| Stop | STOP. |
| Control groups | + GROUP, then the numbered chip. |
| Centre on a group, a kind, the post | Double-tap its chip; tap POST. |
| Recruit | RECRUIT, then a card (trains at the least busy building); or a building's card. |
| Build | BUILD, a card, tap the ground, BUILD. |
| Support | SUPPORT, a card, tap the ground, CONFIRM. |
| Rally point | The building's card: `Set rally point`, then tap. |
| Cancel a man in training | The building's card: tap his slot. |
| Repair, upgrade, remove a wall or gun | Tap it: its card. |
| Demolish a city building | Tap it (long-press if troops are picked): its card, two presses. |
| Call the wave | CALL NOW. |
| Speed, pause | Top right. |
| Turn the view back north | The compass on the minimap. |
| See inside buildings (T), street view (Tab) | Pause > SETTINGS gets two rows on a phone: `Cut roofs away  OFF / ON` and `Street view  OFF / ON`. Rare enough not to earn a place on the field. |

### 6.3 Building, on a phone
BUILD tab > card > the drawer folds and the mode strip takes the bottom edge > the ghost appears at the centre of the clear field with the view slid so it is visible > tap to move it, drag it to adjust, edge push moves the view > `ROTATE`, `BUILD`, `CANCEL`. `BUILD` is dimmed while the spot is refused and the strip's text is the reason in red (as now). After a Depot the ghost stays armed (as now) and the strip's last button reads `DONE`.

---

## 7. Panels on a phone

### 7.1 Building command card: a bottom sheet
Docked to the bottom edge across the safe canvas, in place of the bottom strip. Three rows; a building that trains nobody has no row 2.

**Row 1, header, 40 u high.**
- Left: name 14 u (`BARRACKS + TECH ANNEX`), then the state in 11 u (`TRAINING RIFLEMAN 8 s`, `IDLE`, `BUILDING 40%  21 s left`, `CHARGES SET  7 s`, `0 / 10 on the roof`), then health as a word and a number (`HEALTH 26%`) with the bar 80 x 4 under the name. One line, cut with an ellipsis before it wraps.
- Middle right (trainers only): the queue, five slots drawn 34 x 34 with a 40 x 40 hit area, the first with its progress bar. Under them in 11 u: `QUEUE: tap one to cancel`. Then a toggle `REPEAT  OFF / ON` (64 x 40): when on, the building trains the last kind ordered again whenever its queue is empty and supply and the force limit allow. This is the keep-training loop of BASE_BUILDING 4, as a labelled button instead of a long-press, because long-press means "tell me about this" everywhere on a phone.
- Right: `CLOSE` 56 x 40.

**Row 2, training, 64 u high.** Train buttons **64 x 60** (today 80 x 70) in a `Slide`: icon 40 x 20, name 11 u, price 13 u, and one line of 11 u: `9 s` (the force cost is in the info sheet; today's `9 s . force 1` line is 9.6 px). Eight buttons are 540 u, so all eight show at 724 with no arrows. Where they do not fit (never on the supported sizes) the row slides and fades at the cut edge; the two arrow buttons are not used on a phone. A locked one: padlock and `NEEDS ANNEX` in 11 u where the price was.

**Row 3, actions, 44 u high.** Buttons 40 u high, as wide as their words (at most 170), name 13 u and a second line 11 u: `Tech Annex 100 / unlocks 3 troops`, `Double Bay 75 / two men an order`, `Set rally point / where new men go`, `Repair 187 / 1 supply for 8 health`, and last, alone at the right end, the red one: `Demolish / get 125 back`. If they are wider than the row, the row slides; Demolish stays pinned right.

Heights: 40 + 64 + 44 + 12 of padding = **160 u** for a trainer, **92 u** for a Depot, Armory, wall, gun, city building or rubble. The view slides so the building is in what is left (section 3, "The view follows the panels").

Closing it: CLOSE, a tap on the ground, picking troops, opening a tab.

Two-press buttons (Demolish, set charges): the second press is the same button, which keeps its place and width and changes its words to `TAP AGAIN: SET CHARGES` with the consequence under it (`10 s fuse, your men step out` or `takes 3 of your defences`). 5 s to press again (as now). Give those buttons a fixed 180 u width so the second tap lands where the first did.

### 7.2 Tech tree
Full screen, scrim at 0.985 (as now) and the HUD under it not drawn.
- **Header, 44 u:** `TECH TREE` 20 u; `SUPPLY 3179` 16 u; `CLOSE` 88 x 40 at the right. Under the title in 12 u: `What each building needs and unlocks. Paused.`
- **Body:** the same five columns, in a vertical `Slide`. Node: glyph 16, name 13 u, state 11 u (`BUILT`, `BUILD 175`, `NEEDS BARRACKS`, `NEXT UPDATE`), and what it unlocks in 11 u, at most two lines. Today's node text is 9.6 px and the ADD-ON caption 8.6 px. At 11 u the second column (Barracks, Tech Annex, Double Bay) is about 250 u tall and fits 354 under the header and above the footer only just, which is why the body slides.
- **Footer, 52 u, always there:** tapping a node **selects** it (thick amber edge) and the footer shows its full text in 12 u and one button, 44 u high, that says exactly what it will do: `BUILD ARMORY  175`, `PICK A BARRACKS FOR THE TECH ANNEX`, `SHOW ME THE BARRACKS`, or dimmed `NOT IN THE GAME YET`. Today a tap on a node acts at once, which on a phone places buildings by accident. When the tree is opened from a locked card, the node it was opened for starts selected and the way to it is lit (as now).

### 7.3 Draft (choose an upgrade)
- Scrim 0.92 and the HUD under it not drawn (today it is 0.80 and CALL WAVE, the minimap and the tab row show through and under the footer buttons).
- Title 22 u, one line of 12 u. Three cards **200 x 196 u**, 8 u apart (616 u in all): icon 80 x 44, rank 11 u, name 18 u, text 13 u, the change line 12 u green. The whole card is the button.
- Footer: `NEW CARDS  60` and `DECIDE LATER`, 44 u high, 12 u above the bottom safe edge.
- The cards take no press for the first 0.5 s after the draft appears. It opens by itself 1.8 s after a wave ends, often under a finger that was about to tap the ground.

### 7.4 Title, pause, end, the film
- **Title and pause.** List on the left 200 u wide, items 44 u high, 6 u apart; the page on the right in a vertical `Slide` whose height is the safe canvas minus 24 u. `PAUSED` is 28 u in a 34 u line so the title and six items (328 u in all) fit 354 with the last one clear of the home bar. The logo's line height is fixed so the tag line under it no longer touches the letters. Upgrade cards two to a row; their BUY buttons 40 u high (today 38).
- **How to play** on a phone is rewritten to this spec's grammar (three columns: TROOPS, BUY AND BUILD, VIEW), 12 u.
- **Settings** on a phone gains `Cut roofs away` and `Street view` (section 6.2). `Interface size` is hidden on a phone (it does nothing there).
- **End screen.** Title 30 u; the five numbers 28 u with 11 u labels; the upgrade list and the ledger together in a vertical `Slide` of at most 110 u (11 u text); `PLAY AGAIN` and `UPGRADES AND TITLE` 46 u high, pinned 10 u above the bottom safe edge. Today a long upgrade list pushes the buttons off the bottom.
- **The film.** The prompt reads `HOLD ANYWHERE TO SKIP` whenever `Ui.Touch` is true (today it tests for a keyboard, and a browser always reports one, so phones are told `HOLD SPACE TO SKIP`). 12 u, ring 20 u, and both it and the subtitle (14 u) sit above the bottom safe edge; today the prompt is 8 px tall inside the home-bar strip.

### 7.5 The info sheet (what a thing is)
Hover tips do not exist on a phone and the role line is hidden, so today a phone player is never told what a Breacher or a Fuel Barrel does. Long-press (0.45 s) on a deck card, a train button, an order button, an alert pill or a tech node shows one reused plate, 320 u wide, centred at the top of the clear field (y 44): name 14 u, price and time 13 u, the full text from the spec in 12 u (`UnitSpec.text`, `StructSpec.text`, `SiteSpec.line`), force cost, and if locked, what it needs as a sentence. It stays while the finger is down and goes when it lifts; lifting does not press the button.

### 7.6 What a phone hides, and where it went

| Hidden on a phone | Where it is instead |
|---|---|
| RUN STATS panel and the STATS button (and the saved `stats` setting is ignored on a phone) | Pause > THIS RUN |
| KILLS | Pause > THIS RUN, end screen |
| FULL SCREEN button | PLAY asks for it; Pause > SETTINGS |
| ALL / BOX / LINE / CLEAR column | ALL chip; long-press and drag; LINE UP; DESELECT |
| NOTHING PICKED panel | Not needed |
| Deck tip (hover) and each card's role line | Info sheet (long-press) |
| Key hints (R, B, V, Y, 1 to 0) | Hidden whenever `Ui.Touch`, on any layout |
| Train button arrows, `force 1` on train buttons | All eight fit; info sheet |
| BUILD DEPOT in the top bar, REPAIR ALL above the deck | Alert pills |
| Cutaway (T) and street view (Tab) | Pause > SETTINGS |
| Words written for a mouse ("Click", "Right-click", "I hides", "Esc the last") | Say "Tap" or are left out whenever `Ui.Touch` |

### 7.7 AC-130 view
Mostly right already: one thumb drags the sight, two fingers zoom, FIRE is 110 u under the right thumb, the three guns are 150 x 48 under the left. Keep. Changes: HOT / COLD and LEAVE keep a 44 u hit height at every scale (at 1024x600 they are 35 px today); the station clock and the heading tape are checked against a notch with `Ui.TestInset`; nothing else.

---

## 8. What good phone RTS games do, and what was taken

| Game | What it does | Taken? |
|---|---|---|
| Company of Heroes (phone) | Unit chips along an edge, tap to pick, double-tap to go there; a context command card by the right thumb; tap to move. | Yes: army bar on the left, order row on the right. |
| Rusted Warfare | Long-press then drag to box; double-tap picks all of a kind on screen; a "select all" button. | Yes, all three. |
| Iron Marines, Mushroom Wars | Drag from a unit to where it should go, with an arrow. | Yes: drag from a unit. It makes pick-and-send one gesture. |
| Bad North | Very few buttons; the world is the interface; time slows while you choose. | Partly: the clear field, panels only on edges. Time does not slow (the draft and tech tree already pause). |
| Art of War 3, C&C Rivals | A fixed bottom bar of production; big cards. | Partly: the drawer, but smaller cards (64 x 60) so ten fit with no scrolling. |
| StarCraft 2 (desktop) | Control groups, idle worker button, command card bottom right, minimap, nothing in the middle. | Yes: groups 1 to 3 as chips, IDLE chip, the bottom-right rule. The minimap goes top left because the bottom left belongs to the left thumb. |
| Many phone RTS | Virtual joystick for the camera; radial order wheels; a "select mode" toggle. | No. Drag-to-pan needs no stick; a wheel hides its labels under the thumb; a mode toggle is the BOX button this spec removes. |

---

## 9. The audit: every defect, where it was seen, and the fix

Sizes are CSS px as seen on the device. "All phones" means 812x375, 844x390 and 915x412, which look alike (same layout, 0.96 to 1.06 px per u). 1024x600 has its own rows because it gets the desktop layout today.

### 9.1 Overlap and things in the middle

| # | Size | Screen | Defect | Fix |
|---|---|---|---|---|
| 1 | All phones | Barracks, Command Post card | Card is 610 x 217 u centred: 56% of the height, covers its own building, overlaps CALL WAVE, the wave mark shows through its title, REPAIR ALL floats beside it. | Bottom sheet, 7.1; view slides, 3. |
| 2 | All phones | City building card, demolish confirm | Card across the middle on top of the building and its red demolish line. | Bottom sheet 92 u, 7.1. |
| 3 | All phones | HUD, PREPARE | Top centre stacks title, bar, countdown, CALL WAVE (30 u) and the coach line to y 120 of 390. | CALL NOW moves into the top bar, 3A; one line under it, 3D. |
| 4 | All phones | Wave start | `WAVE 1` banner drawn through the UPGRADE button; the hostile count sits on the banner. | UPGRADE moves into the top bar, 3A; banner from y 38, 3D. |
| 5 | All phones | Wave | Toasts start at x 124, y 44 and run under the wave block. | Notices under the minimap, 3C. |
| 6 | All phones | Wave | World marks under buttons: the supply-drop arrow under CLEAR, SEARCH +140 and a roof count under UPGRADE, the NORTH mark under the coach line. | `Field()` returns the real clear field, 3K. |
| 7 | All phones | HUD with RUN STATS on | The panel (300 u wide) lies over the minimap and the wave mark, and its title says "I hides". | Not shown on a phone, 7.6. |
| 8 | All phones | RECRUIT / BUILD / SUPPORT drawer | Drawer and tabs cover the bottom 35% and the Command Post is under it at the starting view. | Drawer 66 u; post starts in the clear field, 3. |
| 9 | All phones | Placing a building | The prompt bar floats at y 270 to 318 over the ghost; a new ghost can start under the wave header. | Mode strip on the bottom edge, 3I; ghost starts in the clear field. |
| 10 | All phones | Draft | Scrim 0.80: CALL WAVE shows through the subtitle, the tab row and chips through the footer buttons. | Scrim 0.92, HUD not drawn, 7.3. |
| 11 | All phones | HUD, force nearly full | BUILD DEPOT sits against the force readout in the top left. | Alert pill, 3E. |
| 12 | Notched phones (web, 44/44/0/21) | HUD | Top and bottom shades stop at the safe area with a hard edge 44 px in from each side and 21 px up. | Backdrops full bleed, 2.4. |
| 13 | 1024x600 | Barracks card | Action buttons overlap: the `75` of `Swap to Double Bay 75` is under `Set rally point`. Only 4 of 8 troops show. | Phone layout at this size, 2.1; then 7.1. |
| 14 | 1024x600 | Placing a building | Three-line prompt bar across the middle over the ghost and the Command Post. | Phone layout; mode strip. |

### 9.2 Text too small or clipped

| # | Size | Screen | Defect | Fix |
|---|---|---|---|---|
| 15 | All phones | Tech tree | Node state and text 10 u (9.6 px); `ADD-ON: ONE OF THESE` 9 u (8.6 px). | 11 u, body slides, 7.2. |
| 16 | All phones | Barracks card | `9 s . force 1` is 10 u (9.6 px); queue hint and locked price 11 u (10.6 px at 812). | 11 u at 1 px per u, 2.2; line shortened, 7.1. |
| 17 | All phones | RECRUIT drawer | The tenth card (HELICOPTER) is cut by the screen edge with no sign there is more. | 64 u cards: all ten fit, 3H. |
| 18 | All phones | RECRUIT / BUILD drawer | A locked card reads `ASSAULT / BARRACKS`: the missing building looks like part of the name. | Padlock before the word, in the price's place, 3H. |
| 19 | All phones | Title | The tag line touches the bottom of the logo. The upgrades page is cut mid-card with no sign it scrolls. | Fixed line height; a fade at the cut edge of every `Slide`, 7.4. |
| 20 | All phones | End screen | Ledger 11 u (10.6 px); a long upgrade list pushes the buttons off the bottom. | 7.4. |
| 21 | All phones (web) | Film | Prompt says `HOLD SPACE TO SKIP` on a phone, about 8 px tall, inside the home-bar strip. | 7.4. |
| 22 | 1024x600 | Everything | Desktop layout at 0.8: card role 9.6 px, train line 8.8 px, queue hint 9.6 px, KILLS label 9.6 px, post label 10.4 px, mark tags 9.6 px, rank 10.4 px. | Phone layout at this size, 2.1. |
| 23 | 1024x600 | Everything | Keyboard hints on a touch screen: R B V Y on tabs, 1 to 0 on cards, `CLOSE Y`, `Click a soldier...`. | Hidden whenever `Ui.Touch`, 7.6. |

### 9.3 Buttons too big, too small, or out of reach

| # | Size | Screen | Defect | Fix |
|---|---|---|---|---|
| 24 | All phones | HUD | ALL, BOX, LINE, CLEAR: 88 x 40 px each, a column 88 x 185 px down the right edge, far above the thumb. | Removed, 3E, 4, 5, 6.1. |
| 25 | All phones | HUD | Speed, full screen, STATS, pause: 38 x 35 px, four in a row. | Two, with 40 x 40 hit areas, 3A. |
| 26 | All phones | HUD | Tab row 352 u wide for four words. | 64 u tabs, 268 u, 3F. |
| 27 | All phones | Barracks card | Queue slots 38 px; train arrows 33 px wide; train buttons 80 x 70 u, bigger than they need be, so eight do not fit. | 7.1. |
| 28 | All phones | HUD | Coach SKIP 27 px high. POST bar (tap to go home) about 20 px high. BUILD DEPOT 29 px. REPAIR ALL 35 px. | 40 u hit areas, 3A, 3D, 3E. |
| 29 | All phones | Title | Upgrade BUY buttons 36 px. | 40 u, 7.4. |
| 30 | All phones | HUD | Soldiers are about 5 px tall at the starting zoom; rings barely show. | Start at distance 72; rings at least 14 px, 3. |
| 31 | 1024x600 | Everything | Targets at 0.8: top bar buttons 35 x 30 px, tabs 37 px, queue slots 35 px, ALL / BOX 74 x 34 px, settings options 37 px, HOT / COLD and LEAVE 35 px, draft footer 34 px, SKIP 22 px. | Phone layout at this size, 2.1. |

### 9.4 Cannot be done by touch, or slow

| # | Task | Today | Fix |
|---|---|---|---|
| 32 | Pick one soldier | Impossible (Alt+click only). | Tap him twice, 4. |
| 33 | Add to, or take from, the selection | Impossible (Shift only). Chips always replace. | Long-press a unit or a chip, 4, 5. |
| 34 | Control groups | Impossible (Shift / Alt + number). | Group chips, 5. |
| 35 | Find idle troops | Impossible. | IDLE chip, 5. |
| 36 | Deselect | Only CLEAR, top right. Every tap on the ground meanwhile is a move order. | DESELECT at the right thumb; tap a lit chip, 6.1. |
| 37 | Box select with troops already picked | Press BOX first; a hold-and-drag draws a line of men instead. Two meanings for one gesture. | Hold-and-drag is always a box; LINE UP is a button, 4, 6.1. |
| 38 | Line of men | Hold 0.38 s then drag, or LINE; told only in How to play. | LINE UP on the order row. |
| 39 | Open a city building's card with troops picked | Impossible without CLEAR: the tap sends them in. | Long-press the building, 4. |
| 40 | Orders while a drawer is open | The order row is hidden behind the drawer and stays hidden. | Unchanged on purpose (no room for both), but the lit chips still deselect and a ground tap still moves; 3G says so. |
| 41 | Learn what a troop, building or support call does | Impossible: the tip is hover-only and the role line is hidden. | Info sheet, 7.5. |
| 42 | Turn the view back | Impossible: a pinch always also turns, and there is no reset. | 15 degree threshold; compass on the minimap, 3B, 4. |
| 43 | Cutaway (T), street view (Tab) | Impossible. | Pause > SETTINGS, 6.2. |
| 44 | Centre on a kind of troop | Double-tap its chip inside 0.32 s; lands on the average, which may be an empty street. | 0.35 s; nearest unit to the middle, 5. |
| 45 | Long walls, long orders | The view cannot move while one finger draws. | Edge push, 4. |
| 46 | Train the same thing again and again | Open each building's card each time. | REPEAT toggle, 7.1. |
| 47 | Tech tree | A tap on a node places a building at once. | Select, then a labelled button, 7.2. |
| 48 | Draft | Appears by itself under a moving finger; a tap meant for the ground takes a card. | 0.5 s guard, 7.3. |
| 49 | Attack-move, hold, abilities | Not in the game. | Places kept on the order row, 6.1. |

### 9.5 Performance notes found on the way (phones feel these)
- `RtsController.UpdateTouch` calls `fingers.Find(x => x.id == id)` for every touch every frame: a closure allocation per touch per frame. Use a plain loop.
- `RtsController.Keys` builds a ten-element array of keys every frame. Make it a field.
- Everything in this spec updates in the existing 10 Hz `Hud.Refresh` (chips, idle count, order row, alert pills). Nothing new is rebuilt per frame; the info sheet, the order arrow and the compass are single reused elements; rows that scroll use `Slide`.

---

## 10. What must not change on desktop

- The wide layout: every rule in `Hud.uss` that is not under `.compact` or `.touch`, the 534 u deck with two rows of cards, the mid panel with NOTHING PICKED, the minimap bottom left, the command card in the mid panel, the prompt bar at 266 u, the tool buttons, KILLS, STATS and the I key.
- The scale and layout rule for a mouse-driven window (`wide`, `narrow`, today's `Compact` test). 1920x1080 and 1366x768 must look exactly as they do now.
- Mouse grammar: left click and drag box, right click orders, right drag for a line, Shift adds, Alt picks one, double-click picks a kind on screen, hover tips, the tip beside the pointer.
- Every key in `RtsController.Keys`, control groups on Shift / Alt + number, number keys on cards and train buttons, key hints on buttons when `Ui.Touch` is false.
- The keep-training long-press / right-click of BASE_BUILDING 4 on desktop (the REPEAT toggle is the phone's way to the same switch).
- Bench, autopilot and `Probe` commands; `Ui.TestDpr` and `Ui.TestTouch`.
- A large touch screen that is not Compact (a tablet above 1080 x 640) keeps the wide layout. It does get the touch grammar of section 4, loses the ALL / BOX / LINE / CLEAR column, and gets LINE UP, DESELECT, ALL and IDLE as buttons in the mid panel's order row and chip row.

---

## 11. Build order

Each step ends with an Editor check at 1624x750 (`TestDpr = 2`, `TestTouch = true`) and at 1920x1080 with a mouse.

1. **Fit.** 2.1 to 2.4: the Compact rule, the scale, `Ui.TestInset`, full-bleed backdrops. Check: 1024x600 touch is Compact; the four sizes give the panels in the table; shades reach the screen edge with insets 44/44/0/21; desktop unchanged.
2. **Frame.** 3A to 3F and 3I: top bar, minimap, notices, alert pills, bottom strip with 64 u tabs, mode strip, the 64 x 60 cards, `Field()`. Remove the touch-tools column. Check: nothing overlaps at PREPARE, wave start with a banner, a draft owed, force full and repairs due all at once.
3. **Grammar.** Section 4: always-box long-press, unit long-press, tap-again for one man, drag from a unit, edge push, twist threshold, compass. Check each row of the table in the web build with real touches.
4. **Army bar and orders.** Sections 5 and 6.1: ALL, IDLE, kinds, groups, + GROUP; the order row with LINE UP and DESELECT. Check every row of 6.2.
5. **Building card.** 7.1, the view following panels, REPEAT. Check: Barracks with a Tech Annex shows eight troops and five actions with nothing clipped at 724 u; the building is visible above its card.
6. **Tech, draft, menus, end, film, info sheet.** 7.2 to 7.5. Check: no text under 11 u on any screen (search `Hud.uss` for `.compact` font sizes under 11), every button's hit area at least 40 u.
7. **Web pass.** Build, then drive 812x375, 844x390, 915x412 and 1024x600 with touch events and insets; read a screenshot of every screen in section 9 and tick each row off.
