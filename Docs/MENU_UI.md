# HORDE.EXE front-end: FIELD KIT

Build spec for the title, pause, settings and end-of-run screens. Written from reading the code on
`ui-touch-rework`; nothing here has been built or run. Numbers marked (tune) are starting values.

Originality rule: the game's own city, type, palette and words only. No name, layout, art, sound or
look taken from any existing game. A magazine, a tablet and a thermal feed are genre furniture; how
they are drawn here is ours.

---

## 1. Decision

Three proposals were scored 1 to 5.

| Criterion | 1 FIELD KIT | 2 SIGNAL | 3 LONG WATCH |
|---|---|---|---|
| Fun and replayability | 5 | 3 | 4 |
| Clarity for a first-time player | 4 | 4 | 4 |
| Visual wow, 2026 terms | 4 | 4 | 5 |
| Buildability in this code | 4 | 4 | 2 |
| WebGL and phone cost | 5 | 4 | 2 |
| Originality | 5 | 3 | 4 |
| **Total** | **27** | **22** | **21** |

**Winner: FIELD KIT.** It is the only one that answers the owner's own idea (menu options as rounds
in a magazine, infected behind it), it has the most character, and it is all UI Toolkit with no
render textures. SIGNAL is the safest but is the console look every game has. LONG WATCH is the
prettiest on paper but depends on rain, searchlight, depth of field, low street shots through a
city that differs every seed, and screen captures on WebGL: too many ways to look unfinished.

### Grafted in

| From | Idea | Why |
|---|---|---|
| SIGNAL | `Plate` colour blend in code (90 ms) | Custom properties cannot transition; this one change makes every button in the game fade its hover |
| SIGNAL | `Btn.Hovered` / `Btn.Pressed` static hooks | Every button in the game gets a tick with no further edits |
| SIGNAL | `Reveal` / `Hide` helpers, `Decode` text on pad headings, `CountUp` | The high-tech feel for almost no cost |
| SIGNAL | Sleepers (`SpawnSleeper`) for the title, skipped under `Bench` | The dozing branch already wanders; no unit AI needed |
| SIGNAL | `Interface sounds` setting; round label `DEPLOY / CORDON` | Cheap, expected |
| SIGNAL | Contact brackets on the live city (3 to 5) | The high-tech layer over the feed; transform-only |
| LONG WATCH | Amber means "press me", ice means "read me" | One rule that makes the kit read as an instrument |
| LONG WATCH | Camera glides into the run instead of snapping | No hard cut on DEPLOY |
| LONG WATCH | Save and restore `Random.state` round the title simulation | `ZombieHorde` draws from `UnityEngine.Random`; the run must not see a shifted stream |
| LONG WATCH | Skip guard on the report (first input only completes it) | Stops an accidental REDEPLOY |
| LONG WATCH | Amber dot on ARMOURY when a perk is affordable | Pulls players back into the meta loop |
| LONG WATCH | Backdrop flips to the thermal orbit when the gunner mode card is selected | Deferred (section 11); only once that mode exists |

### Cut

| Cut | Reason |
|---|---|
| Riflemen firing at the title (Proposal 1) | Needs guards on damage, supply, ledger, announcer and coach. Sleepers that only wander need none |
| Stencil font | New asset, licence check, atlas, legibility risk at 12 px. Anton stays |
| High-contrast setting | The default palette is built to pass; one more axis to test on every screen |
| Scanline texture, film grain, feed grade on the Volume | A third writer on the Volume profile beside `Spectre` and `TickMood` |
| Camera station cuts and glitch bars | Low value against the risk of ugly shots on a random city |
| Rain, searchlight, lamp glows, depth of field, parallax, letterbox | Overdraw at the moment the auto-quality loop is measuring; tuning sink |
| Frozen-blur pause backdrop, STILL background capture | `ScreenCapture` into a render texture is unreliable on WebGL2 |
| Hold-to-confirm | The existing `SURE?` double press stays and gains a visible 3 s bar; no new input path |
| Monospace font | Fixed label widths do the job |
| A `RANKED` card | Not designed here |

---

## 2. What the player gets

1. The loader clears. The city drifts below; a couple of hundred infected shuffle in the streets.
2. A tac-pad bezel draws on at the right. `HORDE.EXE` stamps in. A magazine slides up at the left
   and seats; four rounds drop in. The DEPLOY round pushes out of the feed lips. 1.4 s, skippable.
3. Moving the selection seats the old round and pushes out the new one. The pad swaps page, its
   heading decoding in.
4. DEPLOY fires the round: flash, a brass casing arcs away, the pad collapses to a line, the
   magazine drops, and the camera glides down to the command post. Control in under 0.4 s.
5. Pause is the same kit with six rounds over the frozen fight, including over the gunner screen.
6. The end of a run is an after-action report on the pad: stamp, counted stats, brass casings for
   commendations.

---

## 3. Facts the build relies on (checked in the code)

- `Hud.Menus.cs`: `class Menu` (line 28), `NewMenu`, `Item`, `Risky`, `OpenPage`, `Light`,
  `Choice`, `BuildTitle` (261), `Deploy` (281), `BuildPause` (359), `BuildEnd` (379), `ShowEnd`
  (400), `UpdateMenus` (417, keyboard only; left/right step the list).
- `Hud.cs`: `OnStateChanged(bool animate = true)` (567) shows roots with `Ui.Show` and pulses `fade`.
- `Ui.cs`: `Plate` (286) reads `--fill --edge --cut --line` in a `CustomStyleResolvedEvent` and
  snaps; `Btn : Plate` (329) is not focusable; `Slide` (379); `Classes()` (113) sets `compact`,
  `wide`, `touch`, `mouse`; `Ui.Safe`, `Ui.Compact`, `Ui.Touch`, `Ui.Changed`, `Ui.TestDpr`,
  `Ui.TestTouch`.
- `Hud.uss` has no `transition` rule. Menu rules are `.menu`, `.menu-frame`, `.menu-list`, `.logo`,
  `.menu-title`, `.menu-item`, `.menu-body` (lines 266 to 278).
- `Game.cs`: `Awake` calls `Random.InitState(1337)`, `rig.Focus(hqPos + (0,0,8), 95)`,
  `rig.drift = true`, and `if (Again && !Bench.Running) StartRun()`. `Update` (1535) returns
  unless `Playing`. `StartRun` (353) calls `rig.Focus(...)` then `if (!Bench.On) SeedCity()`.
  `End` (392) calls `Meta.Award`, which overwrites `bestWave`.
- `ZombieHorde.cs`: `SpawnSleeper(x, z, health)` (183), `SleepAll()` (180), `Reset()` (215),
  `Tick(dt)` (536). `Tick` draws from `UnityEngine.Random` and wakes sleepers from `game.noise`.
- `CameraRig.cs`: drift is `driftCenter + (cos a * 26, 0, sin a * 18)`, `a += dt * 0.05` (119).
- `Sfx.cs`: `Ui(clip, vol, pitch)` plays at `vol * Master * UiGain`; `UiGain` is a static 0.5.
- `Fx.cs`: `Ease.OutCubic`, `Ease.OutBack`, `Ease.Tween(duration, apply, ease, unscaled = true)`.
- `Assets/Plugins/WebGL/Horde.jslib` holds `HordeDpr`, `HordeInset`, `HordeCoarse`.
- Panel sizes from `Ui.Fit`: **1387 x 780 units at 1920x1080** (`.wide`) and about
  **846 x 391 units at 812x375** (`.compact`). All sizes below are units.

Another agent is editing `Hud.cs`, `Hud.Menus.cs`, `Hud.uss`, `Game.cs`, `Sfx.cs`, `Spectre.cs`.
To keep merges small, new code goes in new files and the existing files get short, local edits.

### New files

| File | Holds |
|---|---|
| `Assets/Scripts/UiKit.cs` | `UiFx` (`Reveal`, `Hide`, `Decode`, `CountUp`), elements `Round`, `Magazine`, `Tablet`, `Brackets` |
| `Assets/Scripts/Hud.Front.cs` (`partial class Hud`) | `EnterTitle`, `DeploySequence`, `Report` timeline, `MenuInput`, focus routine, `MissionPage`, `ContactTick` |
| `Assets/Scripts/Game.Title.cs` (`partial class Game`) | `TitleTick`, walker upkeep |
| `Assets/Resources/UI/Front.uss` | Tokens and every `fk-` class; added after `Hud.uss` in `Ui.Make` with `Root.styleSheets.Add` |

---

## 4. Visual language (tokens in `Front.uss`, on `.root`)

**Colour**

| Token | Value | Use |
|---|---|---|
| ink | `rgb(10,11,10)` | scrims |
| panel | `rgba(12,13,12,0.93)` | every panel fill; text never sits on the raw city |
| bone | `rgb(222,214,194)` | primary text |
| dim | `rgb(168,163,146)` | secondary text, never under 12 units |
| amber | `rgb(240,172,66)`, hot `rgb(250,196,96)` | **only things you can press**, and the selected round |
| brass | `rgb(176,136,58)` | idle rounds (at 22% alpha), casings |
| ice | `rgb(156,206,222)` | **read-only data only**: seed, timers, records, bracket readouts. Never on a button |
| red | `rgb(232,88,66)` | loss, destructive rounds |

State is never colour alone: the selected round also moves and gains brackets; destructive rounds
also carry a 45-degree hazard stripe and the word `SURE?`.

**Type** (existing fonts): Anton for the logo, stamp and pad headings of 28 and up; Oswald Bold,
caps, letter-spacing 2 to 4, for round labels, buttons, numbers and data; Roboto Bold for body.
Minimum 12 compact, 15 wide.

**Shape**: the existing 11-unit cut and 1.2 line; 14-unit corner brackets for focus and selection;
spacing 4 / 8 / 12 / 16 / 24.

**Motion tokens**: fast 80 ms, base 160, slow 240, enter 420. `ease-out-cubic` by default,
`ease-out-back` for arrivals, `ease-in-cubic` for exits. Only `opacity`, `translate`, `scale`,
`rotate` animate. Springs only on physical gear (magazine, stamp). Every moving element gets
`usageHints = UsageHints.DynamicTransform`.

---

## 5. Layout

### Title rail

| Round | Page on the pad |
|---|---|
| `DEPLOY` (`.go`; reads `DEPLOY / CORDON` once two modes exist) | MISSION |
| `ARMOURY` (amber dot and count when `Meta.Purse` affords a perk) | existing `Upgrades()` |
| `FIELD MANUAL` | existing `HowTo()` |
| `SETTINGS` | `SettingsPage()` plus two rows |

- Activating DEPLOY deploys at once, always one press. The MISSION page is what the pad shows
  while DEPLOY is selected; it also carries a large DEPLOY button for the right thumb.
- Default open page is MISSION. First-timers (`coached == 0 && Meta.BestWave == 0`) still land on
  FIELD MANUAL (index 2, as today).
- Pad status strip replaces `bestText`, in ice:
  `TAC-PAD 07 // BEST WAVE n // n COMMENDATIONS // SEED nnnnn`.

### Pause rail

`RESUME` (`.go`), `THIS RUN`, `FIELD MANUAL`, `SETTINGS`, `START AGAIN`, `QUIT TO TITLE`. The last
two are red-tipped with the hazard stripe. Scrim drops from 0.84 to 0.72 so the frozen fight reads.

### Numbers

| | Wide 1387 x 780 | Compact 846 x 391 |
|---|---|---|
| Outer margin | 48 + `Ui.Safe` | 8 + `Ui.Safe` |
| Logo | at (64, 56), 104 px, height 126; tag line under it | at (safeL + 8, 8), 44 px, height 50; no tag |
| Rail origin | x 64, y 230 | x safeL + 8, y 62 (title), 52 (pause) |
| Magazine body | 372 wide | 232 wide |
| Round | 340 x 56, gap 8 | 214 x 46, gap 4 |
| Selected round push-out | 22 | 14 |
| Rail height | title 248, pause 376 | title 196, pause 296 (inside a `Slide`, so LARGE interface size scrolls instead of clipping) |
| Tac-pad | x 500 to 1323 (max 820), y 96 to 684; padding 24 / 28 | x = rail right + 26 to right - safeR - 8, y 8 to 391 - safeB - 8; padding 12 / 14 |
| Status strip / hint bar | 28 / 30 | 20 / none |
| Page scroll | `Slide` max 520 | `Slide` max 250 |
| Pad DEPLOY button (`.btn.go`) | 200 x 60, bottom right of the pad | 150 x 48, bottom right |
| Smallest touch target | n/a | 46 (about 44 CSS px); `set-option` rises from 42 to 46 |

With a 46 / 46 / 0 / 21 notch phone the compact pad is about 500 x 354. Left thumb works the rail;
the page's primary button is always bottom right of the pad. Nothing interactive within 8 units of a
safe edge. Safe padding is set in one `Ui.Changed` handler on `.fk-frame`.

---

## 6. Build stages

Each stage leaves the game playable and can ship alone. Do them in order.

### Stage 0. Kit: every button in the game gets better (0.5 day)

`Ui.cs`
- `Plate`: add `Color fillTo, edgeTo` and `void Blend(int ms)`. In the `CustomStyleResolvedEvent`
  handler store the resolved colours as targets and lerp `fill` / `edge` toward them with
  `schedule.Execute(...).Every(16).Until(arrived)`, calling `MarkDirtyRepaint()` only while
  lerping. 90 ms. The first resolve after attach snaps (no fade from the constructor defaults).
- `Btn`: `public static Action<Btn> Hovered, Pressed;` raised from the existing pointer-enter and
  pointer-down callbacks. No hover call when `Ui.Touch`.
- `public static bool Calm;` `SetMotion(int)`; PlayerPrefs `motion` (0 AUTO, 1 REDUCED, 2 FULL).
  AUTO reads a new extern `HordeCalm()` next to `HordeCoarse` (with the Editor stub returning 0).
  `Classes()` adds `calm` and (stage 5) `keys`.
- `Make`: add `Front.uss` after `Hud.uss`.

`Assets/Plugins/WebGL/Horde.jslib`
```
HordeCalm: function () { return window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : 0; },
```

`UiKit.cs`
- `UiFx.Reveal(VisualElement e, int delayMs = 0)`: `Ui.Show(e, true)`, then add class `in` through
  `e.schedule.Execute(...).StartingIn(Mathf.Max(delayMs, 17))`. Never in the frame the element is
  created or shown, or it pops.
- `UiFx.Hide(VisualElement e, Action then = null)`: remove `in`; on `TransitionEndEvent` or after
  300 ms, `Ui.Show(e, false)` and call `then`.

`Sfx.cs` (baked in `Init` with the existing generators; match their real signatures)
| Clip | Recipe | `Ui` volume | When |
|---|---|---|---|
| `uiMove` | tick, 22 ms, 2100 Hz | 0.25, pitch 1 + 0.03 x index | selection or hover moves; at most one per 50 ms; never on touch |
| `uiSeat` | two ticks 30 ms apart, 1400 Hz | 0.35 | page opens, setting chosen |
| `uiBack` | `uiMove` at pitch 0.8 | 0.25 | back, resume |
| `uiCasing` | tone, 50 ms, 3400 + 5200 Hz | 0.18 | casing lands |

`UiGain` loads from PlayerPrefs `uisound` (0, 0.25, 0.5; default 0.5).

`Hud.cs` `Init`: `Btn.Hovered = b => game.sfx.Ui(game.sfx.uiMove, 0.25f)` (throttled),
`Btn.Pressed` unchanged for now.

`Hud.Menus.cs` `SettingsPage`: two `Choice` rows. `Motion: AUTO / REDUCED / FULL`.
`Interface sounds: OFF / LOW / NORMAL`.

`Front.uss`
```
.fk { opacity: 0; translate: 12px 0; transition-property: opacity, translate; transition-duration: 160ms; transition-timing-function: ease-out-cubic; }
.fk.in { opacity: 1; translate: 0 0; }
.fk-up { opacity: 0; translate: 0 10px; transition-property: opacity, translate; transition-duration: 140ms; transition-timing-function: ease-out-cubic; }
.fk-up.in { opacity: 1; translate: 0 0; }
.btn { transition-property: scale; transition-duration: 110ms; transition-timing-function: ease-out-cubic; }
.btn:active { scale: 0.97 0.97; transition-duration: 60ms; }
.calm .fk, .calm .fk-up { translate: 0 0; transition-property: opacity; transition-duration: 100ms; }
```

WebGL cost: a 90 ms repaint of one small painter mesh per hover. Nothing at rest.

**Editor check:** Play. Hover any button in the title, the pause menu and the in-game deck: the
fill fades rather than snaps and a soft tick plays. Press scales to 0.97. Set Motion to REDUCED:
no behaviour breaks. Set Interface sounds to OFF: ticks stop, world sound stays. No console errors.

### Stage 1. Field kit, drawn static (1.5 days)

`UiKit.cs` (all `generateVisualContent` + `painter2D`, the `Plate.Draw` pattern)
- `Round : Btn`. Draws a cartridge across its rectangle: case from x 0 to 78% with an extractor
  groove (two 1-unit lines at x 6 and x 10), a neck step of 3 units at 78%, a bezier ogive to the
  tip at 100%. `public float heat` (0 to 1) lerps the fill from brass at 22% alpha to solid amber
  and the label from bone to `rgb(20,16,10)`. `public bool risky` adds the red tip and a hazard
  stripe over the first 40 units. The pick area stays the full rectangle. Idle rounds keep bone
  text on the dark panel showing through, never on solid brass.
- `Magazine : VisualElement`. Body, 5 ribs, feed lips at the top, 4 witness holes, follower spring
  below the last round. `pickingMode = Ignore`. Drawn once.
- `Tablet : Plate`. Bezel (panel fill, 1.2 edge), four 14-unit `Brackets`, a status strip label
  row at the top, a hint bar at the bottom (wide only).
- `Brackets : VisualElement`. Four corner arms, `float arm` (0 to 24), amber or ice.

`Hud.Menus.cs`
- `NewMenu`: frame class becomes `fk-frame`; `m.list` is wrapped in a `Magazine` (`fk-mag`);
  `m.body` is a `Tablet` (`fk-tab`) in place of the plain `Plate`. On compact the pause list sits
  in a `Slide`.
- `Item`: creates a `Round` (class `fk-round`) instead of `Ui.Button`. Keep `m.items`, `m.pages`,
  `m.acts` exactly as they are so `UpdateMenus` still works.
- `Risky`: sets `risky = true`; adds a child bar `fk-risk` (stage 2 animates it).
- `Light`: sets `heat` to 1 for the open or selected round, 0 for the rest (snap for now), and
  keeps the `open` / `at` classes.
- `BuildTitle`: labels `DEPLOY`, `ARMOURY`, `FIELD MANUAL`, `SETTINGS`; status strip replaces
  `bestText`; DEPLOY gets a page (`MissionPage()` from `Hud.Front.cs`: for now a dossier with
  mode name `CORDON`, the line "Hold the post. Take the city back street by street.", best wave,
  commendations, city seed, and the pad DEPLOY button calling `Deploy`). The `Item` call for
  DEPLOY passes both the act and the page; add an overload so a round can have both, where
  activation runs the act and selection shows the page.
- `BuildPause`: labels as section 5; scrim 0.72.

`Front.uss`: `.fk-frame`, `.fk-mag`, `.fk-round`, `.fk-round.go`, `.fk-round.risky`, `.fk-tab`,
`.fk-strip`, `.fk-hint`, `.fk-dot`, with `.compact` overrides from the table in section 5. The old
`.menu-item` and `.menu-body` rules stay until stage 2 is verified, then go.

WebGL cost: about 6 to 10 extra batches while a menu is open, none in play. No textures.

**Editor check:** Title shows a magazine with four rounds at the left and the tac-pad at the
right; DEPLOY starts a run in one click; each other round opens its page; arrow keys and Enter
still work. Pause shows six rounds, the last two striped red, and `SURE?` still guards them. In
the Game view at 812x375 with `Ui.TestTouch` on: nothing clips, every round is at least 46 high,
the pad's DEPLOY button is reachable bottom right. At 1920x1080: rail and pad sit as in section 5.

### Stage 2. Motion: rounds, pages, entrance, deploy (1.5 days)

`Fx.cs`: add `Ease.InCubic(t) = t*t*t` and `Ease.Spring(t) = 1 - exp(-7t) * cos(12t)`.

`Front.uss`
```
.fk-round { transition-property: translate, scale; transition-duration: 120ms; transition-timing-function: ease-out-cubic; }
.fk-round.at, .fk-round.open { translate: 22px 0; transition-duration: 180ms; transition-timing-function: ease-out-back; }
.compact .fk-round.at, .compact .fk-round.open { translate: 14px 0; }
.fk-risk { scale: 1 1; transform-origin: left; }
.fk-risk.run { scale: 0 1; transition-property: scale; transition-duration: 3000ms; transition-timing-function: linear; }
.calm .fk-round.at, .calm .fk-round.open { translate: 0 0; }
```
On touch the pushed-out round is the open one (`open`), since `at` is suppressed for touch.

`Round.heat` is tweened in code over 180 ms (`Ease.Tween`, unscaled), repainting only during it.

`UiKit.cs`
- `UiFx.Decode(Label l, string final, int ms = 260)`: fix the label width to the final text's
  measured width; every 30 ms characters past the revealed index are random picks from
  `0-9 A-F / _`. Calm: set the text at once.

`Hud.Menus.cs` `OpenPage`: outgoing page opacity to 0 in 80 ms then hidden; incoming page gets
`.fk` and `Reveal`; its heading runs `Decode`; `uiSeat` at 0.35 when the page changes by key or
click (not when passed over faster than 50 ms).

`Hud.Front.cs`
- `static bool titleSeen`. `IEnumerator EnterTitle()` started by `OnStateChanged` on the first
  frame `WebWarm.Busy` is false while in `Title`. Any key, click or tap jumps to the end state.

| Time (s) | Event |
|---|---|
| 0.00 | `fade` from black, 400 ms |
| 0.10 | Pad brackets `arm` 0 to 24, 260 ms out-cubic |
| 0.20 | Logo: 9 characters as separate labels, each 160 ms (opacity, 8 units of rise), 40 ms stagger |
| 0.45 | Magazine `translate` y 120% to 0, 420 ms `Ease.Spring`; `place` at pitch 1.3, vol 0.35 on seat |
| 0.80 | Four rounds drop in, 55 ms stagger, 180 ms out-back |
| 1.15 | DEPLOY round pushes out (200 ms); pad content `Reveal` after 80 ms; status strip `Decode` |

  With `titleSeen` the whole thing is 0.5 s (fade, magazine, rounds together). Calm: one 120 ms
  fade. Browsers hold audio until the first gesture, so a cold load is silent; nothing depends on it.

- `void DeploySequence()`, called by `Deploy` **after** its synchronous `Ui.Fullscreen()` line
  (the browser gesture rule), guarded so a second press does nothing.

| Time (ms) | Event |
|---|---|
| 0 | `shot` at pitch 0.9, vol 0.5; `squelch` at 0.3 after 60 ms. Round `translate` x to + panel width, 160 ms in-cubic. 60 ms amber radial flash at the feed lips |
| 0 to 450 | Casing, a 14 x 6 brass element on a top layer that outlives the menu: vx 220 u/s, vy -340, gravity 1400, spin 900 deg/s, fades over its last 100 ms; `uiCasing` at 420 |
| 120 | Pad `scale` y to 0.02 (140 ms), then x to 0 (100 ms) |
| 160 | Magazine drops off the bottom, 220 ms in-cubic |
| 380 | `game.StartRun()` |

  Calm, `Bench.Running` or `Game.Again`: call `StartRun` at once with no sequence.

`CameraRig.cs`: `public void Glide(Vector3 p, float dist, float seconds)` lerps position and
distance from their current values with `Ease.OutCubic` in unscaled time, then behaves as `Focus`.
`Game.StartRun`: where it calls `rig.Focus(...)`, use `rig.Glide(..., 0.9f)` when
`!Bench.Running && !Intro.Wanted && !Ui.Calm` and the run was started from the visible title
(a `bool fromTitle` set by `DeploySequence`); otherwise `Focus` as today.

`Hud.cs` `OnStateChanged`: skip the `Pulse(fade)` when `DeploySequence` owns the change. Pause in:
magazine from the left 200 ms, pad 160 ms. Resume: 120 ms out, then the state change.

Delete the old `.menu-item` / `.menu-body` rules from `Hud.uss`.

WebGL cost: painter meshes rebuild only inside the 120 to 420 ms windows. No allocation per frame;
coroutines allocate when a tween starts.

**Editor check:** Stop and start Play: the entrance runs once at full length, and a click during
it jumps to the finished title. Arrow down through the rail: each round pushes out as the last
re-seats, the pad heading scrambles in. Press DEPLOY: round fires, casing arcs, the pad folds, the
camera glides to the post and the HUD is live within half a second; press it twice fast: only one
run starts. Pause and resume during a run and during an AC-130 sortie: both animate and nothing
is left on screen. START AGAIN shows a bar shrinking over 3 s. Motion REDUCED: everything works
with fades only. Draft screen (time scale 0) still opens and closes normally.

### Stage 3. The live cordon behind the menu (1 day)

`Game.Title.cs`
```
int titleWalkers;            // how many were asked for
float titleSpawn;            // spawn timer
void TitleTick(float dt)
```
- Called from `Game.Update` before the `Playing` early-out:
  `if (state == GameState.Title && !WebWarm.Busy && !Bench.On && !Bench.Running) TitleTick(Mathf.Min(Time.deltaTime, 0.05f));`
- Target count: **220** desktop, **140** when `web`, **70** when `Ui.Touch` or the quality step is
  4 or more.
- Wrap the whole body: `var keep = Random.state; ... Random.state = keep;` so the run sees the
  same `UnityEngine.Random` stream as today.
- Spawn at most 6 per frame with `horde.SpawnSleeper(x, z, 60)` in clusters of 4 to 10 on open
  street cells 60 to 200 m from the post (the same open-cell test `SeedCity` uses), biased to the
  half of the map the camera faces.
- Each frame: `noise.Clear(); horde.SleepAll(); horde.Tick(dt);`. `SleepAll` every frame is the
  belt and braces: nothing can wake and walk on the post. Units do not tick, nobody shoots, so no
  damage, supply, ledger, announcer or coach guards are needed.
- `StartRun`, first lines after the state guard: `if (titleWalkers > 0) { horde.Reset(); titleWalkers = 0; }`.
  The `Game.Again` path never ran `TitleTick`, so it is untouched.

`CameraRig.cs` drift branch: distance 78 on wide (95 stays on compact). `driftCenter` is shifted
14 m (tune) so the post sits at about 62% of screen width on wide, clear of the rail; centred on
compact. Add a yaw sway of +/- 8 degrees on a 40 s sine. `Ui.Calm`: camera holds still.

Sound: add `public static float WorldGain = 1f` in `Sfx`, multiplied into the world `Play` path;
0.3 at the title, 1 from `StartRun`. (The horde's own groans are the only world sound here.)

WebGL cost: no extra camera, no render texture; the scene is already drawn at the title. About 3
to 6 instanced draws and a horde tick for 70 to 220 bodies against a live cap in the thousands.

**Editor check:** At the title, infected are visibly shuffling in the streets within 3 s, none
approach the post after two minutes, and the post takes no damage. Start a run: the streets are
reset and the run's sleepers appear as before. Run `Bench` with a fixed seed, plan dump and wave
table, before and after this stage: output is identical. PLAY AGAIN from the report still skips
the title. With the Game view at 812x375 and touch on, the title holds its frame rate (check with
`Probe.cs`).

### Stage 4. After-action report (1 day)

`Game.cs` `End`: `bestBefore = Meta.BestWave;` on the line before `earned = Meta.Award(this);`
(new `public int bestBefore`).

`Hud.Menus.cs` `BuildEnd` builds, on a full-width `Tablet`: a stamp label (`fk-stamp`, Anton),
five stat tiles (`WAVES`, `DOWN`, `LOST`, `TIME`, `COMMENDATIONS`; number in Oswald, label in ice),
a casing row, a `NEW BEST` ribbon, the cards-taken line as chips, a collapsed row
`SUPPLY LEDGER >` that expands a `Slide` holding `game.ledger.Summary()` plus `BANKED` and
`CITY SEED`, and two rounds: `REDEPLOY` (`.go`) and `ARMOURY AND TITLE`.

`ShowEnd` sets the final values, then starts `Hud.Front.cs` `IEnumerator Report(bool won)`
(unscaled time), replacing the `OutBack` scale pop:

| Time (s) | Event |
|---|---|
| 0.00 | Existing `Pulse(flash)`; scrim to 0.84 over 300 ms |
| 0.25 | Stamp `CORDON HELD` (amber) / `CORDON LOST` (red): scale 2.4 to 1, rotate -7 to -3 degrees, opacity 0 to 1, 160 ms in-cubic |
| 0.41 | Impact: root shakes 6 units decaying over 140 ms; an outline ring 1 to 1.25 fading in 200 ms; `place` at pitch 0.7, vol 0.6 |
| 0.55 | Stat tiles, 110 ms stagger: each `fk-up` in 140 ms; its number `UiFx.CountUp` over 500 ms out-cubic; `click` at vol 0.15 no closer than 45 ms apart, pitch 1.0 to 1.5 |
| 1.25 | `min(earned, 12)` brass casings drop into the row, 40 ms stagger, each with `uiCasing`; the purse figure rolls old to new |
| 1.80 | `NEW BEST` ribbon (240 ms out-back) if `wave - 1 > bestBefore`; chips; ledger row |
| 1.90 | The two rounds chamber; selection lands on REDEPLOY |

- The first input before 1.9 s only completes the sequence. Activation is ignored for 250 ms after.
- Calm: everything at its final state at once, stamp without motion.
- Compact: tiles in one row at 30-unit numerals (5 x 132 fits the pad), chips and ledger inside
  one `Slide`, rounds pinned bottom right inside the safe area, 46 high.

`UiFx.CountUp(Label l, int to, int ms, Action tick)` formats with the label's fixed width so
digits do not jitter.

**Editor check:** Lose a run: the stamp slams, numbers count with rising ticks, casings drop, and
the two rounds appear last. Mash a key during the count: the report completes but does not
redeploy. Beat your best wave: `NEW BEST` shows; do worse: it does not. Open `SUPPLY LEDGER`: the
text matches what the old end screen printed. REDEPLOY and ARMOURY AND TITLE both work. At
812x375 nothing sits under the home bar.

### Stage 5. Keyboard, gamepad and focus (1.5 days)

`Hud.Front.cs` `static class MenuInput` merges `Keyboard.current` and `Gamepad.current`:
- Up / down: arrows, W / S, d-pad, left stick past 0.5. Repeat after 350 ms, then every 140 ms.
- Confirm: Enter, numpad Enter, Space, pad South. Back: Esc, Backspace, pad East.
- Previous / next round from inside a page: Q / E, shoulder buttons.
- Pad Start toggles pause in play (beside the existing Esc handling in `RtsController`; make sure
  Back on the pause rail and that handler do not both fire in one frame).

`UpdateMenus` is rewritten on it with two levels:
- **Rail**: up / down moves between rounds; pages still open as passed.
- **Page**: Right or Confirm on a round with a page moves focus into the pad; Left or Back
  returns to the rail. Confirm on DEPLOY deploys. Back on the pause rail resumes.
- This replaces today's left / right stepping of the list.

`Menu` gains `List<Btn>[] focus`, filled by `Choice`, `Upgrades()` and the pad buttons. Inside a
page a move goes to the nearest registered button in the pressed direction by `worldBound` centre
(dot product above 0.5, then least distance). `Slide` gains `public void Reveal(VisualElement e)`
to scroll the focused button into view.

`Ui.cs`: root class `keys` while the last input was keys or pad (cleared by pointer movement, the
way `touch` is tracked). Focus ring: `Brackets` in amber plus a 2.4 line, only under `.keys`.

Hint bar (wide only, hidden on touch), switching by last device:
`ARROWS select   ENTER confirm   ESC back` or `D-PAD select   A confirm   B back`. Pad hints only
after a pad input has actually been read; letters, not glyph pictures.

**Editor check:** Unplug the mouse in your head: reach every round, every perk, every setting and
REDEPLOY with arrows, Enter and Esc alone; the focused control always shows amber brackets and
scrolls into view. Repeat with a gamepad. Move the mouse: the brackets vanish. Esc on the pause
rail resumes once, not twice. In play, WASD and the game's own keys behave exactly as before.

### Stage 6. Mission page and contact brackets (1 day)

`Game.cs`
```
public enum RunMode { Cordon, Overwatch }
public static RunMode Mode;      // static like Again, survives the reload; PlayerPrefs "mode"
public static bool OverwatchReady;   // false until the standalone gunner mode is built
```

`Hud.Front.cs`
- `class ModeCard { public string key, name, line; public string[] facts; public Func<bool> ready; public Func<string> record; }`
  and a list: `CORDON` (always ready; record = best wave) and `OVERWATCH` (ready =
  `Game.OverwatchReady`; "You are the gun overhead. Keep them off the post.").
- A card whose `ready` is false is **not drawn** in a build (no promises on screen). In the Editor
  it draws as `CHANNEL OFFLINE` so the two-card layout can be tested.
- `MissionPage()`: one ready card = the stage 1 dossier. Two = a row of cards, 380 x 300 wide,
  250 x 190 compact (a horizontal `Slide` if they do not fit). Card art is a painter2D pictogram
  (cordon ring; reticle), no textures. The selected card gets four brackets that snap in
  (`arm` 0 to 14, 140 ms out-back). Selecting sets `Game.Mode`, saves the pref and relabels the
  rail round `DEPLOY / CORDON` or `DEPLOY / OVERWATCH`.
- `Game.StartRun` gets one branch at the top for `Mode == Overwatch`; its body belongs to the
  gunner-mode spec. The contract is only: it leaves `state = Playing`, calls
  `hud.OnStateChanged()`, and finishes through `End(won)` so the report is shared.

Contact brackets (`ContactTick`, title only, a non-picking layer between the city and the kit):
- Every 0.5 s pick up to **5** (3 compact) on-screen sleepers at least 120 screen px apart and
  outside the rail and pad rectangles.
- Each is a 46 x 46 ice `Brackets` moved with `style.translate` from
  `cam.WorldToScreenPoint` to panel units, plus one ice label:
  `CONTACT 07 / 143 M / DORMANT` (range to the post).
- Lock on in 180 ms (scale 1.6 to 1, opacity 0 to 1); drop after 4 to 7 s.
- Off when Motion is reduced only in its lock-on animation, not in its presence.

WebGL cost: at most five transforms and five labels updated at 2 Hz for text, per frame for position.

**Editor check:** With `OverwatchReady` false the DEPLOY page is the single dossier and the rail
reads `DEPLOY`. Force it true in the Editor: two cards show, selecting one moves the brackets and
relabels the round, and the choice survives leaving Play and returning. At the title, ice
brackets lock onto infected, follow them, never overlap the rail or the pad, and vanish on DEPLOY.

### Stage 7. Phone and browser pass (1 day)

- Safe areas with 46 / 46 / 0 / 21 insets through `Ui.TestDpr` / `Ui.TestTouch`; Interface size
  LARGE on compact (rail scrolls) and on 1366x768 (pad does not overflow).
- WebGL build measured with `Probe.cs` on a desktop and one phone: the title frame must be no
  slower than an idle gameplay frame at the same resolution. If it is, drop the phone walker
  count to 40 and the bracket count to 2.
- Check that USS transitions and `schedule` run while `Time.timeScale` is 0 (draft open, paused).
- Tune: `WorldGain`, the camera offset, the push-out distance, sound volumes.
- Test matrix: 812x375 touch, 1366x768 LARGE, 1920x1080, 2560x1440; keyboard only; pad only;
  Motion REDUCED; Graphics LOW; `Game.Again`; first run with the opening film; `Bench`.

**Editor check:** Every row of the matrix passes with no clipped text, no control under a notch or
home bar, no console errors, and identical `Bench` output to the start of stage 3.

---

## 7. Accessibility

- All text sits on the 0.93 panel fill or a strip. Check the bone, dim and dark-on-amber pairs
  with a contrast tool during stage 1 (targets: body 7:1, labels 4.5:1, focus indicator 3:1
  against both panel and city).
- `Motion: REDUCED` / `.calm`: transitions become 100 ms opacity; no overshoot, shake, casing,
  decode, count-up or camera sway. The stamp simply appears. Infected still walk: that is
  content, not interface motion.
- Nothing flashes more than once per transition; the deploy flash is 60 ms and small.
- Interface size (existing) scales everything; all sizes here are units.
- Sound is never the only signal.

## 8. Cost summary

| | Cost |
|---|---|
| Interface | 6 to 10 extra batches while a menu is open; none in play |
| Memory | No render textures, no new fonts, no new textures; four short baked clips |
| Garbage | None per frame at rest; strings during a decode or count-up (under 0.6 s each) |
| Background | 70 to 220 instanced sleepers and one horde tick; no extra camera or pass |
| Shaders | None new; nothing to add to `WebWarm` |

## 9. Risks

1. **Title horde tick.** `ZombieHorde.Tick` was written for a running game. `SleepAll` every title
   frame, the `Random.state` save and restore, the `Bench` skip and `horde.Reset()` before
   `SeedCity` are the guards. If the dozing branch reads state that is unset at the title, the
   fallback is a `TickDozing(dt)` that runs only the wander and animation code. The fixed-seed
   `Bench` comparison in stage 3 is the gate.
2. **Transitions pop** if a class is toggled in the frame an element is created or shown. All
   shows go through `UiFx.Reveal`.
3. **Focus rewrite** changes left / right on the rail and adds a second Esc consumer. Stage 5's
   check covers it.
4. **Deploy delay.** 380 ms is the ceiling. If the opening film or the phone full-screen request
   adds a hitch, cut the pad collapse first.
5. **Label length.** Round labels are fixed width (340 / 214); `FIELD MANUAL` and
   `QUIT TO TITLE` must fit at LARGE on compact, or the font steps down 2.
6. **Merge conflicts** with the agent editing `Hud*.cs`, `Game.cs`, `Sfx.cs`. New files carry the
   bulk; land stage 0 first.

## 10. Later, same kit (not in this build)

In-game panels adopt the tokens: deck cards as ammo tins, banners as stencil stamps, toasts as
radio slips, the draft as three rounds laid on the pad, and the gunner screen's labels in ice.

## 11. Deferred until the standalone gunner mode exists

Selecting the OVERWATCH card flips the backdrop to the high thermal orbit so the menu sells the
mode: extract `static void Spectre.Grade(Game g, bool on)` from `Spectre.Begin` / `End`
(saturation, exposure, `_HordeThermal`, `fogScale`), set the drift to distance 210 with a faster
orbit, cover the swap with a 250 ms dip on `fade`, debounce 250 ms, and call `Grade(false)` in one
guarded place at the top of `StartRun`. It is held back because `Spectre.cs` is being edited now,
because it adds a writer to the Volume profile, and because the owner has not yet decided on the
mode.
