# GUNSHIP: the standalone AC-130 gunner mode (build spec)

Status: design, 2026-12-07. Nothing in this document has been built or run. Line numbers and
signatures were read from the working tree on branch `ui-touch-rework` and will drift; items
marked (verify) were not confirmed in code. Every number is a first value to tune in stage 8.

All code paths are under `Assets/Scripts/` unless stated.

Names (GUNSHIP, callsign "Lantern", medal names, card names) are this game's own
placeholders. The mode uses genre conventions only (orbiting gunship, thermal sight, three
calibres). Do not reference the art, audio, names, missions or screen layout of any existing
gunship game while building it.

---

## 0. Decision

Three proposals were scored 1 to 5.

| Criterion | P1 TOP COVER (12-sortie campaign) | P2 GUNSHIP (endless score-attack) | P3 WARDEN ORBIT (feel-first endless + hangar) |
|---|---|---|---|
| Fun and replayability | 4 | 5 | 4 |
| Clarity for a first-time player | 4 | 4 | 5 |
| Visual wow, 2026 terms | 3 | 4 | 5 |
| Buildability in the existing code | 2 | 5 | 4 |
| WebGL and phone cost | 4 | 5 | 4 |
| Originality | 4 | 4 | 4 |
| Total | 21 | 27 | 26 |

**Winner: P2, GUNSHIP.** It keeps the player in the seat the owner already enjoys, reuses the
wave director, HQ and starting troops exactly as built, needs no new actors, and its chain
multiplier plus rearm strip give a reason to fly again. P1 scored lowest on buildability: hiding
the HQ, convoy pathing and twelve authored sorties are each a risk on their own.

**Grafted from P3 (the feel layer, which P2 was thin on):**
- `Game.Hitch` and one `slow` factor inside `Pace()`, with P3's three-row hit-stop table.
- Shake in fractions of the frame, multiplied by `fov`, so the 4 degree lens is steady.
- Impact white-out, debris cards, second shock ring, kill feed, 28 px minimum reticle on touch.
- One-line goal ("KEEP THEM OFF THE POST") and the never-blocking coach chips.
- Noise as the price of the big gun, shown on screen (the rule already exists in `Fx.Explosion`).
- Sight filters as cosmetic unlocks.

**Grafted from P1:**
- Zoom toward the cursor, and pan speed that follows the lens.
- World markers that clamp to the screen edge with an arrow and range (used for the post and gates).
- Three-medal debrief stamps.
- The crash-site hold, reduced to an optional in-run event (stage 9), not a campaign.
- `Bench` flag so the bench gunner can fly the mode headless.

**Cut:**
- The 12-sortie campaign, districts, star gates, convoy escort and rooftop evacuation (content
  cost, HQ coupling, unit pathing risk). Revisit only after stage 8 ships.
- Permanent power progression (P3 Hangar airframe ranks, P1 star upgrades). It would break the
  equal-conditions daily. Only cosmetics persist.
- Six reticles, the second crew voice, the callsign steppers, `COPY RESULT` and its jslib hook.
- The gun arc around FIRE on phones (accidental swaps); a bottom row is used instead.
- Ground-troop kills scoring at the player's multiplier (they score at x1).
- Any server leaderboard. `Orbit.Record()` keeps the row ready for one.

---

## 1. The mode in one page

- Title menu: `PLAY` (the RTS, unchanged), then `GUNSHIP`. Its page shows best score,
  today's daily best, the local top 10, and two buttons: `FLY` and `DAILY <date>`.
- A 0.9 s sensor boot, then the player is the gunner for the whole run. The command post, the
  eight riflemen and the Humvee that `Game.Awake` already builds (lines 150-151) fight on their
  own. There is no building, buying of units, supply or station timer.
- Goal, shown once: **KEEP THEM OFF THE POST.** The post's health is the only lose condition.
- Every kill scores. Shell kills are multiplied by the chain (x1 to x10). Hitting your own
  troops drops the chain two tiers.
- Loud guns wake the sleeping city. The 25 mm is silent; a 40 mm or 105 mm shell wakes sleepers
  around the impact. That is the standing choice: quiet and slow, or loud and crowded.
- Between waves a rearm strip of three cards is open for 12 s. The game does not pause.
- Every fifth wave is a SURGE.
- The post falls, the picture breaks up ("SIGNAL LOST"), the debrief counts up the score.
- Target run length: first run dies at wave 6 to 8 in 7 to 10 minutes; a good run reaches wave
  15 to 20 in 20 to 30 minutes.

Screen identity: the existing white-hot sensor picture, exactly one accent colour
(amber `rgb(255, 176, 32)`, USS variable `--ob-amber`) for score and chain, and red only for
post damage and friendly fire.

---

## 2. Rules and numbers

### 2.1 Score (per kill)

| Kind (`ZombieHorde.sort`) | Points |
|---|---|
| Plain | 10 |
| Armoured | 20 |
| Thrower | 30 |
| Bloater | 40 |
| Screamer | 60 |
| Brute | 250 |

- A kill made by a shell (inside `Spectre.Land`) scores `points * mult`.
- Any other kill (troops, burn, bloater pop) scores `points * 1`.
- `score` only rises, except the friendly-hit penalty. `credit` rises by the same amounts and is
  what the rearm strip spends. Buying never lowers `score`.

### 2.2 Chain

- `heat` = shell kills in the current chain.
- Tier thresholds `{0, 8, 20, 40, 70, 110, 160, 220, 300, 400}` give x1 to x10.
- Grace: 2.5 s after the last shell kill (`Orbit.grace`). After grace, one tier is lost every
  0.8 s (heat snaps to the lower tier's threshold). It never falls to zero in one step.
- Friendly hit (a living, non-air, non-roof unit inside `radius * 0.8` of a landed shell, the
  test `Land` already runs for `hurt`): minus two tiers, minus 500 score, subtitle "Check fire!".
  At most one penalty per shell. With `up.safe`, no penalty.
- At x10 a "MAX 00:14" counter runs. Longest MAX time is a debrief stat.

### 2.3 Shell medals (one round, n kills; bonus times mult)

| n | Name | Bonus |
|---|---|---|
| 6+ | CLUSTER | 100 |
| 12+ | SWEEP | 300 |
| 25+ | BLOCK CLEARED | 800 |
| 40+ | STREET SILENCED | 2000 |

### 2.4 Wave clear

`500 * wave * post01` plus `250 * wave` if no friendly was hit that wave. SURGE waves pay double.
Sending the next wave early pays `100 * secondsSkipped * wave`.

### 2.5 Waves (Orbit only)

- Size: `Orbit.WaveSize(w) = 250 + 150*w + 12*w*w`, times 1.6 when `w % 5 == 0` (SURGE).
  w1 412, w3 808, w5 2080, w10 4720, w15 5200, w20 8050. The web live cap (2600) throttles
  spawning in `TickWaves`, so late waves become long pressure, not a frame-rate problem.
- Health: existing `PlainHealth(w)` (30 + 5w + 0.4w^2). The 25 mm (150 damage) needs two hits
  from about wave 12 and three from about wave 22. That is the endless curve.
- Speed: `Orbit.SpeedMul(w) = min(1.6, 1 + 0.03 * max(0, w - 8))`.
- Shares: existing `RunnerShare`, `BruteShare`.
- Sides: NORTH from wave 1, +EAST wave 2, +WEST wave 3, +SOUTH wave 4.
- Twists: existing deck without `Twist.Fog`; SURGE waves force `Twist.Brutes`.
- Break between waves: 12 s. First wave arrives at 17 s on the first run, 5 s after that.

### 2.6 The post

- `hq.maxHp = hq.hp = 6000`, no regeneration.
- Under 30%: vignette pulses 0.36 to 0.50 at 2 Hz, `sfx.alert` every 4 s, line `orbit_low` once.

### 2.7 Noise

Already in code: `Fx.Explosion` calls `game.Noise(p, 55 + radius * 9)` (Fx.cs:307), and the
25 mm uses `Fx.Spark`, which makes none. Orbit only adds the readout:
- `Game.Noise` (Game.Director.cs:261) counts the sleepers it wakes into a new
  `public int wokenByNoise` (verify the wake loop exposes a count).
- When one shell wakes 10 or more, the kill feed shows `+38 AWAKE` in red and the `WOKEN` readout
  flashes for 0.4 s. First time in a run: subtitle "That woke the block."

### 2.8 Rearm cards

Three offers per break, drawn with `Rng.For(Rng.DraftStream, wave, 7)` (same offers for everyone
on a daily seed). Price = base * 1.8^rank. Several purchases are allowed. Reroll costs
`1000 * wave`. A SURGE clear adds one free rare card as a fourth slot.

| Card | Effect | Base | Max |
|---|---|---|---|
| Hot Barrels | 25 mm rate x0.83 | 4,000 | 4 |
| Dense Core | 25 mm damage and radius x1.3 (`up.slug25`) | 6,000 | 4 |
| Belt Feed | 25 mm clip +60, reload x0.85 | 4,000 | 3 |
| Twin Forty | 40 mm clip x1.5, rate / sqrt(1.5) (`up.bofors`) | 7,000 | 3 |
| Airburst Forty | 40 mm radius x1.25 | 7,000 | 3 |
| Autoloader | 105 mm reload x0.7 (`up.autoload`) | 9,000 | 3 |
| Heavy Shell | 105 mm radius x1.2, damage x1.4 | 9,000 | 3 |
| Quiet Charge | noise radius of own shells x0.6 | 6,000 | 2 |
| Long Fuse | chain grace +0.5 s (to 4.0) | 8,000 | 3 |
| Fresh Squad | 4 riflemen at the post (`SpawnUnit`) | 2,000 * wave | none |
| Field Repair | post +25% | 2,500 * wave | none |
| IFF Fuzing (rare) | `up.safe = true` | 30,000 | 1 |
| Second Gunner (rare) | guns not selected reload 2x faster | 25,000 | 1 |
| Incendiary 105 (rare) | 105 burns 6 s (`DamageRadius` `burnTime`) | 25,000 | 1 |

---

## 3. Screen layout

Units are UI Toolkit panel units. At 1920x1080 they are pixels (verify the non-compact
`Ui.Scale`). At 812x375 (`.compact .touch`) the panel is about 845x390 (verify `Ui.Scale` 0.96).
All new USS goes in one appended block at the end of `Assets/Resources/UI/Hud.uss`, every class
prefixed `ob-`, so it does not collide with the touch rework. The sight root gets class `orbit`
while the mode runs; existing `sp-*` rules are only overridden under `.orbit`.

| Element | USS class | 1920x1080 (mouse) | 812x375 (touch) |
|---|---|---|---|
| Heading tape | `sp-tape` (existing) | top 22 | top 8 |
| Wave line `WAVE 07 . RUNNERS . 1,240 LEFT` | `ob-wave` | centre, top 64, 18 px | centre, top 30, 13 px |
| Post bar, 20 segments, label `POST 82%` | `ob-post`, `ob-post-seg`, `ob-post-seg.lost` | left 52, top 72, 240x10 | left 16, top 12, 150x8 |
| `WHT HOT` mode label | `sp-mode` (existing) | left 52, top 42 | hidden (`.orbit.compact .sp-mode`) |
| Score | `ob-score` | right 52, top 30, 44 px tabular | right 16, top 8, 26 px |
| Pace `+3,200 VS BEST` | `ob-pace`, `ob-pace.ahead` | under score, 16 px | under score, 12 px |
| Credit | `ob-credit` | under pace, 18 px | only on the rearm strip |
| Chain | `ob-chain`, `ob-chain-n`, `ob-chain.max`, `ob-chain.warn` | dial: 104 ring, bottom centre, bottom 96, numeral 46 px | pill: under pace, right 16, top 52, numeral 22 px over a 90x3 drain bar |
| Medal text | `ob-medal` | above the dial, 22 px | centre, top 48, 15 px |
| Kill feed | `ob-feed`, `ob-feed-line`, `ob-feed-line.bad` | right 52, top 190, 360 wide, 4 lines, 18 px | right 16, top 128, 200 wide, 2 lines, 12 px |
| `HOT/COLD`, `PAUSE` | `sp-tools` (existing) | right 52, top 136, 44 high | right 16, top 78, 44x44 each |
| Zoom rail | `sp-zoom` (existing) + `ob-zoom-btn`, `ob-zoom-x`, `ob-zoom-tick`, `ob-zoom-hint` | left 52, top 30%, height 34%; `+` and `-` 36x36 at the ends; readout 13 px beside the marker | left 16, top 84, 44 wide: `+` 44x44, track 124, `-` 44x44 (ends at 296) |
| Guns | `sp-guns`, `sp-gun` (existing) | left 52, bottom 44, stack of 250x52 (as now) | row: `.orbit.compact .sp-guns { flex-direction: row; left: 16px; bottom: 12px; }`, three 104x48, 6 gap (x 16 to 340) |
| FIRE | `sp-fire` (existing) | hidden | circle 110, right 22, bottom 20 (as now) |
| Subtitle | `sp-voice` (existing) | bottom 46 | bottom 20, left 350, right 175 (x 350 to 670), 15 px |
| Woken readout `WOKEN 124` | `ob-woken`, `ob-woken.flash` | right 52, bottom 150, 15 px | hidden; the feed line carries it |
| Data block, key help, frame brackets | existing | as now | hidden (existing compact rules) |
| Rearm strip | `ob-shop`, `ob-card`, `ob-card.cant`, `ob-card.sold`, `ob-reroll`, `ob-send`, `ob-shop-rule` | three cards 300x120 centred at top 110, 16 gap; reroll 120x120; `SEND THEM` 120x44 under it; 4 px countdown rule | three cards 170x78 centred at top 46, 8 gap (526 wide); reroll 64x78; `SEND` 64x44 |
| Edge markers (post, gates, event) | uGUI in Spectre's canvas | 28 px chevron + 14 px range text | 22 px chevron + 11 px text |
| Coach chip | `ob-chip` | 26 px, centre, bottom 150 | 20 px, centre, top 96 |
| Wave card | `ob-card-wave`, `ob-card-wave.surge` | centre, top 30%, 40 px (80 px surge) | centre, top 28%, 24 px (40 px surge) |

Phone thumbs: the left thumb drags the picture (existing `Fingers`), two fingers pinch, the right
thumb holds FIRE. Every tap target is at least 44 units. Safe insets come from the existing
`RelayoutSight`. The chain dial is replaced by the pill on phones because the subtitle owns the
bottom centre there.

---

## 4. Build stages

Rule for every stage: with `mode == Mode.Cordon` every changed line must behave as today.
After each stage, run one RTS bench on a fixed seed and compare the run log with the log taken
before stage 1. New code lives in `Orbit.cs` and `Hud.Orbit.cs` (a `partial class Hud`);
edits to shared files are small guarded branches. Merge after the touch rework lands, or
rebase stage by stage; `Spectre.cs`, `Hud.Menus.cs`, `Hud.cs`, `Hud.uss`, `Game.cs` and
`Sfx.cs` are being edited on this branch now.

### Stage 1: the mode exists (1 day)

A run that starts from the title, stays in the sight until the post falls, and returns to the title.

`Game.cs`
- Add `public enum Mode { Cordon, Orbit }`, `public static Mode nextMode;`,
  `public static bool nextDaily;`, `public Mode mode;`, `public bool daily;`, `public Orbit orbit;`.
- `Awake`, beside `nextSeed` (line 114): `mode = nextMode; nextMode = Mode.Cordon; daily = nextDaily; nextDaily = false;`.
- `Awake` line 160: `if (Again && !Bench.Running) { Again = false; if (mode == Mode.Orbit) StartOrbit(); else StartRun(); }`.
- New `public void StartOrbit()`, modelled on `StartRun` (line 353):
  - `if (state != GameState.Title || WebWarm.Busy) return;`
  - `mode = Mode.Orbit; state = GameState.Playing; OpenLedger();` No `Meta.Apply`, no `Intro.Play`.
  - `runLog.Add("orbit seed=" + seed + ...)`, `hq.maxHp = hq.hp = 6000f` (verify field names),
    `rig.drift = false; ctrl.Cancel(); SetSpeed(1f);`
  - `PlanWave(); if (!Bench.On) SeedCity();`
  - `orbit = Child<Orbit>("Orbit"); orbit.Init(this);` (or `new GameObject().AddComponent`).
  - `spectre = Spectre.Call(this, hq.pos, true);` No `Spend`, no cooldown.
  - `waveTimer = 5f; hud.OnStateChanged();`
- `End(bool won)` (line 392), first line: `if (mode == Mode.Orbit) { orbit.Fallen(); return; }`.
- New `public void EndOrbit()`: `state = GameState.Ended; slow = 1f; Pace(); rig.inputEnabled = false;`
  close the ledger as `End` does, then `hud.ShowOrbitEnd()`.
- `SpectreOver()` (line 603): `if (mode == Mode.Orbit) return;` at the top.

`Spectre.cs`
- `public static Spectre Call(Game g, Vector3 at, bool endless = false)`; field `bool endless`,
  set before `Begin()`.
- `Begin`: `stay = endless ? float.PositiveInfinity : up.station;`. The drone volume line (270)
  uses `(stay - t)`; with infinity it clamps to 1, which is wanted.
- `Work` line 300: `if (!endless && t > stay) { End(); return; }`.
- Esc in `Work`: endless calls `game.TogglePause()` (verify where Esc is read).
- `LateUpdate` line 265: `if (game.state == GameState.Ended && !endless) { End(); return; }`.
  In Orbit the sight keeps orbiting behind the debrief and is torn down by the scene reload
  (`OnDestroy` already calls `Restore`). `End()` is never called in Orbit.

`Orbit.cs` (new): `Init(Game)`, `Fallen()` (stage 1: calls `game.EndOrbit()` at once; guard
re-entry with a `bool down`).

`Hud.Orbit.cs` (new, `partial class Hud`): `OrbitPage()` returning a page with one `FLY` button
that calls `game.StartOrbit()`; `ShowOrbitEnd()` showing a plain panel with `FLY AGAIN`
(`Game.nextMode = Game.Mode.Orbit; Game.Again = true; StartCoroutine(FadeThen(game.Restart))`)
and `TITLE` (`game.Restart`).

`Hud.Menus.cs` `BuildTitle` (line 271): after PLAY add
`Item(titleMenu, "GUNSHIP", "", null, OrbitPage());`. The indices passed to `OpenPage` on
line 276 shift by one: update them. If the title-menu redesign has landed, add the item in its
new list instead; the page content is unchanged.

`Hud.cs` `OnStateChanged`: when `game.mode == Mode.Orbit` never show `endRoot` or the play HUD.

Editor check: Play, title, GUNSHIP, FLY. The thermal sight comes up with no station timer
running out; waves arrive; Esc pauses and resumes; let the post die (or damage it from a debug
key) and the plain end panel appears with the sight still turning behind it; FLY AGAIN starts a
new run; TITLE returns to the menu; then PLAY starts a normal RTS run and calling the AC-130
there still ends after its station time.

### Stage 2: score, chain, post bar (2 days)

`ZombieHorde.cs`: in `Kill` (line 325) pass `sort[i]` on: `game.OnZombieKilled(x, z, fromWave, sort[i])`
(verify the existing call). Check that a brute's `sort` is `Brute`; if `SpawnZombie` passes Plain
with a large body, treat `size[i] > 1.3f` as Brute here.

`Game.cs`: `OnZombieKilled(float x, float z, bool fromWave, int what = 0)` (line 973);
add `if (orbit != null) orbit.Kill(what);`.

`Spectre.cs` `Land` (line 465):
- Before the damage calls: `if (game.orbit != null) game.orbit.ShellOpen();`.
- After the friendly count, replacing the local chain block when `endless`:
  `game.orbit.ShellClose(r.to, System.Array.IndexOf(guns, g), friendlyHitsThisShell);`
  (count friendlies into a local, then add it to `hurt`).
- When `endless`, `chainText` stays empty; Orbit owns the chain.

`Orbit.cs`
- Fields: `long score, credit; int heat, mult, bestMult, bestShell, friendly; float graceT, drainT, maxT, maxBest; readonly int[] byKind = new int[6], shellKinds = new int[6]; bool shell;`
- `Kill(int what)`: `int p = Points[what] * (shell ? mult : 1); score += p; credit += p; byKind[what]++; if (shell) { shellKinds[what]++; shellN++; shellPts += p; }`.
- `ShellOpen()`: `shell = true;` clear the shell counters.
- `ShellClose(Vector3 at, int gun, int friends)`: `shell = false;` add `shellN` to `heat`,
  recompute `mult`, reset `graceT`, award the medal from 2.3, apply the friendly penalty from 2.2,
  push a popup and a feed line (stage 3), keep `bestShell`.
- `Tick(float real)` (called from `Game.Update` on unscaled time while `state == Playing`):
  grace and drain from 2.2, MAX timer, low-post alarm from 2.6.

`Hud.Menus.cs` `SightState` (line 506) gains:
`public bool endless; public long score, credit; public int mult, wave, left; public float heat01, grace01, post01; public string medal, waveText; public float medalA;`
`ShowSight` (line 516): `if (s.endless) { ShowOrbitSight(s); }` after the shared lines, and skip
the `STATION n s` text. `ShowOrbitSight` lives in `Hud.Orbit.cs`.

`Hud.Orbit.cs`: `BuildOrbitSight()` (called once from `BuildSight` when first needed) creates
`ob-post` with 20 `ob-post-seg` children, `ob-score`, `ob-credit`, `ob-chain`, `ob-medal`,
`ob-wave`. The dial is one `VisualElement` with `generateVisualContent` drawing a `Painter2D`
arc (as `Glyph` and `Plate` already do); call `MarkDirtyRepaint` only when `heat01` changes.
Displayed score chases the real one: `shown += (score - shown) * (1 - exp(-real * 12))`, label
set through `Ui.Set` at most 30 times a second.

`Spectre.cs` `Show`: fill the new fields from `game.orbit`, `game.hq.hp / game.hq.maxHp`,
`game.wave`, hostiles left (verify the director's counter name).

`Hud.uss`: add the `ob-*` rules for this stage from the table in section 3, both sizes, and the
`.orbit.compact .sp-guns` row.

Animation (UI Toolkit transforms, `Ease.Tween` / `Fx.OutBack`):
- Tier up: numeral scale 1 to 1.35 to 1 in 0.18 s, ring flashes amber 0.12 s.
- Last 0.8 s of grace: ring blinks at 8 Hz (`ob-chain.warn`).
- Tier lost: numeral drops 12 px and fades back in 0.25 s.
- At x10: `ob-chain.max`, frame brackets amber.
- Post segment lost: flickers three times in 0.3 s, then `ob-post-seg.lost`.
- Score gain of 1,000 or more: amber tint for 0.2 s.

Editor check: FLY; kills raise the score; a 105 into a crowd shows the multiplier climb and a
medal name; stop firing and the multiplier steps down one tier at a time after 2.5 s; fire on
the riflemen and it drops two tiers with "Check fire!"; the post bar loses segments as the post
is hit. Set the Game view to 812x375 with touch simulated: guns are a bottom row, the chain is a
pill under the score, nothing overlaps FIRE or the zoom rail.

### Stage 3: feel (1.5 days)

`Game.cs`
- `public float slow = 1f; float hitchHold, hitchEase, hitchFrom;`
- `Pace()` (line 495): `Time.timeScale = state != GameState.Playing ? 1f : Drafting ? 0f : speed * slow;`
- `public void Hitch(float scale, float hold, float ease)`: ignore if a deeper hitch is running;
  set `slow = scale`, timers, `Pace()`. In `Update`, on unscaled time: after `hold`, lerp `slow`
  back to 1 over `ease`, calling `Pace()` each frame; on pause or `EndOrbit`, `slow = 1`.
  Nothing else writes `Time.timeScale` for this.

Hit-stop, triggered in `Orbit.ShellClose` (Orbit only):

| Trigger | Scale | Hold | Ease back |
|---|---|---|---|
| 40 mm, 8+ kills | 0.05 | 0.05 s | 0.05 s |
| 105 mm, any impact | 0.05 | 0.07 s | 0.08 s |
| Any shell, 25+ kills | 0.30 | 0.90 s | 0.35 s, at most once per 6 s |

During the 25+ slow motion, `Sfx.Ui` and `Sfx.Play` multiply pitch by a new `public static float Slow`
(0.6, else 1). WebGL has no audio filters, so pitch only.

`Spectre.cs`, shake as a fraction of frame height (multiply by `fov` to get degrees), replacing
the fixed degrees in `Shoot` (kick 1.1 / 0.34 / 0.06), `Land` (0.9 / 0.25) and the idle sway.
Apply in both modes; at the opening lens (34 degrees) the new values are within about 10% of today's.

| Event | Fraction of frame height |
|---|---|
| Idle sway | 0.4% |
| 25 mm round | 0.15% |
| 40 mm fire / impact | 0.8% / 0.5% |
| 105 mm fire | 3.5% down, spring back at 6 Hz, damping 0.5 |
| 105 mm impact | 2.0% plus 0.6 degrees roll |

`Spectre.cs` `BuildSight` / `Show` (uGUI, Spectre's own canvas)
- White-out: one full-screen `RawImage`, alpha 0.35 on a 105 impact, 0.12 on a 40 mm, gone in 0.12 s.
- Sensor dip on a 105 or any 25+ shell: `postExposure` +0.35 then -0.4 within 0.05 s, back over
  0.5 s, on the `ColorAdjustments` override Spectre already owns.
- Hit marker: the existing four `hit` bars scale 1.0 to 1.8 with kills.
- Popups: pool of 16 TMP labels at the impact's screen point. `+1,240` rises 40 px in 0.7 s,
  scale 0.6 to 1 in 0.12 s `OutBack`, fades in the last 0.25 s. Only for shells worth 200 or
  more; 25 mm kills are batched into one popup per 0.25 s; at most 6 a second.
- Reticle arms at least 28 px long when `Ui.Touch`.
- Fall-of-shot: on firing the 40 mm or 105 mm, `game.fx.Ping(at)` at the aim point (verify `Ping`
  exists; otherwise a 0.5 m ring card that lives for the round's flight time).

`Fx.cs`: new `public void Debris(Vector3 p, int n, float speed)` using the existing `Card`
fields (`fall`, `drag`, `spin`, `floor`): dark chunks thrown 6 to 14 m, life 1.2 s, each ending
in one `Dust` puff. 105 mm: 14 chunks, and a second `ShockRing` at radius x2.4 after 0.08 s.
40 mm: 5 chunks. Halve the counts when `Game.web`. Called from `Spectre.Land` in both modes.

Kill feed (`Hud.Orbit.cs`, `ob-feed`): `Orbit.ShellClose` builds one line from `shellKinds`.
Lines live 2.2 s and slide in 12 px over 0.12 s. Examples: `105 MM  x34  BLOCK CLEARED  +5,100`,
`BRUTE DOWN  +250`, `40 MM  x9  +720`, and in red `FRIENDLY HIT  -500`.

Editor check: fire the 105 into a crowd: a short freeze, a white flash, debris and a second
ring, a rising score label, a feed line. A 25+ kill shell drops into slow motion while the sight
still pans at full speed. Pause during slow motion and resume: game speed is normal. Zoom to the
narrowest lens and fire the 25 mm: the picture does not jump off the target. Start an RTS run,
open an upgrade draft, and confirm the game still freezes and resumes as before.

### Stage 4: zoom (1 day)

All in `Spectre.cs` unless noted. Applies in both modes.
- `Narrow` 5 to 4; `Wide` stays 60 (15:1). If the 4 degree lens is twitchy on touch, go back to 5.
- New `public void ZoomBy(float factor, bool atCursor = false)`; every input path calls it.
  With `atCursor` (mouse wheel only): `look += (groundUnderCursor - look) * (1 - newFov / oldFov)`.
- Wheel: existing x0.85 / x1.18 (line 330), now through `ZoomBy(..., true)`.
- Keys `=`, `-`, numpad plus and minus, held: `ZoomBy(Mathf.Exp(-/+1.6f * real))` (full range in
  about 1.7 s). `Z` or middle mouse: snap between the selected gun's lens tick and the last wide
  lens, through the existing `fov` lerp.
- Touch: pinch as now (line 415). Double-tap on the picture is the same snap.
- Rail: `+` at the top end and `-` at the bottom (`ob-zoom-btn`), hold to zoom at the key rate
  (`hud.onZoom(float dir)` polled while pressed). Dragging the track sets
  `zoom = Narrow * Mathf.Pow(Wide / Narrow, y01)` (reuse `Ui.Slide`).
- Readout `6.8x` (`Opening / fov`) on the marker (`ob-zoom-x`), brighter for 0.8 s after a
  change; faint ticks at 1x, 2x, 4x (`ob-zoom-tick`); the gun-lens tick stays.
- Hint (`ob-zoom-hint`): `WHEEL  .  + / -` on mouse, a pinch glyph on touch; the rail's opacity
  pulses 0.5 to 1 at 1.5 Hz. It clears when zoom has changed by more than 15%;
  `PlayerPrefs "zoomed" = 1`.
- Pan speed already follows the lens (`30 + fov * 2.5`). Keep it; check the feel at 4 degrees.
- `Sfx`: `zoomTick` (stage 7) each time the lens crosses a third of a stop.

Editor check: wheel zooms toward the cursor, not the screen centre; holding `=` and `-` runs the
whole range; `Z` snaps in and back; the readout shows about 0.6x at the widest and 8.5x at the
narrowest; at 812x375 the `+` and `-` buttons and the track drag work and do not touch the gun
row; the hint disappears after the first real zoom and stays gone on the next run.

### Stage 5: waves for a gunner (1 day)

`Game.Director.cs`
- `WaveSizeOf` (line 50): `if (mode == Mode.Orbit) return Orbit.WaveSize(w);`.
- `PlanWave` line 108: in Orbit, `open = NORTH || (EAST && next >= 2) || (WEST && next >= 3) || (SOUTH && next >= 4)`.
- `PickTwist` (line 68): in Orbit skip `Twist.Fog`; return `Twist.Brutes` when `w % 5 == 0`.
- `BeginWave` (line 147): in Orbit call `orbit.WaveCard(wave, twist, toSpawn)` in place of `hud.Banner`.
- `EndWave` (line 169): in Orbit skip `OweOffer`, the banner and `StartRescue`; call
  `orbit.WaveCleared()`; `waveTimer = 12f`.
- `SpawnZombie`: in Orbit multiply speed by `Orbit.SpeedMul(wave)`.
- `Noise` (line 261): count sleepers woken into `wokenByNoise`.

`Orbit.cs`: `static int WaveSize(int w)`, `static float SpeedMul(int w)`, `WaveCard`,
`WaveCleared` (wave-clear bonus from 2.4, opens the rearm window in stage 6), the woken readout
and feed line from 2.7.

Wave card (`ob-card-wave`): `WAVE 07 // RUNNERS` types at 40 characters a second over a rule
drawn left to right in 0.25 s, holds 1.6 s, wipes in 0.2 s, with the existing `sfx.horn`.
SURGE: amber, twice the size, line `orbit_surge`.

Edge markers (`Spectre.cs`, uGUI, pooled like `friend[]`, 6 of them):
- One always points at the post when it is off screen, with range in metres.
- One per gate with a pending or pouring push, with side and count (`N 420`), data from
  `game.pushes` / `game.gates` (verify names). Pulse 1 Hz while pending, solid while pouring,
  gone at `p.left == 0`.
- Cost: at most 6 `WorldToScreenPoint` calls a frame.

Web: in Orbit when `Game.web`, set `horde.shadows = false` (the field exists). From 270 m in
thermal the crowd's shadows cannot be seen.

Editor check: wave 1 is about 400, comes from the north with a typed card and a chevron on the
correct screen edge; wave 4 has all four sides; wave 5 is an amber SURGE led by brutes; a 105
into a quiet district raises `WOKEN` and prints `+N AWAKE`; a 25 mm burst in the same place
does not; the post chevron appears when the sight is slewed away from the post.

### Stage 6: rearm strip (1.5 days)

`Spectre.cs`
- Move the upgrade lines in `Begin` (81-84) into `public void Refit()`. It recomputes every gun
  from a `static readonly` base table (clip, rate, reload, radius, damage per gun), applies
  `game.up` and, when present, `game.orbit`'s card ranks, and keeps each gun's `left / clip`
  ratio. `Begin` calls it; `Orbit.Buy` calls it. RTS behaviour is unchanged because the same
  four `up` fields are applied in the same way.
- Quiet Charge: `Land` passes `orbit.noiseMul` to a new optional parameter on `Fx.Explosion`
  (default 1) that scales the `Noise` radius.
- Second Gunner: in the reload tick, guns that are not `pick` load at 2x.

`Orbit.cs`: the catalogue from 2.8 as a static array (`name, text, basePrice, max, rare, apply`),
`int[] rank`, `Offer()` (three from `Rng.For(Rng.DraftStream, wave, 7)`, rares at 10%),
`Buy(int slot)`, `Reroll()`, `SendNow()` (calls the existing `CallNextWave`, verify, and pays
the skip bonus).

`Hud.Orbit.cs`: `ShowShop(offers, secondsLeft)` / `HideShop()`. Keys `Z X C` buy (on mouse, `Z`
is the zoom snap only while the strip is closed), `R` rerolls, `N` sends the wave.
- In: cards slide down 24 px and fade in over 0.2 s `OutCubic`, 60 ms apart.
- Buy: `sfx.buy`, the card scales 1 to 0.92 to 0 in 0.18 s (`ob-card.sold`), the affected gun
  plate flashes white 0.2 s.
- Cannot afford: `ob-card.cant` (40% opacity), a 4 px shake over 0.15 s on tap.
- The 4 px rule under the strip shrinks over the 12 s.
- Out: fade 0.15 s when the wave starts.

Editor check: clear wave 1; three priced cards appear while the game keeps running and the guns
still fire; buying Twin Forty changes the 40 mm clip at once without refilling it; credit falls
and score does not; a card at its maximum rank is no longer offered; `SEND THEM` starts the next
wave early and adds points; at 812x375 the three cards sit between the post bar and the score
and can be tapped without firing the gun.

### Stage 7: first run, boot, ending, debrief, table (1.5 days)

Onboarding (`Orbit.cs`, first run only, `PlayerPrefs "orbitCoached" == 0`). Wave 1 is held to
17 s. After `SeedCity`, force one pack of 25 sleepers 60 m north of the post
(`horde.SpawnSleeper`) and aim the sight 40 m short of it. One `ob-chip` at a time, never blocking:

| Step | Chip | Done when | Timeout |
|---|---|---|---|
| 0.0 to 0.9 s | sensor boot; then banner `KEEP THEM OFF THE POST`, post boxed for 2 s | | |
| 1 | `MOVE THE SIGHT` / `DRAG TO MOVE THE SIGHT`, pack boxed | sight within 15 m | 4 s |
| 2 | `HOLD TO FIRE` at the cursor or FIRE button | 5 kills | 5 s |
| 3 | `ZOOM: WHEEL` / pinch glyph, rail pulsing | 15% zoom change | 4 s |
| 4 | `2  3 : BIGGER GUNS. LOUD GUNS WAKE THE CITY.` / gun row pulsing | gun change | 3 s |

Worst case 16.9 s, then the wave 1 card. Chips fade 0.2 s. Set `orbitCoached = 1` at wave 1.

Sensor boot (0.9 s, every run): black; corner brackets slide in 40 px (0.25 s `OutCubic`, 50 ms
apart); tape, gun plates and score rise 16 px (0.2 s, 60 ms apart); `SENSOR ONLINE` types at
40 characters a second; the picture snaps on with the existing `flash = 0.75` and one scan-line
wipe. Line `orbit_start`.

Signal lost (`Orbit.Fallen`, 2.5 s, state stays `Playing`): `game.Hitch(0.25f, 1.5f, 0.3f)`;
`look` eases to `hq.pos` and zoom to 14 degrees over 1.2 s; snow alpha climbs to 0.6;
exposure falls; `SIGNAL LOST` types; fire input is ignored; then `game.EndOrbit()`. Line `orbit_lost`.

Debrief (`Hud.Orbit.cs` `ShowOrbitEnd`, its own root `ob-end`, the sight dimmed 60% behind it):
- Title `SIGNAL LOST`; `NEW BEST` stamp when it applies (scale 2.2 to 1, 0.28 s `OutBack`).
- Score counts up over 1.2 s.
- Five tiles, 0.12 s apart: WAVE, HOSTILES DOWN, BEST CHAIN (x and longest MAX), BEST SHELL,
  FRIENDLY HITS.
- Three medals, stamped 0.35 s apart with `Ease.OutBack` and the `medal` chime at pitch
  1.0 / 1.12 / 1.26: **Held to wave 5**, **Held to wave 10**, **Held to wave 15**.
- Kill breakdown by kind, shells per gun, cards bought, city seed.
- Local top 10 with this run's row lit and its rank.
- Commendations earned for the RTS: new `Meta.AwardOrbit(wave, score)` = 1 per wave cleared
  + 1 per 100,000 score (perks never apply inside Orbit).
- Buttons `FLY AGAIN`, `TITLE`. `Enter` repeats.

Persistence (`PlayerPrefs`, under 4 KB): `orbit_table` (10 rows
`score|wave|kills|xmax|seconds|yyyymmdd|seed`), `orbit_pace` (best run's score at each wave end,
drives `ob-pace`), `orbit_medals` (bit mask), `orbitCoached`, `zoomed`. `Orbit.Record()` returns
the same run as one JSON row (version, seed, daily date, web flag, score, wave, kills by kind,
shells by gun, friendly hits, cards in order, seconds) for a later server.

Title page (`OrbitPage`): best score, top 10 table, `FLY`.

Pause: the existing pause menu plus `END SORTIE` behind the existing `Risky` confirm, which runs
`Orbit.Fallen` with the score banked.

Editor check: delete the `orbitCoached` key; FLY; the boot plays, the four chips appear one at a
time and each clears on its action or its timeout; wave 1 arrives by 17 s. Let the post fall: the
picture slows, slews to the post, breaks up, and the debrief counts up with a table row. FLY
AGAIN: no chips, wave 1 at 5 s, and `+N VS BEST` shows under the score after wave 1. Check the
debrief at 812x375: both buttons are on screen and at least 44 high.

### Stage 8: daily, bench, tuning, audio (1.5 days)

Daily
- `Orbit.DailySeed()`: `Rng.Mix(utc.Year * 10000 + utc.Month * 100 + utc.Day, 0x0AC130)`, never 0.
- `OrbitPage` button `DAILY <yyyy-mm-dd>`: `Game.nextSeed = Orbit.DailySeed(); Game.nextMode = Mode.Orbit; Game.nextDaily = true; Game.Again = true; StartCoroutine(FadeThen(game.Restart));`
- `Game.Awake`: `web = WebGL || daily`, so a daily uses the web limits (live cap 2600, sleeper
  goal 260) on every platform, the rule GAME_DESIGN 3.17 sets for ranked.
- `orbit_daily_<yyyymmdd>` (best row and attempts; drop keys older than 7 days). The page shows
  today's best and attempts.
- A daily is equal conditions (same city, wave plans, offers), not a replay: combat uses
  `UnityEngine.Random`.

Bench: `Bench.cs` flag `-orbit` starts `StartOrbit` after warm-up. The bench gunner in
`Spectre.Work` (`Bench.On` with `game.Thickest`) already aims and fires. Output: wave table and
death wave over 5 seeds. Tune `WaveSize`, post health, prices and `SpeedMul` to the targets in
section 1. If the passive troops make the post safe forever or dead by wave 3, post health and
wave size are the two dials.

Audio (`Sfx.Init`, built from the existing generators, no new assets):
`tierUp = Tick(0.09 s, 880 Hz)` played at pitch `1 + 0.06 * tier`; `chainBreak = Rumble(0.25 s)`;
`medal = Chime({660, 880, 1320}, 0.05, 0.3)`; `zoomTick = Tick(0.02 s, 2400 Hz)` at volume 0.15;
`typeTick = Tick(0.012 s, 1800 Hz)` on every third typed character; mass-kill thud = `boom` at
pitch 0.5.

Announcer: add to `ArtSource/voice/lines.txt`. `Spectre.Say(text, key)` always shows the
subtitle and `Sfx.Say` skips a key with no recording, so the mode ships before the takes exist.
`orbit_start` "Gunner, the post is yours to keep. Weapons free." / `orbit_surge` "This is a big
one. Everything you have." / `orbit_max` "Keep that up." / `orbit_friendly` "Check fire! Those
are ours!" / `orbit_low` "Post is breaking. Get them off us!" / `orbit_rearm` "Rearm window.
Make it quick." / `orbit_woke` "That woke the block." / `orbit_best` "That is a new record,
gunner." / `orbit_lost` "Post is gone. It was a good night's work." Add `orbit_friendly` and
`orbit_low` to `DangerLines`. One line per 6 s at most. Existing side, twist, `dangerclose` and
`cleared` lines are reused.

Sight filters (cosmetic): `Spectre.Swap` cycles WHT HOT, BLK HOT, then any unlocked of GREEN,
ICE, SEPIA, each a `ColorAdjustments.colorFilter` tint over the existing -100 saturation (no new
pass). Unlocked by the three wave medals in `orbit_medals`. Kept in `PlayerPrefs "orbitFilter"`.

Editor check: DAILY reloads into the same city twice in a row (same seed on the debrief) with
the same first three card offers; `-orbit` bench prints a wave table; every new sound is heard
once in a run and none stack into noise at x10; with no recordings present every `orbit_*` line
still shows as a subtitle; after earning the wave 5 medal, HOT/COLD cycles through GREEN.

### Stage 9 (optional, after tuning): the crash-site event (1.5 days)

One in-run objective for variety, reusing the mode as built. Skip it if stage 8 shows the run is
already varied enough.
- From wave 3, on every third wave (3, 6, 9...), `Orbit.StartEvent()` picks an intersection 90 to
  140 m from the post with `grid.NearestOpen`, places a tilted `heli_body` with the existing
  `Wreck` smoke, and spawns six `UnitType.Rifle` told to `Stop()` around it.
- An edge marker with range points at it. The flow field adds the crew's cells as targets at
  cost 0 (`RebuildFlow`, verify how targets are fed).
- Hold 75 s. Then the crew runs to the post (`Unit.MoveTo(hq.pos)`) and joins the defence.
- Pay: `1500 * wave` score and one free common card per two crew alive at the end. All dead:
  no penalty beyond the lost squad. Lines `orbit_crash` "Bird down. Crew is on the street. Cover
  them." and `orbit_crew` "Crew is home."
- Friendly-fire rules apply, so the 105 near the crew is the tension.

Editor check: on wave 3 a marker appears, the wreck smokes at an intersection, six riflemen hold
around it and the horde splits toward them; after 75 s the survivors walk to the post and the
feed shows the bonus; an RTS run on the same seed shows no wreck.

---

## 5. WebGL and phone cost

| Item | Cost |
|---|---|
| Render passes, cameras, shaders, render textures | none new |
| Crowd shadows in Orbit on web | off: removes the crowd from the shadow pass |
| RTS HUD, marks, minimap | hidden in the sight, as today |
| UI Toolkit | about 55 elements built once; dial repainted only on heat change (20 a second at most); score label 30 updates a second at most |
| uGUI on Spectre's canvas | 16 pooled popup labels, 6 edge markers, one full-screen `RawImage` |
| Fx | at most about 60 extra debris cards in the existing batch, halved on web |
| CPU | `Orbit.Kill` is a few adds per kill; `Orbit.Tick` is O(1); 6 `WorldToScreenPoint` calls a frame |
| GC | all labels through `Ui.Set` on change only; the `panel.data` block built every 0.1 s in Orbit (it is every frame today) |
| Audio memory | six short synthesised clips; about 150 KB download once the nine lines are recorded |
| Live cap | unchanged: 2600 web, desktop cap on desktop (web cap for a daily) |
| Load | `FLY` from the title starts on the city already loaded; `DAILY`, `FLY AGAIN` and `TITLE` are one scene reload, the same as Play Again (`WebWarm.done` is static) |

Expected frame cost is at or below an RTS AC-130 call today. It has not been measured; measure
at stage 8 in a browser and on a phone, at wave 10 with the cap full.

---

## 6. Risks to prove early

1. **Passive defence (stage 1).** Not confirmed that the starting riflemen and Humvee engage with
   no orders, or that `RtsController` ignores all input while `game.spectre != null`.
2. **Time scale has one owner (stage 3).** `Pace()` writes `Time.timeScale`; `Restart` and `End`
   also set it to 1. Hit-stop goes through `slow` only. Check the horde sub-step at scale 0.05.
3. **End ordering (stages 1 and 7).** `Game.End` must return before `state = Ended` in Orbit, or
   `Spectre.LateUpdate` tears the sight down; `Spectre.End` must never run in Orbit, because it
   calls `hud.ShowHud(true)` and would put the RTS HUD under the debrief.
4. **Kind of a brute (stage 2).** `sort` may be Plain with a large body; see the fallback.
5. **`Z` key.** It is the zoom snap and the first card key. The strip being open decides. If
   that confuses testers, move the card keys to `F1 F2 F3`.
6. **Phone crowding.** Gun row, rail, FIRE, subtitle and rearm strip share 390 units of height.
   The subtitle is the first thing to drop; the strip is the second to shrink. Needs a real phone.
7. **Noise punishing the big gun.** If players only hold the 25 mm, raise multi-kill medal
   bonuses or lower the 40 mm noise; Quiet Charge is the in-run counter.
8. **Balance.** The live cap throttles late waves, so difficulty must come from health and
   speed. Fresh Squad and Field Repair have no cap and could stall the ending if too cheap.
9. **Local scores.** `PlayerPrefs` is editable and, on WebGL in private browsing, may last only
   for the session.
10. **Merge.** Shared files are being edited by the touch rework now. Keep the Orbit edits as
    small guarded branches and land them after that work.

---

## 7. Files

New: `Assets/Scripts/Orbit.cs` (about 500 lines), `Assets/Scripts/Hud.Orbit.cs` (about 350 lines).

Changed: `Game.cs` (mode fields, `Awake`, `StartOrbit`, `End`, `EndOrbit`, `SpectreOver`,
`OnZombieKilled`, `Pace`, `Hitch`), `Game.Director.cs` (`WaveSizeOf`, `PlanWave`, `PickTwist`,
`BeginWave`, `EndWave`, `SpawnZombie`, `Noise`), `Spectre.cs` (`Call`, `Begin`, `Refit`, `Work`,
`LateUpdate`, `Shoot`, `Land`, `Show`, `BuildSight`, `ZoomBy`, `Swap`), `ZombieHorde.cs` (`Kill`),
`Fx.cs` (`Debris`, `Explosion` noise parameter), `Hud.cs` (`OnStateChanged`), `Hud.Menus.cs`
(`BuildTitle`, `SightState`, `ShowSight`), `Assets/Resources/UI/Hud.uss` (one appended `ob-*`
block), `Sfx.cs` (six clips, `Slow`, `DangerLines`), `Meta.cs` (`AwardOrbit`), `Bench.cs`
(`-orbit`), `ArtSource/voice/lines.txt`.

Total: about 11 working days for stages 1 to 8, plus 1.5 for stage 9.
