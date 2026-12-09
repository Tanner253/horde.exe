# HORDE.EXE - determinism audit for replay-verified ranked runs

Audit date 2026-12-09. Tree: `C:\Users\perci\source\repos\Unity\LastCordon`, branch `ui-touch-rework`, HEAD `12bdb02`. Read only; nothing in the repo was changed. (Another session modified `Assets/Scripts/Ui.cs` while I worked; no line reference below depends on it except `Ui.cs:173`.)

All paths are under `Assets/Scripts/` unless stated.

## 0. Verdict in five lines

1. **The simulation is not deterministic today, not even in the headless bench with fixed 1/30 s steps.** I ran the same headless binary three times with identical arguments and one seed: three different results, diverging inside the first 85 s of game time on one of them (section 2).
2. The seed today fixes the *conditions* (city, loot, twists, push sides, draft cards, crate times), exactly as `Rng.cs:3-4` says. Everything in the fight (spawn positions, speeds, kinds of infected, hit or miss, fire intervals, reload times, bites, climbing) is on `UnityEngine.Random`, which is seeded with the constant 1337 (`Game.cs:131`), shared with effects and sound, and consumed in an order that depends on wall-clock time, the camera, and the frame rate.
3. Live play is also frame-rate dependent in what it simulates, not only in ordering: the step is `Time.deltaTime` cut into at most 6 sub-steps of at most 0.05 s (`Game.cs:1647-1648`), guns fire at most once a step, and five pieces of the sim run once per rendered frame outside the step.
4. Replay verification is reachable, but only as **"same WebAssembly build, replayed in headless Chrome"** (option a). Native replay (b) and a hand re-implementation (c) are not realistic for bit-exact results. Estimated work to get there: about 3 to 4 engineer-weeks plus the server harness.
5. Until then the per-wave ledger supports only plausibility bounds. They catch crude memory edits and cannot catch a careful forgery, god mode, or a damage multiplier.

## 1. What I checked and how

- Read in full: `Rng.cs`, `Ledger.cs`, `Game.cs`, `Bench.cs`, `ZombieHorde.cs` (lines 1-1133; the draw path after that was grepped), `Unit.cs`, `Game.Director.cs`, `Meta.cs`, `WebWarm.cs`, `UnitSpec.cs`, `Assets/Plugins/WebGL/Horde.jslib`.
- Read in part, guided by greps: `Game.Base.cs`, `Game.Build.cs`, `Game.Lots.cs`, `Game.Research.cs`, `Upgrades.cs`, `MapGrid.cs`, `CityBuilder.cs`, `Fx.cs`, `Sfx.cs`, `CameraRig.cs`, `Spectre.cs`, `Gunship.cs`, `HeliBody.cs`, `SoldierActor.cs`, `Intro.cs`, `Probe.cs`, `RtsController.cs`, `RtsController.Site.cs`, `Hud*.cs` (call sites only), `Game.Bot.cs` and `Game.Skilled.cs` (greps only).
- Greps over all of `Assets/Scripts/*.cs` for: `Random.` (every UnityEngine.Random member), `Time.*`, `Physics|NavMesh|Rigidbody|Collider|Raycast|FixedUpdate|OnCollision|OnTrigger`, `Animator|AnimationEvent`, `StartCoroutine|WaitForSeconds|Invoke`, `Dictionary|HashSet|.Keys|.Values`, `Unity.Burst|Unity.Jobs|BurstCompile|IJob|NativeArray|System.Threading|Task.|async`, `GetInstanceID|GetHashCode`, `Screen.|QualitySettings|Application.platform`, `PlayerPrefs`, `score|ranked|ticket|leaderboard|UnityWebRequest`.
- Project settings: `ProjectSettings/TimeManager.asset`, `ProjectSettings/ProjectSettings.asset` (scripting backend, WebGL threads), `Packages/manifest.json`, `Packages/packages-lock.json`.
- Builds on disk: `Builds/Windows` (backend, Burst), `Builds/Web/Build/Web.framework.js.br` (decompressed in memory with Node and searched for math imports).
- Bench logs left by an earlier session in `C:\Users\perci\AppData\Local\Temp\claude\s\183996828678\scratchpad` (1,068 `end of run` lines, 972 distinct) for the simulated-seconds-per-real-second figure.
- **One experiment**: the existing headless bench build `...\scratchpad\b6\hd\HORDE.exe` (Unity 6000.3.27f2, Mono, built 2026-12-08 09:25, two commits before HEAD) run six times, output to `ranked-quality\scratch\det` and `det2`. This is the built player, not the Editor and not the unity CLI.

Not checked: nothing was run in a browser; no WebAssembly replay exists to time; no cross-browser comparison; the Editor was not opened. The classification of Random call sites in 3.1 is by reading, not by instrumentation, and may be off by a few sites.

## 2. Empirical result: the fixed-step bench does not repeat

Command, three processes in parallel, identical arguments:
`HORDE.exe -batchmode -nographics -auto run_X.txt 1 -seed 5 -policy skilled -towave 3`

| Run | Wave 1 ledger | Wave 2 kills income | Wave 3 cleared at | Total in / out |
|---|---|---|---|---|
| a | +1198 -1080, 240 on fortifications | 650 | 354 s | 3331 / 3211 |
| b | +1198 -1080, 240 on fortifications | 649 | 361 s | 3357 / 3246 |
| c | +1198 -1096, 256 on fortifications (first difference at t=85 s) | 659 | 362 s | 3372 / 3262 |

Runs a and b are identical through wave 1 and part in wave 2; run c parts in wave 1. The seeded plan (twists, pushes, drafts) is the same in all three.

Second test, `-policy classic` (a bot path that does not use `GetInstanceID`): three runs, three results already in wave 1 (strays income 15 / 30 / 31, live peak 664 / 667 / 664, wave 3 cleared at 336 / 348 / 365 s). So the divergence is not only the skilled bot's instance-id dependence (`Game.cs:1297`, `Game.Skilled.cs:22-25, 511`).

Consistent with the project's own notes: "Bench noise is about +-1 wave a seed" (`Docs/BALANCE_HARD.md:637`), "score spread over 5 repeats at most 12%" as a target (`Docs/GAME_DESIGN.md:664`), "The seed gives equal conditions, not a bit-exact replay" (`Docs/GAME_DESIGN.md:88`). The comment at `Bench.cs:24` ("Time steps are fixed, so the result does not depend on how fast the machine renders") is true for the step size and false for the result.

Cause, most likely but **not isolated**: `Sfx.ZombieDie`, `Sfx.ZombieAttack`, `Sfx.Crackle` return before drawing from `UnityEngine.Random` when less than 0.12 / 0.25 / 0.2 s of `Time.unscaledTime` has passed (`Sfx.cs:447-466`), and they are called from inside the horde tick (`ZombieHorde.cs:456`, `878`). Whether `Time.unscaledTime` follows the wall clock under `Time.captureDeltaTime` in batch mode I did not verify; the experiment says something wall-clock dependent is in the loop.

## 3. Findings, with evidence

### 3.1 Randomness

Seeded streams (`System.Random`, `Rng.cs`): City (layout, sleepers, loot: `Game.cs:145`, `Game.Director.cs:383`), Director per wave (`Game.Director.cs:133`), Draft per draft (`Game.cs:580`, `600`), Field (crates `Game.cs:1771-1774`, rescues `Game.Director.cs:252, 475, 481`), Rubble (`Game.Lots.cs:371`). These are sound and independent of play, with two caveats:
- The City stream's consumption depends on which art assets load: `CityBuilder.cs:367-381` draws or skips draws on `EnvLibrary.Model(...) != null` and `carPrefabs.Count`. A server build with stripped assets builds a different city and different loot.
- Field is one stream shared by crates and rescues, so its sequence depends on the order those events happen in play.

`UnityEngine.Random`: **267 call sites in 19 files** (186 `Range`, 66 `value`, 7 `insideUnitSphere`, 3 `insideUnitCircle`, 2 `onUnitSphere`, 3 `InitState`), plus 111 uses of the helper `Fx.R()` (`Fx.cs:72`), each a `Random.Range`.

| File | Sites | Sim-affecting | Cosmetic | Bench, bot, debug |
|---|---|---|---|---|
| `ZombieHorde.cs` | 54 | 36 | 18 | |
| `Game.cs` | 34 | 10 | 15 | 8, plus `InitState(1337)` at 131 |
| `Game.Director.cs` | 27 | 26 | 1 | |
| `Fx.cs` | 24 (+111 via `R()`) | 0 | all | |
| `Unit.cs` | 23 | 13 | 10 | |
| `Game.Lots.cs` | 19 | 2 | 17 | |
| `Spectre.cs` | 14 | 2 | 12 | |
| `Gunship.cs` | 13 | 8 | 5 | |
| `Sfx.cs` | 11 | 0 | 11 | |
| `HeliBody.cs` | 10 | 1 | 9 | |
| `Intro.cs` | 10 | 7 | 3 | |
| `Game.Base.cs` | 7 | 2 | 5 | |
| `Bench.cs` | 6 | | | 4, plus 2 `InitState` |
| `Game.Build.cs` | 5 | 3 | 2 | |
| `SoldierActor.cs` | 3 | 0 | 3 | |
| `Probe.cs` | 3 | | | 3 |
| `WebWarm.cs` | 2 | | | 2 (warm-up, shifts the stream) |
| `CameraRig.cs` | 1 | 0 | 1 | |
| `Game.Skilled.cs` | 1 | | | 1 |
| **Total** | **267** | **110** | **136** | **18 + 3 InitState** |

The sim-affecting ones, by what they decide:
- Wave bodies: spawn cell and offset, pace, runner or not, brute pack, kind by roll (`Game.Director.cs:303-334`); per-body speed, size, body, gait clip, scream and bite timers, steering phase (`ZombieHorde.cs:314-377`); sleepers and their wander (`ZombieHorde.cs:220-226, 252, 856-865`); flinch and going lame on a hit (`484-488`); bite timers (`876, 891, 936`); climbing a wall (`929`); screamer and spitter timers (`782, 807`).
- City refills and events on the unseeded path: `Game.Director.cs:406-414` (Cluster without `r`), `437`, `487`, `516-517`, `542`, `555`.
- Troops: idle re-aim delay (`Unit.cs:717`), fire interval (`727, 729`), hit or miss (`745`), reload time (`767`), grenade timer (`119`), helicopter rockets and gun scatter (`416, 425, 435`), overlap push (`583`).
- Structures and calls: mortar cooldown and scatter (`Game.Build.cs:442, 446`), fire-zone life (`Game.Build.cs:412`, `Game.cs:1133`), launcher scatter (`Game.cs:949`), airstrike bomb offsets (`Game.cs:1129`), chain-reaction bursts (`Game.cs:1076`), trained man's spawn offset (`Game.Base.cs:577`), gunship aim, burst and rockets (`Gunship.cs:64, 201-228`), AC-130 shot scatter (`Spectre.cs:441`).

Why one shared stream is fatal:
- **Wall-clock gates.** `Sfx.cs:447-466` and `Sfx.cs:279-284` (described in section 2). `Game.Build.cs:240-246`: every piece of a dragged wall line starts a coroutine that waits `WaitForSecondsRealtime(n * 0.025)` (`Game.Build.cs:95`) and then draws (dust, pitch).
- **Camera gates.** `CameraRig.Shake` draws `Random.onUnitSphere` only when the blast is within reach of the camera (`CameraRig.cs:132-138`), and `Fx.Explosion` calls it for every explosion (`Fx.cs:377`).
- **Frame-count gates.** The collapse of a demolished building draws several times per rendered frame for 3 s (`Game.Lots.cs:264-299`); the AC-130 view draws two values per rendered frame (`Spectre.cs:517`); the crashing helicopter draws per frame (`HeliBody.cs:176-217`).
- **Cosmetic draws interleaved with sim draws in one call**: `ZombieHorde.Spawn` draws facing, tint seed, cadence, attack clip and clip phase between the speed and size draws (`ZombieHorde.cs:314-381`); a kill draws death clip, gore and blood (`435-467`); every muzzle flash, tracer and puff draws (`Fx.cs:198-212`, `Fx.cs:181-188`).
- The stream's seed is a constant, not the run seed (`Game.cs:131`), and whatever happens between `Awake` and `StartRun` shifts it: the web warm-up (`WebWarm.cs:58-84`), the opening film (`Intro.cs:76-77, 287, 393`), spawning the 9 starting units (`Unit.cs:119`).

Effects that are not cosmetic at all: `Fx.Explosion` calls `game.Noise` (`Fx.cs:308`), which wakes sleepers. That belongs to the callers.

### 3.2 Time

- **Variable step.** `Game.Update`: `steps = clamp(ceil(Time.deltaTime / 0.05), 1, 6)`, each `Step(min(Time.deltaTime / steps, 0.05))` (`Game.cs:1647-1648`). `Time.timeScale` is the game speed 1, 2 or 3, or 0 while a draft or the tech screen is open (`Game.cs:526`). `Maximum Allowed Timestep` is 0.3333 (`ProjectSettings/TimeManager.asset`). So the step is 1/60 s at 60 fps and 1x, 1/144 s on a 144 Hz screen, 0.05 s at 3x or on a slow phone.
- **The bench** sets `Time.captureDeltaTime = 1/30` every frame (`Bench.cs:230`), giving one 1/30 s step per frame. That is the only "fixed step" in the project; the live game has none.
- **Guns fire at most once a step and cooldowns are reset, not carried** (`Unit.cs:727`, `Game.cs:1743`, `Game.cs:1519`). The real period is the nominal interval rounded up to whole steps: an Assault gun (0.07 s x 0.9..1.15) fires every 0.067 to 0.083 s at 60 fps and every 0.1 s on 0.05 s steps; a twin MG nest (0.05 s) fires every 0.05 s at 60 fps and every 0.067 s in the 30 Hz bench. `Docs/BALANCE_HARD.md:11` measured "a quarter to half of their fire" lost on long steps. A high-refresh screen is a real advantage today, and the bench (30 Hz) does not measure the game a 60 fps player plays.
- **Sim that runs once per rendered frame, outside `Step`:**
  - the called gunship: flight, cannon (0.085 s) and rockets in `Gunship.Update` with `dt = min(Time.deltaTime, 0.05)` and no sub-steps (`Gunship.cs:89-105, 193-231`); at 3x on a slow frame it advances less game time than the rest of the game;
  - the AC-130: gun timers, shots, shells landing, time on station in `Spectre.LateUpdate` (`Spectre.cs:262-384`);
  - the airstrike: a coroutine that waits on `Time.deltaTime` (`Game.cs:1119-1149`);
  - demolition: fuse in the step, but the strike on what is underneath and the opening of the lot happen in a per-frame coroutine (`Game.Lots.cs:218-311`);
  - a helicopter's crash and what it lands on (`HeliBody.cs:176-232`);
  - the opening film, which discharges the starting units, spawns and kills infected, and adds to the wave timer (`Intro.cs:71-79, 190-309`).
- `Time.frameCount` used as a sim key: the medic's "already healed this frame" mark (`Unit.cs:310, 315`) and the finished-buildings cache (`Game.Base.cs:659-662`). With several steps in a frame these behave differently than with one.
- `Time.unscaledDeltaTime` decides when a draft opens: 1.8 real seconds after it is owed (`Game.cs:569, 1644`), so 1.8, 3.6 or 5.4 s of game time pass first, by speed.
- `Time.realtimeSinceStartup` and the `Stopwatch` (`Game.cs:1655-1657`, `ZombieHorde.cs:705, 1094`) only measure cost; nothing reads them back into the sim. `Time.time` in `ZombieHorde.cs:443, 1058, 1169` is animation only.

### 3.3 The view and the presentation leak into the sim

- **A stuck body is moved on only when the camera cannot see it**: `ZombieHorde.Seen` uses `cam.WorldToViewportPoint` (`ZombieHorde.cs:261-267`), used at `1025-1030`. Camera position, zoom and aspect ratio change where bodies are.
- **The muzzle a shot is traced from is the animated weapon bone in the live game and a fixed point in the bench**: `SoldierActor.LateUpdate` returns `position + up * 1.4` when `Bench.Blind`, else the posed weapon (`SoldierActor.cs:200-203, 243`). The sim uses it for the direction of piercing rifle rounds, sniper lines and shotgun cones (`Unit.cs:724-725, 734, 739, 752`) and for a grenadier's shell flight and lead (`Unit.cs:670-671`). So a headless replay and the game the player saw compute different shots by construction.
- Unit positions are `Transform.position`; the truck's ram point, the helicopter's and gunship's firing gates use `transform.forward` / `transform.right` / `Vector3.Angle` (`Unit.cs:431, 617`, `Gunship.cs:198-209`), and the gunship's attitude includes `Mathf.PerlinNoise` (`Gunship.cs:163`). All engine-native math.
- The AC-130's aim is a screen position through the shaking camera (`Spectre.cs:326-331, 419-431, 277-279`).
- The horde's speeds come from the baked animation asset: `clips[...].pace`, `stride[...]`, and several rules are skipped when the crowd library is absent (`ZombieHorde.cs:126-170, 343-381, 776, 797, 952-957`). The asset is sim data.
- Camera shake and sound gates feed the shared Random stream (3.1).
- Not sim-affecting: LOD tier (`ZombieHorde.cs:94-105`, draw only), cutaway, quality level, URP settings. `Screen.width/height` only reach the sim through `Seen` and the AC-130 sight.

### 3.4 Physics, coroutines, collections, threads

- **No Unity physics in the sim.** No `Physics.*`, raycasts, rigidbodies, triggers, NavMesh, `FixedUpdate`, Animator or animation events anywhere in `Assets/Scripts` (the only hit is destroying a primitive's collider, `Game.cs:281`). Movement, flow fields and A* are the project's own; the flow field and A* use integer costs with a deterministic tie-break (`MapGrid.cs:57-88, 275-320`). This is the good news: the sim is self-contained C#.
- Coroutines that change outcomes: airstrike, collapse, wall-piece rise (3.1, 3.2).
- **Hash-collection order that changes outcomes: one place in the live sim.** `Game.Director.cs:138-154` builds `Dictionary<string, List<int>> bySide` and takes `bySide.Keys` as the order of sides for the pushes. In practice that is insertion order (no removals), so it repeats on one runtime, but it is an implementation detail. Bot-only: `Game.Skilled.cs:511` iterates a `Dictionary<Unit, int>`; bench-only: `Bench.cs:387`.
- Unstable sorts with ties: `ZombieHorde.cs:632, 655, 688` (bodies at equal distance), `RtsController.cs:961` (formation rank). Same runtime, same result; a different runtime may order ties differently.
- **No threads, jobs or Burst in the sim.** The only `Unity.Collections` use is a vertex buffer in `Fx.cs:44, 85`. Burst is in the Windows build (`Builds/Windows/HORDE_Data/Plugins/x86_64/lib_burst_generated.dll`) through URP and Collections; its method list names no `Horde` type. WebGL threads are off (`webGLThreadsSupport: 0`). The crowd is plain managed loops on both platforms.
- `GetInstanceID`: bot only (`Game.cs:1297`) and a rest pose (`Unit.cs:831`).

### 3.5 Float math across platforms

- The sim is `float` throughout and calls `Mathf.Sin/Cos/Atan2/Exp/Pow/Sqrt` in the hot path: steering (`ZombieHorde.cs:912-918`), facing and wander (`861-863`, `965-967`), `Endless` = `Mathf.Pow` (`Game.Director.cs:67`), unit yaw (`Unit.cs:554, 720`), lead (`Game.cs:943-944`), LOS and distance square roots.
- **Web build**: IL2CPP to WebAssembly. I decompressed `Web.framework.js` and found no `_emscripten_math_*` imports and no JS `Math.sin/cos/pow/exp/atan2` used on behalf of the wasm (the only JS Math calls are device-orientation and printf code). So the transcendental functions are compiled into the wasm binary, and WebAssembly float arithmetic is specified bit-exactly except for NaN payloads. The code uses NaN as a sentinel (`heading`, `steer`, `holdYaw`) but only tests it with `float.IsNaN`. **Conclusion: the same wasm file should give the same results in every browser on every CPU, once the sim is a pure function of seed and inputs. Not tested.**
- **Windows build**: Mono, not IL2CPP (`Builds/Windows/MonoBleedingEdge`, `HORDE_Data/Managed/Assembly-CSharp.dll`, no `GameAssembly.dll`; `scriptingBackend` lists only Android). Mono's JIT, the MSVC C runtime's `sin/pow/exp`, and Unity's native `Quaternion`/`PerlinNoise` are different code from the wasm build's. A last-bit difference in one comparison changes one kill, which changes the next Random draw, and the run diverges; section 2 shows how fast this sim amplifies a difference. **WebAssembly versus native: not bit-identical, and should be assumed never to be** without replacing the math (fixed point or a software float library), keeping engine math out of the sim, and controlling fused multiply-add (baseline on ARM64). Not tested; this is from how the toolchains work.

### 3.6 Platform, quality, wall clock, state between runs

- `Game.web` picks the live cap (2,600 or 15,000) and the sleeper goal (260 or 420) from the platform (`Game.cs:57, 123-124`, `Game.Director.cs:105`); the bench forces web limits unless `-desktop` (`Bench.cs:100`). A native replay must force `web = true`.
- **Web warm-up changes the starting state of the first run after a page load only** (`WebWarm.cs:22-27, 52-92`): it spawns one of every unit (advancing the squad counter, `Game.cs:338`), spawns and kills 41 infected (leaving `strayPay` at a non-zero carry, `Game.cs:1090-1091`; `ResetSupply` at `Game.cs:458` does not clear it), calls `fx.Explosion`, which leaves a 91 m noise at the drifting title camera's position in `game.noise` until the first step of the run (`Fx.cs:308`, `ZombieHorde.cs:721-735`; the camera drifts on `unscaledDeltaTime`, `CameraRig.cs:143-147`), and consumes Random. "Play again" reloads the scene without it (`WebWarm.cs:20, 24`).
- **Perks from earlier runs change a run**: `Meta.Apply` reads `PlayerPrefs` for start supply, force, health, cost and damage (`Meta.cs:42-51`), free rerolls (`Meta.cs:31`). The opening film plays by `PlayerPrefs` (`Intro.cs:19`). Ranked needs both off; `Docs/GAME_DESIGN.md:491-492` already says so; the switch does not exist (`grep ranked`: only a comment at `Game.cs:126`).
- Statics that survive a scene reload: every tunable (`Game.CostNest`, `waveScale`, `HordeCap`, ...), `Game.botPlan`, `ZombieHorde.tier`. `UnityEngine.Random` is re-seeded in `Awake` (`Game.cs:131`), not in `StartRun`.
- A fresh seed comes from `DateTime.UtcNow.Ticks` and `Environment.TickCount` (`Rng.cs:29-34`); a ticket seed replaces it through `Game.nextSeed` (`Game.cs:61, 127`).
- Debug doors in the shipped web build: `?probe` in the address adds a `Probe` object whose `Begin` gives 20,000 supply and near-immortal units through `unityInstance.SendMessage` (`Probe.cs:17, 37-48`). F9/F10 are desktop only (`RtsController.cs:422-426`).

### 3.7 How orders enter the sim

There is **no single command layer**. `Docs/BALANCE_HARD.md` 1.1's list of ten calls is the bot's subset. The UI reaches the sim through about 35 mutating `Game` methods and several direct writes:

- Run and clock: `StartRun` (`Hud.Menus.cs:294`), `TogglePause`, `CycleSpeed` / `SetSpeed`, `CallNextWave` (`Hud.cs:108`, `RtsController.cs:412`), `ShowTech`, `OpenDraft`.
- Draft: `TakeOffer` (`RtsController.cs:399`, `Hud.Menus.cs:318`), `Reroll` (`Hud.Menus.cs:329`).
- Troops: `Unit.MoveTo` / `Follow` per unit from the formation code (`RtsController.cs:987, 1090`), `Unit.Stop` (`1006`), leave building (`1010`, `Hud.cs:609`), `OrderGarrison` (`RtsController.cs:528, 793, 843, 1029`, `Hud.Marks.cs:56`).
- Training: `TrainAt` (`Hud.Works.cs:120`), `Train`, `CancelQueue` (`Hud.Works.cs:82`, `RtsController.cs:391`), `works.repeat / last / ordered` written directly (`Hud.Phone.cs:204, 222-223`), `SetRally` (`RtsController.cs:1114`, `RtsController.Site.cs:57`), `game.rally =` (`RtsController.cs:1118`), `game.arrival =` (`Hud.cs:576`).
- Building: `PlaceSite` (`RtsController.Site.cs:177`), `PlaceRun` (`RtsController.cs:1218`), `TryPlace`, `Undo`, `BuildAddon`, `CancelAddon`, `CancelSite`, `SellSite`, `Repair`, `Upgrade`, `Salvage`, `Restore`, `BuildFob` / `BuildFobAt`, `Secure`, `Demolish`, `Disarm`, `StartResearch`, `CancelResearch`.
- Support: `CallAirstrike`, `CallGunship`, `CallSpectre` (`RtsController.cs:331-333`), then the AC-130's own per-frame input (`Spectre.cs:301-331, 390-417`).

All are applied the moment the UI event fires, in whatever order Unity runs `RtsController.Update`, UI Toolkit callbacks and `Game.Update` that frame (no script execution order is set; every `.meta` has `executionOrder: 0`). Commands take object references; buildings have an `id`, structures have a cell, **units have no stable id**.

Player-flown modes that exist: only the AC-130 (`Spectre.cs`). The called gunship flies itself (`Gunship.cs`); the light helicopter is an ordinary unit moved with `MoveTo` (`Unit.cs:215, 400-441`). `Docs/GUNSHIP_MODE.md` is a design for a standalone mode and says nothing in it is built.

## 4. Answers

### 4.1 Determinism today

| Case | Verdict |
|---|---|
| Same seed, same bot, same machine, headless bench at fixed 1/30 s | **No.** Measured: 3 of 3 runs differ (section 2). |
| Same seed, same human inputs, same machine, live game | **No.** Variable step, per-frame sim, wall-clock and camera in the Random stream. There is also no input recorder to try it with. |
| Across browsers | No today, for the same reasons. After the fixes in 4.2: expected yes with the same wasm file (3.5), untested. |
| WebAssembly versus native | No, and not worth chasing (3.5). |

What the seed does guarantee today, and the bench confirms: the same city, loot, twists, push sides and sizes, draft offers and crate times (`-plandump` identical, `Docs/GAME_DESIGN.md:594`).

### 4.2 Changes needed, in order

| # | Change | Where | Effort |
|---|---|---|---|
| 1 | **Fixed sim tick with an accumulator.** One tick length for everyone; 1/30 s matches the bench the balance was measured on (60 Hz doubles replay cost). Speed 2x/3x means 2 or 3 ticks per 1/30 s of real time. Draw stepped, or interpolate unit transforms and the crowd's `px/pz` between the last two ticks. | `Game.cs:1639-1649` | 1-2 days for the loop, 2-4 more if interpolating |
| 2 | **Bring all sim into the tick.** Gunship, AC-130 (timers, shots, landing shells, time on station), airstrike, collapse strike and lot opening, helicopter crash, draft delay; replace `Time.frameCount` keys with the tick number. No opening film in ranked. | `Gunship.cs:89`, `Spectre.cs:262`, `Game.cs:1119-1149, 1644`, `Game.Lots.cs:218`, `HeliBody.cs:176`, `Unit.cs:310`, `Game.Base.cs:661` | 2-4 days |
| 3 | **Sim randomness on its own seeded generator**, written in C# with integer state (PCG or xoshiro), derived from the ticket seed, drawn only inside the tick. Everything cosmetic moves to a separate effects generator. About 110 sim sites change; the 136 cosmetic sites and `Fx.R()` switch source in one place each. Move `game.Noise` out of `Fx.Explosion`. | 3.1 | 1-2 days |
| 4 | **Cut the view out of the sim.** Replace `Seen` with a rule that does not ask the camera; use the fixed muzzle point in the sim always (keep the animated one for tracers); keep unit position and yaw in plain fields and stop reading `transform.forward/right`, `Vector3.Angle`, `PerlinNoise` for outcomes; freeze clip paces and strides into a sim table. | `ZombieHorde.cs:261, 1027`, `SoldierActor.cs:203`, `Unit.cs:431, 617, 670, 724`, `Gunship.cs:163, 198-209` | 2-3 days |
| 5 | **One canonical start.** `StartRun` resets every piece of sim state (generators, squad counter, kill-pay carries, noise list, horde counters, tick number); warm-up leaves nothing behind; ranked forces web limits, no perks, no free rerolls, no film; tunables locked. | `Game.cs:368-388`, `WebWarm.cs`, `Meta.cs:31, 42` | 0.5-1 day |
| 6 | **A command layer.** Every order in 3.7 becomes a small value (opcode, tick, ids, cells or centimetre coordinates) put on a queue and applied at the start of the next tick; the recorder is the queue. Stable unit ids. The formation code either moves into the sim or the command carries each man's resolved destination. The UI stops writing sim fields. | `RtsController*.cs`, `Hud*.cs` (about 40 call sites) | 3-5 days; the largest item |
| 7 | **State hash every N ticks** (for example every 150 ticks = 5 s): supply, wave, horde count and positions and health, units, structures, generator state; floats by bit pattern with NaN canonicalised. Stored in the run file; the server compares as it replays and stops at the first mismatch. Fix the one dictionary-order use (`Game.Director.cs:154`) with a fixed side order. | new | 1 day |
| 8 | **Replay mode and harness.** A mode of the web build that takes a log, runs ticks as fast as it can with cameras off, and returns final hash, wave and score through the jslib; a headless Chrome driver; the ticket pins the build hash and the server keeps old builds for as long as tickets live. | new, `Horde.jslib` | 3-5 days plus hosting |
| 9 | **A determinism test in the bench.** Record a bot run, replay it twice, compare hashes; the same log in Chrome, Firefox and Safari. Run on every commit: one stray `Random.value` in sim code breaks ranked silently. | `Bench.cs` | 1-2 days |
| 10 | Only if a native replay is wanted: fixed-point or software-float math for everything in the sim. | all sim math | 1-3 weeks and a standing risk; not recommended |

Items 1 to 5 also fix things that matter without ranked: the frame-rate advantage, the bench measuring a different game from the one played, and bench noise (a repeatable bench needs far fewer seeds per question).

Which replay host is realistic:
- **(a) The same wasm build, headless Chrome: yes, the route to take.** It is the only host with the same float results for free. Plain Node is not realistic: a Unity WebGL build expects a canvas, WebGL2, WebAudio and the DOM, and nothing in this build is prepared to run without them. Costs: about 70 MB of build to load per worker (`Builds/web_result.txt`: 68 MB), a few hundred MB of memory per instance, software GL. Its speed is unknown until measured.
- **(b) Native headless player: no for bit-exact verification** (3.5). It remains the right tool for the balance bench.
- **(c) Hand re-implementation: no.** About 9,500 lines carry sim logic (`Game*.cs` without the bots 4,900, `ZombieHorde.cs` 1,234, `Unit.cs` 848, `CityBuilder.cs` 592, `MapGrid.cs` 343, `Spectre/Gunship/HeliBody` 1,117, plus `Upgrades`, `UnitSpec`, `Rng`), mixed with presentation code, changing with every balance round, and it would have to match IL2CPP's float results and both random generators bit for bit. Every mismatch is an honest player flagged as a cheat.

### 4.3 The input log

Contents:
- Header: ticket id, seed, build hash, sim version, tick rate, ranked options.
- Commands: tick (delta, 1-2 bytes), opcode (1 byte), arguments. Unit ids 2 bytes; cells 2 bytes (210 x 210 grid, `MapGrid.cs:11`); world points as two 16-bit centimetre values (the map is 420 m square); yaw 1 byte.
- State hashes every N ticks, final hash, final wave, kills, time.
- Pause, speed changes and camera are not needed for the result once the tick is fixed; log pause and speed anyway (a few bytes) for wall-clock checks against the ticket.

Size for a 20-minute run (36,000 ticks at 30 Hz). **An estimate from the command shapes; there is no recorder to measure:**
- move orders dominate: 150 to 400 orders x about 10 men x 7 bytes if each man's destination is logged = 10 to 28 KB; 2 to 5 KB if the order is logged as group plus destination and the formation is resolved in the sim;
- training 300 x 4 bytes, walls 200 cells x 3 bytes, research, calls, drafts: under 3 KB together;
- hashes every 5 s: 240 x 8 bytes = 2 KB;
- AC-130: see below, at most about 2.5 KB a sortie.

Total about 10 to 50 KB raw, 5 to 20 KB compressed. The server should cap the size and the commands per tick, or a macro can make it megabytes.

Player-flown modes:
- **AC-130** (the only one that exists): do not record the mouse. Record each shot as it is fired: tick, gun (2 bits), the aimed ground point before scatter (2 x 16 bits), and the early exit. The sim owns gun cooldowns, clip, reload, scatter (from the sim generator), shell flight and time on station, and rejects a shot the gun could not have fired. Whether a shot lands on a roof must be recomputed in the sim from the orbit position, which is already a pure function of time on station (`Spectre.cs:298, 277`), not from the shaken camera. Worst case the 25 mm fires every 0.07 s with a 120-round clip and 4 s reload (`Spectre.cs:27`): about 390 shots in a 40 s sortie, 6 bytes each. Sorties are at least 190 s apart (40 s on station plus the 150 s cooldown, `Game.cs:46`).
- **Called gunship**: no input beyond the call and its target point; it only has to run in the tick.
- **Light helicopter**: ordinary move orders.
- The designed standalone GUNSHIP mode, if built, should follow the AC-130 pattern from the start.

### 4.4 Replay speed and cost

The only measured figures are the native Windows bench (Mono, no graphics, 30 Hz), on this machine (i7-12800HX), usually 8 processes at once:
- all 1,068 logged runs: 752,373 simulated seconds in 110,531 real seconds = **6.8x real time** overall; median per run 8.6x, 10th to 90th percentile 4.5x to 13.2x;
- the 79 runs of 1,000 to 1,500 simulated seconds (the 20-minute class): **median 7.7x**, range 3.4x to 17.7x;
- the 47 runs longer than 1,800 s (late waves, 2,600 alive for most of the wave): median 4.5x, minimum 2.8x;
- my six runs today (first three waves only): 16x to 19x.

So one 20-minute run costs about **2.6 CPU-minutes** to re-simulate natively at the median (1.1 to 6 minutes across the range), on one core. A 100 to 160 minute run to wave 30 (`Docs/GAME_DESIGN.md:551`) at the late-wave 4.5x costs 22 to 36 CPU-minutes.

For the WebAssembly replay in headless Chrome there is **no measurement**. IL2CPP is usually faster than Mono on loops like the horde tick and wasm somewhat slower than native IL2CPP; where that lands, and how much the page still spends on rendering it cannot fully switch off, must be measured before sizing the service. Add a fixed cost per verification for starting the browser and loading the build unless workers are kept warm. Plan for: verify every run that would enter the visible board (top N per day), sample the rest, and let the state hashes cut a forged run off at its first 5 s window.

### 4.5 Fallback: bounds from the ledger

What `Ledger.cs` records, per wave row (`Ledger.cs:19-29`): wave number; supply before and after; income by 16 sources (Start, Kills, Strays, WaveBonus, Outposts, Landmarks, HoldBonus, Crates, Loot, Windows, Survivors, EarlyCall, Alpha, Cards, Refund, Debug); spend by 10 sinks (Units, Fortifications, Calls, Repairs, Holdings, Rerolls, Demolish, Ammo, Buildings, Research); holdings, holdings lost, men garrisoned at the close, peak infected alive, time opened, wave start, clear time, rifle hits to kill. Plus run totals and a count of rows where before + in - out does not equal after (`Ledger.cs:28, 56`). It does not record kills, men lost, post health, force size, what was built or trained, cards taken, or anything about damage dealt. It is written by the client.

Bounds a server can check from a submitted ledger and the seed:
- Arithmetic: every row balances; each row's opening supply is the previous row's closing supply; the first row starts with exactly 400 from Start (`Game.cs:55`) in ranked; Debug is zero.
- Wave bonus is exactly 60 + 15 x wave (`Game.Director.cs:61, 91`).
- Kill income per wave is at most `Bounty(wave, twist)` x kill-pay multiplier (`Game.cs:1085-1087`, `Game.Director.cs:89`); the twist comes from the seed, and the multiplier is at most x2.34 by the design (`Docs/GAME_DESIGN.md:259`).
- Loot is a sum of distinct buildings' loot values, all computable from the seed (`Game.Director.cs:394`).
- Crates: 200 each (`Game.cs:1762`), no more than one per 70 s of the run.
- Early call at most 60 per wave (`Game.cs:1856`); survivors at most 5 x 60 per wave end (`Game.Director.cs:481, 520`); outposts and cards bounded by rate x time.
- Spend: troop spend against force limit and prices; research and building spend against the price lists; reroll prices follow 60, 120, ... (`Game.cs:612`).
- Time: each wave's clear time has a floor (the pushes' start offsets from the seed plus the pour and the walk of 125 m or more, `Game.Director.cs:146, 180-184`); total game time against wall-clock time between ticket and submission, at no more than 3x.
- Peak alive at most 2,600; hits-to-kill consistent with the wave's health and the research that was paid for.
- An outlier rule: a run more than a few waves past what the skilled bot reaches on that seed is held for review.

What these cannot catch:
- **A forged ledger.** Anyone who knows the rules above can write rows that satisfy all of them for any wave number. The bounds check accounting, not the fight.
- God mode, a hardened post, a damage or fire-rate multiplier, instant reloads, slowed infected: none of it shows in supply. Kill income is capped per wave whatever kills them, so a cheat that only makes the army stronger leaves a perfectly normal ledger.
- Free units or buildings, if the client also writes the matching spend it never paid.
- Speed manipulation inside the plausible time window, the `?probe` door if its effects are kept within the bounds, and any automation of play.

So the fallback protects the board against a casual memory edit and nothing more. If full determinism slips, the honest framing is an "unverified" board with outlier review, and a verified board only when replay exists.

### 4.6 Risks

1. **Regression.** After the work, one new `UnityEngine.Random`, `Time.deltaTime`, camera read or dictionary iteration in sim code silently breaks verification, and honest players are rejected. Item 9 (a replay test on every commit) is not optional.
2. **Build pinning.** A replay is only valid on the exact wasm it was played on. Every deploy invalidates open tickets unless the server keeps old builds; the "deploy after each round" habit makes this a daily event.
3. **Cross-browser float identity is argued here, not tested.** It rests on the wasm spec and on the math living inside the wasm (checked for this build). A Unity or Emscripten upgrade, a different code-optimisation setting, or enabling wasm SIMD or threads must be re-checked. NaN payloads must never reach a hash or a comparison.
4. **Replay speed in headless Chrome is unknown.** If it is near real time, verifying everything is unaffordable and the design becomes "verify the top of the board".
5. **Replay proves the inputs produce the result, not that a human made them.** With the seed in the client, a bot or an offline search over inputs (tool-assisted play) passes verification. Defences are outside the sim: one ticket per attempt, wall-clock bounds, limits on command rate, review of the top entries.
6. **Tick rate changes balance.** At 30 Hz fast guns fire less often than at 60 fps today (3.2). Cooldowns should carry their remainder when the tick lands, and the hard round in `BALANCE_HARD.md` needs one re-measure afterwards.
7. **Presentation coupling goes deep.** Unit state lives in `Transform`s and the horde's speed in an art asset. Item 4 touches code the game's feel depends on; budget for visual regressions (interpolation, muzzle and tracer alignment).
8. **The command layer is a wide refactor of UI code that is being reworked on this branch.** Doing it while `ui-touch-rework` is open invites conflicts; sequence it after that branch lands.
9. **Checkpoint and resume** (`Docs/GAME_DESIGN.md:551-555`: resume rebuilds positions, up to 3 times in ranked) does not fit replay verification as designed. A resumed run needs either a replay from tick 0 across the resume, or a rule that a resume is a new ticket.
10. **The bench is noisier than it needs to be today.** Three identical commands gave three results; conclusions in `BALANCE_HARD.md` drawn from single runs per seed carry that noise. Items 1 to 5 remove it.

## 5. Open questions

- Does `Time.unscaledTime` follow the wall clock under `Time.captureDeltaTime` in batch mode? (Decides whether the `Sfx` gates are the bench's noise source. A one-line log would answer it.)
- How fast does the web build step the sim in headless Chrome with drawing off?
- Does Mono in this Unity version compute `float` expressions in single precision? (Only matters if a native replay is ever attempted.)
- Tick rate: 30 Hz as the bench, or 60 Hz as most players see today?
- Should a move order be logged as the group and destination (formation in the sim) or as each man's destination?
