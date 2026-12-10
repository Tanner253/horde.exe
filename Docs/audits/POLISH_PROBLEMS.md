# HORDE.EXE - polish work list: models, animation, the city, and feel

Date 2026-12-09. Tree: `ui-touch-rework` at `70651a8` (fixed 30 Hz tick). Nothing under `Assets/` is modified in the working tree, so the line numbers below are the committed ones.

Sources merged: `polish-models.md` (PM, models and animation), `polish-city.md` (PC, the city), `polish-feel.md` (PF, game feel). 49 findings in, 39 work items out after merging duplicates and dropping what did not hold.

## What the owner asked

A polish pass on how the game looks, moves and feels, for people who have never seen it. The owner named two things. These are his words as the auditors recorded them; the original message was not among the notes I had:

- "the turret gunners are just floating guns"
- "the city grid feels too rigid"

The owner has also approved ranked play, which replays every run from its seed. So every item below is tagged:

- **P (presentation).** It changes only what is drawn or heard. It may read the simulation; it never writes it, never adds a field to a hash, and draws only from `UnityEngine.Random` (or `Fx.R`), never from `Rng.Sim`, `Rng.Field`, `Rng.Bot`, `Rng.City` or a Director or Draft stream.
- **F (fight or map).** It changes the fight or the map. Its dice must come from the seeded simulation (`Rng.Sim`) or the city seed. Every seed's run changes, so it needs a bench run and a new `CityVersion` or build for ranked.

## How this was checked

- Read only. Nothing in the repo or in Zona was edited, built or run. "Confirmed" means I opened the cited function and the code does what the finding says. It does not mean I reproduced it in play.
- Screenshots opened: `polish-models/shots/p15_nest_street_close.jpg`, `p44_clump_crop.jpg`, `p08_build_b_crop.jpg`, `p32_heli_crop.jpg`, `p36_roof.jpg`; `polish-city/shots/minimaps_3_seeds.jpg`; `polish-feel/shots/r1_w3_12.jpg`. Each supports the finding that cites it. The other shots were not opened, so findings that rest only on them say "seen by auditor".
- Sizes: S = under about an hour, M = half a day to a day, L = more.
- Paths are under `Assets/Scripts` unless they start elsewhere. The auditors' screenshots are under `C:/Users/perci/AppData/Local/Temp/claude/s/418215013834/scratchpad/` (`polish-models/shots/`, `polish-city/shots/`, `polish-feel/shots/`). That folder is temporary.

### Rules every item must keep (read before building any of them)

1. **The tick and the frame.** `Game.Update` runs whole ticks of 1/30 s (`Game.cs:1989-2019`). `Game.LateUpdate` then draws units and shells part-way between ticks with `Alpha` (`Game.cs:2022-2028`). The horde draws itself in `ZombieHorde.LateUpdate` (`ZombieHorde.cs:1211`). Anything set inside a tick moves at 30 Hz and looks stepped. Per-frame motion (slewing, recoil, wheel spin, rising) belongs in a LateUpdate draw pass that reads tick state.
2. **What is hashed is simulation.** `Game.Hash` (`Game.cs:1883-1985`), `Unit.Hash` (`Unit.cs:168-177`) and `ZombieHorde.Hash` (`ZombieHorde.cs:311-323`) list every number the next tick is decided from. A new draw-only field (a drawn yaw, a recoil timer, a hurt flash) must stay out of those lists, and no tick code may read it.
3. **Never move a simulation point to match the picture.** Shots are traced from `Unit.GunAt` (simulation) and drawn from `Unit.MuzzleAt` (picture) (`Unit.cs:227-235`). Keep that split everywhere:
   - The mortar's `from` (`Game.Build.cs:487`) goes into the shell record, and that record is hashed (`Game.cs:1950`). To start the drawn shell at the tube, offset it in `DrawShells`, not in `from`.
   - The Command Post's `from` (`Game.cs:1737`) feeds only `fx.Tracer` and `fx.Muzzle`, so it may move.
4. **Transforms that are simulation.** A unit's `transform.position` and `yaw` are hashed. Turn or tilt its `body` or `view` children (`Unit.cs:27-30`) for looks, never `transform`.
5. **The city stream.** `CityBuilder.Build` draws from `Rng.City` (`Game.cs:149`), and `SeedCity` keeps drawing from the same stream straight after the layout (`Game.Director.cs:413`). One extra or missing draw in the layout moves every sleeper and every loot roll. City decoration that must look the same for a seed draws from its own `new System.Random(Rng.Mix(Rng.Seed, Rng.CityStream, pass))` with `pass >= 1`, never from `Rng.City`.
6. **How to prove an item is P.** Run the bench with the state hash before and after the change, on the same seed:
   `HORDE.exe -batchmode -nographics -auto out.txt 1 -seed 7 -towave 3 -fps 60 -hash h.txt -hashparts`
   The two hash files must match line for line. The bench skips drawing (`Bench.Blind`), so also run the same line from the Editor in Play mode (`Bench.Launch("-auto C:/path/out.txt 1 -seed 7 -towave 3 -hash C:/path/h.txt")`, `Bench.cs:31`), where LateUpdate code does run. For F items, run `-auto` over seeds 1 to 8 (50 for city changes) with `-policy skilled` before and after, and compare the wave reached.
7. **Where to look.** The default camera distance is 75 (`CameraRig.cs:15`; range 24 to 240). H frames the post at 118 (`RtsController.cs:518`). Tab is street view (pitch 20, distance 26, `CameraRig.cs:99-114`). The web build with `?probe` takes `Probe.View(d)` to set a distance, plus `Probe.Supply`, `Probe.Buy`, `Probe.Wave`, `Probe.Seed`, `Probe.Lose` and `Probe.Hash` (`Probe.cs:48-102`).

## Refuted or corrected claims

1. **"Specials march in lockstep because they spawn with the same clip time" (PM 11): refuted.** Clip time is random at spawn (`ZombieHorde.cs:405`, `Random.value`), and every body gets a cadence of 0.96 to 1.04 (`:348`). One still frame does not show lockstep. Widening the cadence is optional and kept in 4.2.
2. **"The death_knock and death_back clips are unused" (PF 8): refuted.** The shot-death pool takes every death clip except `death_blown` and `death_burn` (`ZombieHorde.cs:171-172`). The blast throw in 3.2 stands.
3. **"Add rotor wash to the helicopter as Gunship.cs does" (PM 13): already there.** `HeliBody.cs:148-153` washes below 24 m. The disc already casts no shadow (`:83`); the blades do (`:103`, `ShadowCastingMode.On`), and that is part of the dark ground under it.
4. **"Buildings go up with no sound" (PM 7): corrected.** `TickSites` puts dust every 0.45 s and plays the `place` thud on 35% of those (`Game.Base.cs:514-518`). The squash and the pipe frame stand.
5. **"Garrisoned men sit in one frozen line and fire from the roof centre" (PM 14): corrected.**
   - They climb out at the roof centre (`RoofPoint`, `Unit.cs:588-593`) and then walk to seats spread over the sides that face the pressure (`PlanRoof`, about `Unit.cs:530-585`). They fire from where they kneel (`MuzzleAt`).
   - With nothing near, every seat goes to the side facing away from the post. That is the line in `p36_roof.jpg`.
   - Muzzle flashes at windows would contradict men who are visibly on the roof. Dropped.
6. **"Hash grid.solid and grid.ground" (PC section 6): half done.** `Game.Hash` already adds `grid.solid` every tick (`Game.cs:1977`). `grid.ground` is not hashed, and `CityHash` covers only building rectangles and heights (`Game.cs:658-665`).
7. **"The groundwork changes nothing on screen and the bench gives the same results" (PC section 8): corrected.** Moving the layout to per-pass sub-streams changes every seed's city and moves its sleepers (rule 5). The shape stays the same, so compare spreads over many seeds, not seed against seed.
8. **"Eight wall surfaces unused, including corrugated_iron and rusty_painted_metal" (PC F4): corrected.** `corrugated_iron` and `rusty_painted_metal` are used by a script. These are unused: `anti_slip_concrete`, `bitumen`, `leafy_grass`, `painted_concrete_02`, `painted_plaster_wall`, `peeling_painted_wall`, `red_brick_plaster_patch_02`, `rough_plaster_brick_02`, `metal_plate_02` (all in `Assets/Env/Mat`).
9. **"Every parked car is the same Sedan or Van" (PC F6): corrected.** About 37% are env models: `covered_car` 14%, `uaz_469` 10%, `police_car` 8%, `zil_wreck` 5% (`CityBuilder.cs:367-368`). The rest are `Prefabs/Sedan` or `Prefabs/Van` with no tint, so repeated identical sedans stand.
10. **"Loop the first 40 frames of kneel_reload for breathing kneelers" (PM 6): unsafe as written.** `SoldierActor.Window` holds kneel and prone on frame 0 on purpose: the baked loops move the hands 25 cm and shook the rifle (`SoldierActor.cs:173-185`). Item 1.5 uses a procedural breath instead.
11. **"Building hits flash the card at Hud.Works.cs:506" (PM 17): line corrected.** The flash reads `hitT` at `Hud.Works.cs:454`. `Game.Base.cs:506` counts it down.

---

## P1 - What the owner named, and what every player sees in the first minute

Emplaced guns get crews and life first, then the worst animation faults, then the cheapest juice.

### 1.1 MG nest: a floating rifle over a plus sign of sandbags, nobody at it (impact 5, M, P) - confirmed
Sources: PM 1, PM 4, PF 1. The owner's example.
- **Seen now.** Two sandbag prefabs crossed in a plus. Above and behind them, one rifle (two for Twin guns) hangs at 1 m, attached to nothing (`p15_nest_street_close.jpg`). The build card says "A dug-in machine gun and its crew of two" (`Game.Build.cs:21`), but no crew is drawn. On each shot the gun snaps to the new aim with no recoil, and both barrels of the twin flash from one point.
- **Code.** `Game.Build.cs` `Dress`, Nest case (`:199-215`): `bag(0,0)`, `bag(0,90)`, a "Gun" holder at local (0, 1.0, 0) with `Prefabs/Rifle` at scale 1.9. `Game.cs` `TickNests` (`:2124-2147`): inside the tick, `gun.rotation = Euler(0, aim, 0)` (`:2138`) and one muzzle at `s.pos + (0,1.25,0) + rot*(0,0,1)` (`:2139`).
- **Fix.**
  1. *Bags* (in `Dress`). Replace the cross with 5 `Prefabs/Sandbags` in a horseshoe: radius 1.15 m, at -90, -45, 0, 45 and 90 degrees round the centre, each turned to face out, open at the back. Add a second row at scale 0.8 on the three front pieces.
  2. *Mount.* A tripod from `MeshBuilder.Box` (`MeshGen.cs`): three legs 0.05 x 0.75 x 0.05 splayed 25 degrees, and a receiver 0.14 x 0.12 x 0.45, in `Palette.Metal`. Put the "Gun" pivot on top at y 0.75 and the rifle on it at scale about 1.3. For level 2, two cradles side by side on one wider receiver.
  3. *Ammo.* `weapons_case` (already in) at scale 0.35 at the gunner's knee. Zona's `ammo_box.glb` is better (see the asset list).
  4. *Crew.* `SoldierActor.Create(pivot, UnitSpec.Of(UnitType.Gunner))`, 0.7 m behind the receiver and parented to the pivot so he turns with the gun, playing `kneel`. Add a second man (a loader, kneeling 0.8 m to the side, not parented) so the card's "crew of two" is true. The twin gets a gunner on each gun.
  5. *Draw pass.* Add `DrawNests()` to `Game.LateUpdate`.
     - The tick keeps only `s.aim` (a new draw-only float on `Structure`, not hashed) and a shot counter.
     - The draw pass turns the pivot with `Mathf.MoveTowardsAngle(drawn, s.aim, 300 * dt)`.
     - On each new shot it kicks the rifle -0.06 m along local z, springing back over 0.08 s with 1 to 2 degrees of pitch, and calls the gunner's `Kick()`.
     - The gunner plays `kneel_reload` after 1 s with no target.
     - Remove the `gun.rotation` line from `TickNests`.
  6. *Twin muzzles.* In `TickNests`, alternate the drawn muzzle between `rot*(-0.25,0,1)` and `rot*(0.25,0,1)` (fx only; `horde.Damage` does not use it).
  7. *Optional.* A brass spark (`Fx` tile `Dot`, about 0.4 s, falling) and Zona `casing.wav` quietly on 1 shot in 4. Zona `shot_50.wav` as the nest's own voice instead of `shot_ak`.
- **Check.** Build a nest and upgrade it to Twin guns. Look from street view (Tab, distance about 26) and from distance 40.
  - Before: rifles in the air, no men.
  - After: a horseshoe, a tripod, two kneeling men; the gun swings smoothly to each new target and kicks; the twin's flashes alternate left and right.
  - Run the hash check (rule 6).

### 1.2 Mortar pit: a slab in four bags, no crew, never aims, fires a hand grenade (impact 4, M, P) - confirmed
Sources: PM 9, PF 1.
- **Seen now.** A dark box tube tilted 24 degrees in a square of four bags. It never turns or kicks. The round in flight is the frag-grenade model. The card says "Its crew of two takes 2 force" (`Game.Build.cs:22`); nobody is there. Seen by auditor (`22-mortar-close.jpg`, not opened).
- **Code.** `Game.Build.cs` `Dress`, Mortar case (`:217-236`). `TickWorks` mortar branch (`:481-497`) calls `Lob("w_frag", from, ...)` with `from = s.pos + up*1.6` (`:487`). `Lob` (`Game.cs:1101-1107`) instantiates the model. `DrawShells` (`Game.cs:1157-1175`) flies it.
- **Fix.**
  1. *Tube.* An 8-sided tube from 8 thin boxes round an axis, a baseplate 0.7 x 0.06 x 0.7 and a bipod. Put it on a "Tube" pivot.
  2. *Aim and recoil.* The tick records `s.aim` and `s.range` (draw-only). The draw pass yaws the pivot to the target and pitches it 45 to 80 degrees by range, at 90 degrees/s. On fire, slide the tube 0.12 m down its axis and settle it over 0.25 s. `fx.Dust` at the baseplate is already called in the tick (`:493`).
  3. *Crew.* Two `SoldierActor`s: one kneeling at the tube (`kneel`), one loader playing `throw` (Crouch_Pull_and_Throw) timed to end as the round leaves.
  4. *Shell.* Pass `"propane_tank"` at about 0.18 scale instead of `"w_frag"` (the model name is drawing only), and point it along its flight in `DrawShells`. Keep `w_frag` for hand grenades and `LaunchShell`. To start the drawn shell at the tube's mouth, offset it in `DrawShells` for the first 0.1 s. Never change `from` (rule 3).
  5. *Layout.* A ring of 6 bags instead of the square.
  6. *Sound.* Zona `shell_in.wav` as the loader drops the round. `thud.wav` is already loaded as `place`; `thud_2.wav` is unused.
- **Check.** Armory, then a mortar pit, wave 2 or later, distance 40 and street view. The tube turns towards the crowd and lifts for close shots; two men work it; a capsule shell flies. The hash check matches.

### 1.3 Gun truck: empty hatch, wheels that never turn, a body that glides (impact 4, M; gunner alone S, P) - confirmed
Sources: PM 8, PF 1.
- **Seen now.** The ring hatch under the roof gun is empty. Moving, the body slides flat: no wheel turn, no pitch on starting or braking, no roll in turns, no exhaust. Seen by auditor (`p28_truck_top.jpg`, `p29_truck_*`); the empty hatch is also visible in `r1_w3_12.jpg`.
- **Code.** `Unit.TruckTurret` (`Unit.cs:79-114`) splits `Prefabs/Truck` into body and gun by triangle centre. `Unit.Draw` turns the turret between ticks (`:212`). A grep for wheel, suspension and exhaust in `Unit.cs` and `Game*.cs` finds nothing.
- **Fix.**
  1. *Gunner (do first).* A `SoldierActor` parented to the "Turret" pivot, standing in the hatch with the hips at ring height (about `TurretAt.y - 1.1`; the body hides the legs). He plays `aim` and gets `Kick()` per shot from `Fight`.
  2. *Wheels.* In `TruckTurret`, also classify triangles with centre y < 0.9 and |x| > 0.8 into four wheel meshes by quadrant. Give each a pivot at its centre. In `Unit.Draw`, turn them by distance drawn / wheel radius, and yaw the front two by the turn rate x 0.3.
  3. *Body.* In `Unit.Draw`, spring `body` pitch from forward acceleration and roll from speed x turn rate, clamped to 3 degrees and damped at 8/s. Never turn `transform` (rule 4).
  4. *Exhaust.* `fx.Smoke` at the tailpipe every 0.25 s while moving, with a heavier puff on pulling away.
- **Check.** Motor Pool, buy a truck, drive it in circles at distance 40 and in street view. A man in the hatch turns with the gun; the wheels roll; the body dips when braking and leans in turns; smoke at the back. The hash check matches.

### 1.4 Command Post: an orange cube on a pole, nobody there, a gun that fires from the air (impact 4, M, P) - confirmed
Source: PM 10.
- **Seen now.** A static camo tent with crates and barrels. Over it, a 9 m pole with a crossbar and a flat, unlit, orange cube. The post fires at the horde, but its tracers start 3.6 m above the tent in empty air. The post has no flag and no people.
- **Code.** `Game.cs` `BuildHq` (`:260-327`): pole and crossbar (`:291-292`); "Beacon" cube, `Mats.Unlit(Palette.Danger, 1.6f)` at scale 0.35 (`:310-317`); a point light "Flood". `TickBases` (`:1724-1742`): `from = s.pos + up*3.6` (`:1737`), for FOBs too.
- **Fix.**
  1. *Gun.* Put the item 1.1 nest kit (horseshoe, tripod, rifle, gunner) on the tent's front corner. Draw the tracer and flash from its muzzle: change `from` in `TickBases`, which feeds only `fx` (rule 3). The same applies to a FOB, and to a second kit when the post is fortified (spec "second gun").
  2. *Beacon.* Replace the cube with a lamp housing of 8 boxes, about 0.25 m, whose emission pulses at 1 Hz through a `MaterialPropertyBlock`. Or put `street_lamp_01` (already in) beside the tent. Use the pole for a flag (item 3.8).
  3. *People.* Two sentries (`SoldierActor`, idle and scanning as in 1.5) and a radio operator kneeling at the `weapons_case` already there (`:306-308`).
- **Check.** H (distance 118), then zoom to 40. The orange cube is gone; a crewed gun sits at the tent's corner; in wave 1 its tracers leave that barrel. The hash check matches.

### 1.5 Idle soldiers are statues, and snap from run to stance (impact 4, S+S, P) - confirmed
Sources: PM 6, PM 12.
- **Seen now.** With nothing in range, every man holds one pose: kneelers and prone men on one frame, the rest rocking inside 20 frames of `aim`. Men pop into kneel or aim in one frame on arrival. Slow moves play a sprint over a glide. Seen by auditor (`p22_state.jpg`, `p21_run_*`, `p23_run_grid.jpg`); the frozen roof line is visible in `p36_roof.jpg`.
- **Code.** `SoldierActor.Window` (`SoldierActor.cs:180-185`) holds `kneel` and `prone` and limits `aim` on purpose (correction 10). `Unit.Pose` (`Unit.cs:885-919`) uses only `run` and `run_aim` while moving, and `kneel`, `prone` or `aim` at rest. The baked `idle` clip (120 frames, kind `idle`, steady barrel) is played only once, at build (`SoldierActor.cs:114`). `walk_aim` is baked (`ArtSource/soldiers/bake.json`) and never used.
- **Fix** (all in `Unit.Pose` and `SoldierActor`, no simulation field touched):
  1. At rest and `combat <= 0`, standing men play `idle` at 0.9 to 1.1x with a random phase, not `aim`.
  2. Kneel and prone keep frame 0. Add a draw-only breath in `SoldierActor.LateUpdate`: the actor's local y moves ±0.01 m and pitch ±0.6 degrees on a 3 to 4 s sine, with a random phase.
  3. In a wave with no target, sweep the actor's local yaw ±20 degrees on a 3 to 5 s cycle (the actor transform, not the unit's).
  4. Moving under 2.5 m/s, or within 2 m of the path's end, play `walk_aim` through `actor.Move` (which already matches clip speed to ground speed).
  5. Fade into the stance over 0.3 s instead of 0.15 s. Delay the switch 0 to 0.25 s per man (`UnityEngine.Random`), so a squad does not drop as one.
- **Check.** PREPARE phase, distance 30: standing men shift their weight, kneelers breathe, and none of them move in step. Order a squad 6 m: they walk, not sprint, and settle one by one. In wave 1 the barrels still point at what they shoot. The hash check matches.

### 1.6 The horde clots into one pale mass and stands inside soldiers (impact 5, M, P) - confirmed in code; seen by auditor
Source: PM 2.
- **Seen now.** At an attacked Depot, about 60 infected fill one vehicle's footprint, with heads and arms through each other (`p44_clump_crop.jpg`). Round soldiers they stand inside the men, and health bars float over soldiers who cannot be seen.
- **Code.** `ZombieHorde.LateUpdate` (`:1211-1253`) draws each body at its interpolated simulation position with nothing added. Separation in the tick is coarse, per cell.
- **Fix** (drawing only; the simulation positions stay):
  1. Keep a draw-only offset per body (two new float arrays, not hashed, copied in `Remove` like `wasX`). For a body that is `attacking` within 2 m of its target, ease the offset over 0.3 s onto a slot round the target: angle = hash(i), radius = target radius + 0.55 m x (1 + its rank in the cell list / 6).
  2. Add a cheap push-apart in the draw: for bodies in the same cell (the `head`/`next` lists, `:44-45`), move each pair apart by up to 0.25 m.
  3. Back ranks (rank > 6) play `attack_slam` at 0.7x with a phase offset, so they reach over the front rank.
  4. Tracers aimed at a body may end up to 0.5 m from where it is drawn. That is acceptable.
  - The same push could live in the simulation, but that changes ranked replays and needs the owner's yes (F).
- **Check.** Wave 3 or later, at a Depot or a sandbag line under attack, distance 30. The attackers form a ring two or three deep; no soldier is hidden inside a body. Frame time at 2,000+ bodies is no worse than 1 ms more (`msDraw`, `ZombieHorde.cs:1312`). The hash check matches.

### 1.7 Gunfire cannot be seen from where the game is played (impact 4, S, P) - confirmed
Source: PF 2.
- **Seen now.** At distance 60 to 118, rifle fire shows as rare yellow specks and no tracers, so a line of 12 riflemen looks idle (`r1_w3_12.jpg`: one flash in the squad). Hits leave no mark unless the kill is gory.
- **Code.** `Fx` tracer draw: life 0.07 s, width 0.028 m, segment up to 3.2 m (`Fx.cs:612-624`). `Fx.Muzzle` adds a light 30% of the time (`:212`).
- **Fix.**
  1. Scale tracer width and segment with the camera: width = 0.028 + 0.0011 x `rig.distance`; segment = 3.2 + 0.03 x distance. Life 0.09 s, with a brighter head.
  2. On a hit, 1 in 3 calls `fx.Spark` or a small dark-red puff at chest height, capped per frame.
  3. On a miss, a `fx.Dust` flick on the ground at `tp` (the miss branch is at `Unit.cs:841`).
  4. Effects called from the tick use only `UnityEngine.Random` (the existing pattern).
- **Check.** Wave 1 at distance 75 and 118: each rifleman's fire reads as a line of tracers into the crowd. Frame rate in wave 4 at 1080p stays within 5% of today's 47 fps. The hash check matches.

### 1.8 One gun sound for three weapons, and no left or right (impact 4, S, P) - confirmed
Source: PF 3.
- **Heard now.**
  - Riflemen and assault use `shot_ar`. Gunner, nest, post and truck use `shot_ak`.
  - Grenadier, breacher and sniper all use `shot_barrett`, at pitches 1.7, 1.2 to 1.4 and 1.0 (`Unit.cs:759, :822, :828`).
  - Every source has `spatialBlend = 0` and no pan (`Sfx.cs:474`), so a fight on the left sounds the same as one on the right.
  - Six imported recordings are never loaded: `Assets/Resources/Audio/siren.wav`, `bullet_crack.wav`, `c4_beep.wav`, `shot_aks.wav`, `shot_aks_2.wav`, `thud_2.wav`.
- **Fix.**
  1. *Grenadier.* Copy Zona `shot_m32.wav` and use it for the launch. Keep `shot_barrett` for the sniper only.
  2. *Breacher.* Zona `shot_shotgun.wav` and `shot_shotgun_2.wav`.
  3. *Assault.* `shot_aks` and `shot_aks_2` (already in), picked at random.
  4. *Hits.* `bullet_crack.wav` plus Zona `bullet_crack_2..5.wav` as quiet ticks, limited by `minGap`. Zona `z_hurt.wav`..`z_hurt_4.wav` for brutes taking hits.
  5. *Explosions.* Layer `stone` (already loaded) and Zona `crash_tin.wav`..`_3` under the rumble.
  6. *Stereo.* In `Sfx.Play` (`:478-491`), set `panStereo` from the sound's screen x (`cam.WorldToViewportPoint`), -0.7 to 0.7.
  7. Add the new files to `CREDITS.md`. Zona's `CREDITS.md` gives the sources: Snake's gun sounds, Kenney CC0, freesound CC0.
- **Check.** By ear (not done in this audit): a grenadier, a breacher and a sniper side by side sound different; a push from the left is heard on the left. The hash check matches.

### 1.9 Walls, guns and buildings vanish when destroyed, and show no damage first (impact 5, M, P) - confirmed
Sources: PM 3, PM 17, PF 7.
- **Seen now.**
  - A Depot under heavy attack looks new: it does not shake, chip or smoke. Only the HUD pin and toast react (`p44_clump_crop.jpg`: an intact Depot under "DEPOT UNDER ATTACK").
  - At 0 hp, a sandbag, nest or mortar leaves a dust puff and bare ground.
  - A Barracks goes in one frame to some dust and a toast.
- **Code.**
  - `Game.DamageStructure` (`Game.cs:1177-1241`) ends with `fx.Dust` and `Destroy(s.go)` (`:1239-1240`).
  - `Game.Base.cs` `SiteLost` (`:1009-1024`) adds a blast, dust, a toast and a pin; the object is destroyed by the line above.
  - `RemoveSite` (`:994-1006`) is the player's own demolition.
  - A building hit sets `works.hitT = 1.5` (`Game.cs:1184`), read only by the card flash (`Hud.Works.cs:454`).
- **Fix** (drawing only; the grid cells are already cleared by the existing code):
  1. *Hit feedback.* A draw pass over `structures`: when `hitT` rises, rate-limited to 4 a second per building, jitter `s.go`'s local position 3 cm for 0.08 s, `fx.Dust` on the side facing the nearest attacker, and Zona `hit_metal*.wav` for containers or `hit_wood*.wav` for tents.
  2. *Damage states by `hp / maxHp`.*
     - Walls and guns at 66%: tilt each bag child 4 to 10 degrees and drop one 0.1 m.
     - At 33%: hide one bag and add `fx.Smoke` every 1.5 s.
     - SiteModels buildings under 50%: darken x0.7 through a `MaterialPropertyBlock`.
     - Under 25%: `fx.Flame` at a random roof corner every 0.8 s.
  3. *Collapse instead of a pop.* Replace `Destroy(s.go)` with a coroutine.
     - Unparent the object; over 1.2 s sink it 60% of its height and tilt it 5 to 10 degrees away from the attackers, with `fx.Dust` and `fx.Filth`.
     - Then leave a wreck for 30 s or until the next wave: 2 or 3 bags knocked flat (y scale 0.5, random yaw) and the rifle lying flat for a nest; `junk_heap`, `old_tyre`, `cardboard_box_01` and `wooden_military_crate` on a building's footprint; `fx.Scorch`.
     - Use `UnityEngine.Random` throughout. Do **not** call `Game.Lots.Collapse` for site buildings: it draws from `Rng.Sim` (`Game.Lots.cs:252`). Copy only the look of its `Tumble` coroutine.
  4. *Sound.* `break_stone.wav` (already loaded as `stone`), Zona `break_wood.wav`..`_3` for tents and walls, `break_metal.wav` and `metal_creak.wav` for containers and the tower.
- **Check.** Wave 3, let the horde reach a Depot and a sandbag line; watch at distance 40. The Depot shakes and puffs at each bite, darkens and then burns as its bar falls, and sinks into a wreck. A sandbag line sags, then leaves flattened bags. The hash check matches.

### 1.10 Buildings stretch up from a flat sliver inside a white pipe frame (impact 4, M, P) - confirmed
Sources: PM 7, PM 22.
- **Seen now.** A Barracks at 30% is the finished model squashed in height, with smeared textures, inside a thin white wire box (`p08_build_b_crop.jpg`). Three Depots build the same way. There are no workers. Sandbags and walls pop up in one 0.18 s scale.
- **Code.** `SiteModels.Rise` (`SiteModels.cs:294-299`) sets body y scale from 0.03 to 1. It is called from `TickSites` inside the tick (`Game.Base.cs:513`), so it also moves at 30 Hz. `ScaffoldBox` (`:721`) is the pipe frame. `Finish` (`:301-306`) removes it. `Game.Build.cs` `Rise` (`:241-248`) is the wall pop.
- **Fix.**
  1. Call `SiteModels.Rise` from a draw pass with `built + step x Alpha`, not from the tick.
  2. Sink instead of squash: body local y from -height to 0 at full scale, behind a dark 5 cm foundation slab (`MeshBuilder`) over the footprint.
  3. *Better, later:* tag the `MeshBuilder` parts of each site as foundation, walls, roof and props, and show them at 0, 25, 60 and 90% with a 0.15 s `Ease.OutBack` pop.
  4. *Workers.* Two `SoldierActor`s with no weapon (or `UnitSpec` Medic) at the scaffold corners, facing in, playing `kneel_reload`. Remove them in `Finish`.
  5. *Sound.* Add Zona `nail.wav`..`_4`, `saw.wav` and `sledge.wav`..`_4` to the existing dust beat (`Game.Base.cs:514-518`).
  6. *Walls.* In `Game.Build.cs` `Rise`, drop each bag child from +0.6 m with a 0.05 s stagger and its own small `fx.Dust`. Play Zona `dig.wav`..`_5` or `take_heavy.wav`..`_5` per bag.
- **Check.** Build a Barracks at distance 40 and watch the full time: the tents rise out of the ground, or go up in stages, with two men working and hammering heard. Drag a sandbag line: the bags drop in one after another. The hash check matches.

### 1.11 Infected float over walls while still walking (impact 3, S, P) - confirmed
Source: PM 15.
- **Seen now.** Infected cross a sandbag line by sliding about 1 m straight up with their walk or run unchanged. Seen by auditor (`p31_fight_grid.jpg`).
- **Code.** `ZombieHorde.Tick`: `lift[i]` moves towards 1.05 over `Built` cells (`:1085`, simulation, hashed). The animation block that follows (`:1088-1132`) picks the clip; clip and time are not hashed. The draw adds `y = lift` (`:1242-1253`).
- **Fix.** In the animation block, while `lift > 0.05` and not biting, `SetClip(i, clip of attack_slam, false)` at rate 0.8. That reads as hauling over. In the draw, pitch the instance forward 20 to 30 degrees x (lift / 1.05). Do not touch `lift` itself.
- **Check.** Wave 2 with an unmanned sandbag line, street view: bodies haul themselves over with a forward lean, then walk on. The hash check matches.

---

## P2 - The city

**The plan in five lines.**
1. Groundwork with nothing new to see: per-pass city sub-streams, a seed-pure validation and repair pass, `grid.ground` in the hash, a `CityVersion` in the run log, and instanced drawing for clutter.
2. A presentation pass that does not touch the grid: car colours, more wall styles, roof clutter, a backdrop ring beyond the edge, and dressing for the base park.
3. A seeded road plan: 6 to 8 jittered lines per axis, widths 4, 6 or 8 to 10, uneven splits, superblocks. The base reserve and the N, E and W gates stay fixed.
4. Places with names: landmark lots, scenes, districts, silhouettes and a minimap that shows them.
5. One crossing that makes decisions: a canal north or a rail cut on a flank, with 2 or 3 bridges, behind a bench gate.

Stages 2 and 5 onwards change every seed's map (F). Do them before a ranked season starts, or tie a season to a `CityVersion`. That is the owner's call.

### What makes the city read as a rigid grid - confirmed
Sources: PC section 1 and F1, PF 9 and 15, PM 23.
- **Seen now.**
  - Three seeds give the same minimap: the same 7 x 7 roads and 8 x 8 equal blocks; only how each block is quartered changes (`minimaps_3_seeds.jpg`, opened).
  - From high up it is a checkerboard of flat-roofed boxes rising in one smooth ramp to the north.
  - The same base park sits in the same place every run.
  - Streets end in an empty green field.
  - The litter is the same every run.
  - "The south opens" at wave 6 never happens (see 2.7).
- **Code.**
  - `CityBuilder.MakeBlocks` is a fixed array (`CityBuilder.cs:67-73`). `RoadLocal` and `IsRoad` have the period 30 and width 6 built in (`:78-79`).
  - `IsPark` is always blocks (3,1) and (4,1) (`:81`). `CityInfo.hqX = 90, hqY = 30` (`:57`).
  - `Split` always cuts at the middle, 78% of the time (`:265-277`). Quarters are skipped 6% of the time (`:125`).
  - The same lattice is hard-coded in `PlaceCars` (`:356`), the roadblocks in `PlaceProps` (`:251`) and the markings (`:506-508`).
  - Litter uses `new System.Random(99)` (`:532`). The edge is one 1,400 m grass quad (`:543-551`).
  - No script outside `CityBuilder` calls `IsRoad` or `RoadLocal` (grep); everything else reads `grid.ground` and `grid.solid`.

Limits every stage keeps (PC section 3):
- The base reserve (cells x 72 to 137, y 12 to 47) stays fixed. The bots (`Game.Bot` `BotSpot`, `BotClassic` `lineY = hqY + 13`, `Game.Skilled` `SkD`), the wave-1 balance and the opening camera depend on it.
- North, east and west always have road cells 125 to 165 m from the post (`Game.Director.cs:149`).
- Everything is cells: rectangles or stair-stepped bands with one `solid` and one `ground` value each. The rest is drawing.
- No draw depends on which art loaded (the rule already kept in `PlaceCars`, `:369-371`), on the platform, or on a quality setting.

### 2.1 Stage 1: groundwork (M, F only in that each seed's city changes once) - plan
Source: PC sections 6 and 7.
- **Fix.**
  1. *Sub-streams.* In `CityBuilder.Build`, give each pass its own stream: `new System.Random(Rng.Mix(Rng.Seed, Rng.CityStream, pass))`, with pass 1 roads, 2 districts, 3 lots, 4 buildings, 5 scenes, 6 cars, 7 props, 8 trees, 9 litter, 10 decals. Leave `Rng.City` itself to `SeedCity`. A later prop pass then no longer moves the roads or the sleepers. Litter moves to pass 9.
  2. *Validation and repair, after the layout and before props.*
     - Flood-fill open cells from the post. A component that is not reached becomes `Lot` with a gate opened to the nearest road, or `Wall` if under 6 cells.
     - N, E and W each have at least 8 gate cells.
     - The flow distance from the post to each side's median gate is within 0.85 to 1.25 times today's value. Measure that once on the current lattice and keep it as a constant.
     - On a failure, apply a fixed repair that uses no dice (reopen the closed segment nearest that side, and so on). Never reroll.
  3. *Hash.* Add `grid.ground` to `Game.Hash` part 7 (`Game.cs:1977`). Add a `CityVersion` integer to the `run seed=` line (`Game.cs:390`) and bump it with every generator change.
  4. *Instanced clutter.* Keep one matrix list per (model, LOD, sub-mesh) and draw it with `Graphics.RenderMeshInstanced` in chunks, as the horde does (`ZombieHorde.cs:1295-1309`). Clearing a prop under a new building (`Game.Base.cs:469`, `city.loose`) becomes dropping its matrix. This is a prerequisite for stages 3 to 6 on phones. Today there are about 1,000 to 1,500 prop GameObjects (PC estimate, not counted by me).
- **Check.** The minimap and the look are unchanged in kind. The `city seed=` line (`Game.Director.cs:416`) prints a new hash per seed. The bench over 50 seeds with `-policy skilled` gives the same spread of wave reached.

### 2.2 Stage 2: dress the city without touching the grid (M, P) - confirmed where it says so
Sources: PC F3, F4, F5, F6.1, F9; PF 9.
Everything here draws from the dressing stream (rule 5), never writes `grid.solid` or `grid.ground`, and places nothing on an open cell that a body could walk through as if it were not there.
1. *Car colours* (S). Give each `Sedan` and `Van` a body colour from a 6-colour palette through a `MaterialPropertyBlock` `_BaseColor` on the body sub-material, drawn from pass 6 for every car (`CityBuilder.PlaceCars`, `:341-398`). Turn 1 car in 12 over (`Euler(0, yaw, 180)`, lifted by its height); its cells are already `Wall`.
2. *More wall styles* (S). Add 4 to 6 rows to `Styles[]` (`:177-185`) from the unused surfaces (correction 8). Keep the existing `rnd.Next(Styles.Length)` draw at `:296` exactly where it is, so the stream does not move; the larger table only changes what it maps to. Check that `FacadeBuilder` draws nothing more from `rnd` for the new styles.
3. *Roofs* (M). Roof clutter from pass 7 on roofs only: `portable_generator`, `propane_tank`, `valve_stand` (unused), `breaker_box`, `utility_box_01`, water tanks from `MeshBuilder`, and Zona `radar_dish.glb` on the tallest roof. Add stepped tops (a second shell set in 2 m) on buildings over 20 m. Do not change any building's height here, because heights set where garrisons stand (`RoofPoint`, `Unit.cs:588-593`), and a unit's position is hashed.
4. *The edge* (M). A backdrop ring outside the map, with no grid cells: far-LOD facades (`FacadeBuilder.Build(spec, true)`) merged into one mesh per material, shadows off, 10 to 40 m tall, out to 120 m. Tint the apron towards the fog colour.
5. *The base park* (M). Keep the footprint. Pick one of park, sports ground, car park or market square from pass 3. Put everything on the rim only, into `info.loose`, so it clears when the player builds over it. Use gravel paths as a ground texture, Zona `painted_wooden_bench.glb`, `trader_stall.glb`, `crate_big.glb`, and `fence_grey` (unused). Add a kerb strip in the ground mesh.
6. *Ground decals* (S). Zona `public/assets/tex/marks.webp` for oil stains and cracks, merged into one mesh.
- **Check.** Seeds 1, 12345 and 777 from distance 240 and in street view: cars in several colours with the odd one on its roof, more kinds of wall, clutter on roofs, a skyline beyond the edge instead of a green field, and a different park dressing per seed. The hash check matches on two seeds. Frame rate on the LOW tier is unchanged.

### 2.3 Stage 3: a seeded road plan and uneven blocks (M, F) - plan
Source: PC F1, plan A1 and A3; PF 15.
- **Fix.**
  1. *Road plan.* Replace `MakeBlocks`, `RoadLocal` and `IsRoad` with a `RoadPlan` drawn from pass 1: 6 to 8 lines per axis, each jittered by ±4 cells, width 4 (lane), 6 (street) or 8 to 10 (one avenue per axis). The lines that bound the base reserve stay where they are.
  2. *Superblocks.* Close 3 to 5 segments between junctions (never within 60 m of the base reserve): a pedestrian plaza (`Walk`, open), or two blocks merged into one large building with a courtyard. Open 1 to 3 two-cell alleys through blocks.
  3. *Uneven splits.* `Split` cuts at a random 35 to 65%, with 3 pieces for blocks of 30 cells or more. Each building may set back 0 to 2 cells from one frontage, leaving `Lot` or `Walk` cells.
  4. *Readers.* Rewrite `PlaceCars`, the roadblocks in `PlaceProps`, the markings, `PlaceLamps` and the spawn lists (`:133-144`) to read the plan.
  5. Run the stage 1 validation.
- **Check.**
  - Three seeds side by side on the minimap: different street patterns, a wide avenue and narrow lanes, the base in the same place.
  - Wave 1 on three seeds: the north push takes different routes.
  - Bench seeds 1 to 50, `-policy skilled`: wave reached within the spread of today's lattice. Look at a wave-10 crowd in a 4-cell lane.

### 2.4 Stage 4: places with names (M to L, F for lots and scenes, P for the rest) - plan
Sources: PC F4, F6.2, F8, plan A4 to A7.
1. *Landmark lots* (F). A quota per city, one or two per side by distance band, on whole blocks or quarters, each with its own `solid` and `ground` stamp. Empty quarters (`g1-emptylot.jpg`) become these.
   - Gas station (Zona `fuel_station.glb`, CC-BY).
   - Car park.
   - Construction site (scaffold boxes, Zona `sheet_metal.glb`, `planks.glb`).
   - Market (Zona `trader_stall.glb`).
   - A ruined block (open, buildable, the `ClearedLot` look).
   - Crash site (`heli_wreck`, unused, CC-BY J1G4R; credit it).
   - Container yard (Zona `container_shell.glb`, CC-BY Salah3D).
   - A church square with a tower built in code.
2. *Scenes* (F). Instead of uniform scatter, 6 to 10 per city from pass 5, marking their cells `Wall` as cars do:
   - pile-up: 3 to 5 cars at angles, `zil_wreck`, Zona `pirozhok_wreck.glb`;
   - police roadblock: `police_car` x2, `concrete_road_barrier` x4, sandbags;
   - abandoned army checkpoint: `uaz_469`, `tent_military`, `weapons_case`;
   - bus barricade.
   Cut lamps to 35% of corners.
3. *Districts* (P apart from heights). 5 seeded Voronoi sites plus a fixed base district: old town, commercial, towers, industrial, residential. Each sets wall styles, roofs, props, lamps, trees and ground textures. Heights by district replace the single ramp (`:127`); that changes roof positions, so it is F.
   - Pitched roofs from Zona `clay_roof_tiles_02` and `grey_roof_tiles_02` (CC0; convert with `Tools/env/textures.py`).
   - Industrial fronts from Zona `factory_kit.glb`.
4. *Minimap* (P, S). Tint buildings by district within ±10% of today's grey, and mark landmarks (`Minimap.cs:36-41`). The district number goes in a new `byte[] district` on `MapGrid`, written by the generator and read only by drawing.
- **Check.** Distance 240 on three seeds: a skyline with towers, pitched roofs and sheds. The minimap shows districts and two or three named places per side. The bench spread holds.

### 2.5 Stage 5: one cut across an approach, with 2 or 3 crossings (M to L, F) - plan
Source: PC F2, plan B2 and B3.
- **Fix.**
  - Pick one form per seed from the first draw of a features pass: canal north, rail east, rail west, or none.
  - *Canal.* An east-west band 5 cells wide at y 80 to 84 (100 to 110 m north of the post), bridged on 3 road lines. Add a new `solid` value `Water = 3`: every movement test is `!= Open`, so it blocks walking, and `LineOfSight` tests `== Wall`, so snipers fire across it. Add a new `ground` value for the minimap. Draw the water plane at y -1.6 inside embankment walls; the walkable world stays flat.
  - *Rail.* A north-south band on a flank with level crossings. Zona `gondola_wagon.glb` and `diesel_shunter.glb` stand as `Wall` cover, `buffer_stop.glb` at the ends, `fence_grey` along the cut.
  - *Stuck bodies.* `NearestOpen` could put an unstuck body on the far bank. Restrict it to the same side with a component id per cell (the flood fill from stage 1).
  - *Sealing.* The existing "must still reach" rule (`Reaches`) must stop the player sealing the last bridge.
  - *Optional.* One 45-degree avenue as a stair-stepped `Road` band from a corner to within 50 m of the base reserve.
- **Check.**
  - Wave 1 with a canal seed: the north push funnels onto the bridges.
  - A wave-10 crowd at a 12 m bridge: no pile-up that never clears.
  - Bench: the four forms give the same spread of wave reached, or ranked fixes one form per season.

### 2.6 Stage 6: a cordon at the edge (M, F) - plan
Source: PC F5.
- **Fix.** On the outermost 2 cells, outside the gate band, place `Wall` cells drawn as:
  - container walls (Zona `container_shell.glb`);
  - `concrete_road_barrier` lines;
  - `fence_grey`;
  - a broken checkpoint at each road mouth (`police_car`, `tent_military`, sandbags).
  Leave the road mouths open.
- **Check.** Street view down a northbound street: it ends in a broken checkpoint with the backdrop beyond, not a field. Waves still enter through the mouths.

### 2.7 "The south opens" never happens (S for the text, S plus bench for real gates) - confirmed
Source: PC F7.
- **Seen now.** The wave-6 note says "Next wave: the south opens." (`Game.Director.cs:197`), and nothing comes from the south.
- **Code.**
  - `SideOf` calls a point SOUTH when `to.z < -0.9 |to.x|` (`Game.Director.cs:126`). Gates must be 125 to 165 m from the post (`:149`).
  - The post is at cell y 30, which is 61 m from the south edge. A SOUTH point is therefore at most about 91 m away, so SOUTH never gets a gate, and Encircle uses only three sides.
  - `Docs/GAME_DESIGN.md` says the south has no gates; `Docs/BALANCE_HARD.md` and the in-game note say it opens.
- **Fix.** The owner chooses:
  - (a) *P.* Drop the SOUTH lines at `:195-197` and `southFrom` (`:96`).
  - (b) *F.* Count road cells with `to.z < -10 m` and `|to.x| >= 110 m` as SOUTH-EAST and SOUTH-WEST (the east-west road along y 12 to 17 reaches both edges), and bench it.
- **Check.** (a) Reach wave 6: the note does not mention the south. (b) Wave 6 sends a push round a lower corner of the base; the bench spread holds.

---

## P3 - Feel and moments

### 3.1 Bodies sink after 18 s, so the field forgets the fight (impact 4, M, P) - confirmed
Source: PF 4.
- **Seen now.** Corpse heaps are gone about 21.5 s after the kill, and the field is clean again by the draft. Blood decals hardly show on grass. Seen by auditor (`r1_d_0.jpg` against `r1_d_6.jpg`).
- **Code.** `CorpseKeep = 18f`, `CorpseSink = 3.5f`, `MaxCorpses = 6000`, `MaxBlood = 1800` (`ZombieHorde.cs:14-16`). The sink is at `:1267`. Corpses are drawn only; no simulation code reads them (grep: `cX` is used only in `Kill` and the draw).
- **Fix.**
  1. Keep corpses until the wave ends plus 10 s, capped by `MaxCorpses`, sinking the oldest first when the cap is reached. Keep 18 s on the LOW tier.
  2. Later: bake each sinking corpse and blood decal into a persistent ground-stain render texture over the play area, so the streets darken where the fights were.
  3. Tint blood on `Park` ground darker and more saturated.
- **Check.** Wave 4 at distance 75: the heaps stay until the draft, then sink. The draw cost at 6,000 corpses stays within budget (`msDraw`). The hash check matches.

### 3.2 Blast kills fall where they stood (impact 3, S to M, P) - confirmed (pose-variety part refuted)
Source: PF 8; correction 2.
- **Seen now.** Bodies killed by a blast fall on the spot, only turned away from it. Seen by auditor (`r1_b4_0.jpg`, `lab_g4.jpg`).
- **Code.** `ZombieHorde.Kill` (`:446-485`) sets the corpse's `cX`, `cZ` at the death spot. For `CauseBlast` it changes only the facing (`:455-459`).
- **Fix.** Give each corpse a draw-only launch offset: for `CauseBlast`, 1 to 4 m along (x - fromX, z - fromZ), on a 0.45 s arc 1.5 m high, applied in the corpse draw (`:1258-1281`) from `cBirth`. Mirror half the corpses in x. Randomise the start frame by up to 0.15 s with `UnityEngine.Random`.
- **Check.** Call an airstrike on a crowd (distance 60): bodies are thrown outwards and land in varied shapes. The hash check matches.

### 3.3 The post falls and the end panel covers a frozen field on the same frame (impact 4, S to M, P) - confirmed
Source: PF 5.
- **Seen now.** At 0% the CORDON LOST panel appears instantly over a still picture. There is no collapse and no last look. Seen by auditor (`r1_f_4.jpg`, `r2_end_now.jpg`).
- **Code.** `Game.End` (`Game.cs:511-526`) sets `state = Ended` and calls `hud.ShowEnd` at once. Ticks stop with the state (`:1996`).
- **Fix.**
  - Keep `state = Ended`, `Bank()` and the run log exactly as they are. Delay only `hud.ShowEnd` by 2.5 s of unscaled time.
  - In that time, `rig.Focus` on the post and keep drawing the horde with a slow drift (draw-side, since ticks have stopped).
  - The post's model sinks 1.5 m and tilts 6 degrees, with `fx.Explosion` and `fx.Dust`.
  - Play `sfx.collapse`, then `siren.wav` (unused today). Fade the panel in. A tap or key skips.
- **Check.** `Probe.Lose()`, or lose wave 3. The camera goes to the post, it collapses, the siren sounds, and the panel fades in after about 2.5 s. A click skips. The ledger and best wave are recorded as before.

### 3.4 An airstrike nobody sees coming (impact 3, S, P) - confirmed
Source: PF 10.
- **Seen now.** The jet sound plays flat through the interface pool, then bombs simply appear. Seen by auditor (`r2_as_01..04.jpg`).
- **Code.** `CallAirstrike` plays `sfx.Ui(sfx.jet)` (`Game.cs:1314`). The bomb run waits 1.9 s and drops bombs 0.08 s apart (`TickStrikes`, `:1325-1345`). `bombRuns` holds the axis and the timing, readable by drawing.
- **Fix.** A draw pass over `bombRuns`:
  - a fast, dark, elongated shadow decal sweeping along the axis about 0.3 s before the first bomb;
  - two contrail streaks high above;
  - a falling streak (a long `Fx.Tracer` from 40 m up) 0.25 s ahead of each bomb.
  Move the jet sound to the world pool with pan following the shadow (needs the pan from 1.8).
- **Check.** Comms Tower, call a strike at distance 75: a shadow and contrails cross, streaks fall, then the fire. The hash check matches.

### 3.5 Wave start has text but no dread (impact 3, S, P) - confirmed
Source: PF 11.
- **Seen now.** A red banner, toasts and a horn (`Game.Director.cs` `BeginWave` at `:213`, `Hud.Banner` at `Hud.cs:804`).
- **Fix.**
  - A red edge vignette that breathes on the side of each push for 3 s.
  - `siren.wav` (unused) under the horn on twist waves.
  - A panned swell of `z_groan` and `z_growl` from that side, and one distant scream from the gate.
  - No camera grab.
- **Check.** Call wave 2: the right edge of the screen pulses where the push comes from, and the groans come from that side.

### 3.6 Medic and soldier kinds cannot be told apart (impact 4, M; S without the chest track, P) - confirmed
Source: PM 5.
- **Seen now.** Every soldier is the same body tinted bright tan. Only the flamer's tanks stand out. The medic is found only by a slightly whiter tint. Seen by auditor (`p30_flamer_idle.jpg`, `p20_squad_street_a.jpg`).
- **Code.** `SoldierActor.Build` always uses `lib.bodies[0]` (`SoldierActor.cs:39`). Tints are set per type in `UnitSpec.cs:21-30` (rifle 1.45, 1.36, 1.2; medic 1.5, 1.5, 1.55).
- **Fix.**
  1. Bring the tints down to about 0.8 of today's and a little less saturated.
  2. Per man, ±6% value and 0.96 to 1.04 scale, from `UnityEngine.Random` at `Create`.
  3. *Medic.* A white `MeshBuilder` box 0.22 x 0.22 x 0.02 on the back with a red unlit cross, using the same unlit material trick as the crate's cross (`Game.cs:2179`).
  4. *Machine gunner.* A `weapons_case` pack at 0.3 on the back.
  5. *Grenadier.* 3 `w_frag` on the chest.
  6. Attach props to the actor root with a height per stance: about 1.25 m standing, 0.85 m kneeling, 0.3 m prone. Or extend `Tools/crowd/bake.py` to bake a chest track as it bakes `soldier.hands`.
- **Check.** One of each kind in a row, distance 30 and street view: the medic's cross is visible from above, the kinds differ, and no two men are identical.

### 3.7 Street view: your own tent blocks it, and flags are flat cards (impact 3, M, P) - confirmed
Sources: PF 14, PM 16.
- **Seen now.** From the post in street view, the Barracks roof and a flat olive flag fill a third of the screen. Flags (Barracks, secured buildings, supply crates) are flat unlit boxes that never move. Seen by auditor (`p14_nest_street.jpg`).
- **Code.** `CameraRig.ToggleStreet` (`CameraRig.cs:99-114`). `Game.Flag` (`Game.cs:1599-1610`): a 1.7 x 1.0 x 0.06 box with an unlit colour. The Barracks flag is part of its mesh (`SiteModels.cs:395-396`).
- **Fix.**
  1. In street view, each frame cast from the camera to the rig target and fade to 25% (or hide) any structure renderer hit within 25 m.
  2. One shared flag mesh: a 9 x 4 vertex grid, 1.7 x 1.0 m, offset in z each frame by `sin(t*4 - x*2.2) * 0.12 * x/1.7`, with a lit double-sided accent material. Use it for `Game.Flag`, the Barracks and the Command Post pole (item 1.4).
- **Check.** Tab at the post: the tent fades out of the way. Flags ripple.

### 3.8 Helicopter rotor reads as stopped black bars (impact 3, S, P) - confirmed in part
Source: PM 13; correction 3.
- **Seen now.** Crisp black blade bars over a dark disc, as if parked (`p32_heli_crop.jpg`, opened). At 1,130 degrees/s with 5 blades, the bars land in nearly the same place every frame.
- **Code.** `HeliBody.Rotor` (`HeliBody.cs:57-109`): a smeared-disc texture, plus box blades at alpha 0.3 that cast shadows (`:103`), plus a hub. It spins in `Draw` (`:176-182`). `heli_rotor`, `heli_tail` and `heli_wreck` prefabs are unused.
- **Fix.** Above 60% rotor speed, hide the "Blades" renderer and turn off its shadow. Show the disc only, lighter, at about 0.22 alpha. Below that speed (spin-up and the crash), show `heli_rotor.prefab` instead of the boxes. Spin `heli_tail.prefab`. Leave `heli_wreck.prefab` where one comes down.
- **Check.** Helipad, a helicopter in flight at distance 40: a translucent blur, no black bars. Shot down: a visible slowing rotor and then a wreck.

### 3.9 Garrison: men blink out at the door; a bare roof (impact 3, M, P) - corrected
Source: PM 14; correction 5.
- **Seen now.** Men walk to the door and vanish (`Show(false)`, `Unit.cs:652`). They reappear at the roof centre (`:464`) and kneel at their seats on a bare gravel roof (`p36_roof.jpg`).
- **Fix.**
  - Fade the actor out over 0.2 s at the door. Play Zona `door_open.wav`.
  - When a building is held, dress its roof from the dressing stream: a `Prefabs/Sandbags` at 0.6 in front of each seat (seats from `PlanRoof`), plus `wooden_military_crate` and `old_military_crate`.
  - Idle and breathing as in 1.5.
- **Check.** Garrison a building: the men fade at the door, then crouch behind bags on the roof's edge.

### 3.10 Trained men pop into being at the door; the supply drop is a box (impact 2, S+S, P) - confirmed
Sources: PM 18, PM 19.
- **Code.** `TrainOut` spawns at `DoorPoint` (`Game.Base.cs:568-586`). `TickDrops` builds a `MeshBuilder` crate with a cross and a flag (`Game.cs:2172-2187`); `parachute.prefab` is unused.
- **Fix.**
  - *Men.* Start the actor's local offset 1.5 m inside the building at alpha 0, fade in over 0.25 s, and walk it out over 0.6 s with `walk_aim`. The unit's position is unchanged. Play `door_open.wav`.
  - *Drop.* Use `wooden_military_crate` coming down for 3 to 4 s under `parachute.prefab`, swaying ±8 degrees. The canopy collapses on landing and stays until the crate is taken. The landing point and timing stay as they are (`Rng.Field`).
- **Check.** Train a squad at distance 30: men walk out of the door. Wait for a drop: a crate floats down under a chute.

### 3.11 A multikill and streak callout, once the ranked score exists (impact 4, S to M, P) - depends on RANKED.md 5.1
Source: PF 6.
- **Seen now.** About 75 kills from one airstrike show only as the kill counter ticking up.
- **Code.** The score in `Docs/RANKED.md` 5.1 (multikills, clean and sealed waves, a x1 to x5 multiplier) is written down but not built: no score counters exist in `Assets/Scripts` (grep `multikill`, `score`).
- **Fix.** Once 5.1 is built, in the simulation, the drawing reads its counters:
  - one floating word at the centroid of the event ("MULTIKILL x23", "CLEAN WAVE", "SEALED");
  - a multiplier chip beside KILLS that pulses when it rises, with a `buy` chime pitched by the multiplier;
  - score lines that count up on the end screen.
  - No per-hit numbers.
- **Check.** An airstrike into a crowd shows one callout; the multiplier chip pulses.

### 3.12 No music (impact 3, M, P) - confirmed
Source: PF 12.
- **Heard now.** No music file exists in either repo. The ambient loop fades to 0.5 (`Sfx.Update`).
- **Fix.** Synthesise a bed as `Sfx` already does (`Swell`, `Rumble`, `Props`), on its own Sound setting:
  - a low drone;
  - a 100 bpm pulse faded in by the count of awake infected within 40 m of the post;
  - a hit on wave start and on each multikill.
  Duck it under the announcer.
- **Check.** By ear: quiet in PREPARE, building as the horde nears the post.

---

## P4 - The rest

| # | Item | Impact, size, tag | Status | Fix, files, check |
|---|---|---|---|---|
| 4.1 | Bloater reads as a lime-painted brute (PM 11) | 3, S, P | confirmed: bloater uses the brute body at 1.12 to 1.2 (`ZombieHorde.cs:392-398`) and tint x(0.75, 1.25, 0.5) (`:1188`) | Draw with non-uniform scale (1.35, 0.95, 1.35) and a breathing pulse ±4% in x and z (the draw's `Add` takes one size today; give it a vector). Change the tint to a sick olive, about (0.75, 0.82, 0.5). `fx.Filth` drip every 1.5 s. Brutes drawn (1, 1.12, 1). Check: Bloaters twist wave, distance 40. |
| 4.2 | Crowd cadence (PM 11) | 1, S, P | refuted as a fault (correction 1) | Optional: widen `cadence` at `:348` to 0.9 to 1.1. It is drawn from `UnityEngine.Random`, is not hashed, and feeds only the animation rate (`:1117`). |
| 4.3 | Medic heals with no animation; soldiers do not react to hits (PM 21) | 2, S, P | confirmed: `TickCare` calls only `fx.HealSpark` (`Unit.cs:376-402`); `Damage` sets only `barShow` (`:404-409`) | Draw-only `healT` and `hurtT` fields, not hashed. Medic not firing: face the patient with the actor (not the unit) and play `kneel_reload` at 0.8x. On damage over 10: tilt the actor back 8 degrees over 0.15 s and `Kick()`. Check: wave 3 at distance 25. |
| 4.4 | Survivors are roof smoke and walk out as riflemen (PM 20) | 2, M, P for the roof, F for the walk home | confirmed: `TickRescue` smoke and glow (`Game.Director.cs:535-536`), `SpawnUnit(Rifle, door)` (`:547`) | P: 2 or 3 civilian crowd bodies (`office`, `woman`; `ArtSource/crowd`) on the roof playing `scream` at 0.5x as waving, drawn with the normal tint. F (owner's call): rescued people run home as civilians and become riflemen at the base. That changes the fight. |
| 4.5 | Phone camera frames the post under the drawer (PF 13) | 3, S, P | seen by auditor (`ph_w1_b1.jpg`); code not checked | When `Ui.Compact`, offset `rig.Focus` at run start by the drawer's height in world units; lift the training plate above the tent. Check: 812 x 375, the squad sits in the free band. |
| 4.6 | Tips pop up at the height of an assault (PF 17) | 2, S, P | confirmed: `Hud.Tip` shows at once if nothing waits (`Hud.Next.cs:62-70`) | Queue tips while more than about 60 infected are awake within 40 m of the post, or the post is losing health; show at the next lull or in the draft. RANKED 1.6 is a different fault (expiry). |
| 4.7 | Cards that change what is seen (PF 16) | 4, M each, F | design; owner's call | Candidates: Napalm Barrels, Tracer Belts, Shrapnel Bags, Second Sortie, Rooftop Mortars, Last Light (`Upgrades.cs:56-97`). Every new card changes drafts and the fight: bench, ranked rules. |
| 4.8 | Street view camera can end inside a wall; rows of brown posts along some kerbs in street view (PC, other) | 2, S to M, P | seen by city auditor (`edge_ne_street.jpg`, `street_q3_poles.jpg`); cause not found; posts vanish with `Probe.Set city=0`, so they belong to building objects | Look in the Editor at a building near `street_q3`. For the camera, clamp street-view distance by a ray from the target. |
| 4.9 | Unused aircraft bodies (PM) | 1, S, P | confirmed unused: `apache`, `md500` | A medevac or a second helicopter type later. No action needed now. |

---

## What could not be judged

1. **Sound by ear.** All three auditors ran headless. Nobody heard the guns, the mix, the alert sounds, the 20% death scream, or whether Zona's sounds fit. Items 1.8, 3.5, 3.12 and every sound line above need a listening pass on speakers and on a phone.
2. **Real phones.** The only touch view was headless Chrome at 812 x 375. Not seen: the frame cost of crews (two or three `SoldierActor`s per gun), kept corpses, instanced clutter and the backdrop ring on a mid-range Android or iPhone, or heat over a long run. Every M item should be measured on the LOW tier.
3. **Frame budget at scale.** PF measured 47 fps in wave 4 at 1080p on a desktop. Nobody measured 1.6 (the draw-side push-apart), 3.1 (6,000 corpses) or 2.2 (the backdrop ring) against it.
4. **The AC-130.** It was never seen live (`Probe.Spectre` returned False); it is judged from code only.
5. **Waves past 4 for the models.** Brutes at walls, tides, screamers and the climbing fix at a dense wall were not watched closely.
6. **City balance.** Route lengths, bridge crowding and the bots on new layouts are plans; nothing was benched.
7. **The owner's words.** Taken from the auditors' notes; the original message was not available.

## Assets inventoried

### Already in this repo and unused
- **Env models** (`Assets/Resources/Env/Models/`): `heli_rotor.prefab`, `heli_tail.prefab`, `heli_wreck.prefab` (CC-BY J1G4R), `parachute.prefab`, `fence_grey.prefab`, `valve_stand.prefab`, `apache.prefab`, `md500.prefab`. None is named in any script (grep).
- **Sounds** (`Assets/Resources/Audio/`): `siren.wav`, `bullet_crack.wav`, `c4_beep.wav`, `shot_aks.wav`, `shot_aks_2.wav`, `thud_2.wav`. None is loaded by `Sfx.Init` (`Sfx.cs:223-243`).
- **Soldier clips** (`Assets/Resources/Crowd/Soldiers.asset`, source `ArtSource/soldiers/bake.json`): `walk_aim` and `vault` are never played; `idle` is played only at build.
- **Source animations not baked** (`ArtSource/meshy/z2/anim/`, files present; clip names from PM, not opened): `s_set.glb` (`Side_Shot`, `Walk_Backward_with_Gun`), `s_set2.glb` (`Gun_Hold_Left_Turn`), `z_first.glb` (`Injured_Walk`), `z_gaits.glb` (`RunFast`), `z_actions.glb` (`run_fast_2`).
- **Wall surfaces** (`Assets/Env/Mat/`): `anti_slip_concrete`, `bitumen`, `leafy_grass`, `painted_concrete_02`, `painted_plaster_wall`, `peeling_painted_wall`, `red_brick_plaster_patch_02`, `rough_plaster_brick_02`, `metal_plate_02`.

### Already in this repo and used, reusable for the items above
- `Assets/Resources/Prefabs/`: `Sandbags`, `Rifle`, `Truck`, `Sedan`, `Van`, `Tent`, `Tree`.
- `Assets/Resources/Env/Models/`: `weapons_case`, `propane_tank`, `wooden_military_crate`, `old_military_crate`, `junk_heap`, `old_tyre`, `cardboard_box_01`, `street_lamp_01`, `concrete_road_barrier`, `zil_wreck`, `uaz_469`, `police_car`, `covered_car`, `tent_military`, `portable_generator`, `breaker_box`, `utility_box_01`, `w_frag`, `barrel_03`.
- Infected bodies for civilians: `ArtSource/crowd/office*`, `woman*` (baked into the crowd library).
- `Assets/Resources/Audio/break_stone.wav` (loaded as `stone`), `thud.wav` (loaded as `place`).

### In Zona (read only; copy, then credit in `LastCordon/CREDITS.md` from `Zona/CREDITS.md`)
- **Import route.** `Tools/env/normalize.mjs`, then `Tools/env/models.py` with `ArtSource/env/models_cfg.json`, then `Assets/Editor/EnvImport.cs`. `glbDir` in `models_cfg.json` points at an old temp folder (`C:/Users/perci/AppData/Local/Temp/claude/72b3.../scratchpad/env/glb`) and must be repointed at a copy of `Zona/public/assets/models/` (or `Zona/public/assets/lean/256-128/models/`). Textures go through `Tools/env/textures.py`.
- **Models** (`C:\Users\perci\source\repos\Zona\public\assets\models\`):
  - Guns and crews: `ammo_box.glb` and `ammo_box_50.glb`/`_556`/`_762` (CC0, Poly Haven), `medical_box.glb` (CC0), `field_bag.glb`.
  - City: `fuel_station.glb` (CC-BY suvorovtim), `container_shell.glb` (CC-BY Salah3D), `radar_dish.glb`, `radar_dome.glb`, `tractor_wreck.glb`, `trader_stall.glb` (made with Higgsfield on the owner's account), `pirozhok_wreck.glb` (CC-BY), `scrap_pile.glb` (CC-BY Rurre), `sheet_metal.glb`, `planks.glb`, `steel_plate.glb`, `crate_big.glb` (CC0), `painted_wooden_bench.glb` (CC0), `fence_white.glb` (CC-BY TampaJoey).
  - Kits: `flats_kit.glb`, `factory_kit.glb`, `pier_kit.glb`, `fort_kit.glb` (CC0, Poly Haven).
  - Rail: `gondola_wagon.glb`, `diesel_shunter.glb`, `buffer_stop.glb`.
  - Avoid: `old_barrack.glb` (credit says it comes from DayZ); `shanty_mansion.glb` and `house_interior.glb` (wrong scale); every character and zombie model.
- **Sounds** (`C:\Users\perci\source\repos\Zona\public\assets\sounds\`):
  - Guns: `shot_m32.wav`, `shot_shotgun.wav`, `shot_shotgun_2.wav`, `shot_50.wav`, `casing.wav`, `shell_in.wav`, `ar_mag_in.wav`, `ar_mag_out.wav`, `ar_rack.wav`.
  - Hits: `bullet_crack_2..5.wav`, `z_hurt.wav`..`z_hurt_4.wav`, `hit_metal.wav`..`_6`, `hit_wood.wav`..`_5`.
  - Breaking: `crash_tin.wav`..`_3`, `break_wood.wav`..`_3`, `break_metal.wav`, `metal_creak.wav`.
  - Building: `nail.wav`..`_4`, `saw.wav`, `sledge.wav`..`_4`, `dig.wav`..`_5`, `take_heavy.wav`..`_5`, `door_open.wav`, `door_shut.wav`.
- **Effects** (`...\Zona\public\assets\fx\`): `muzzle_front.webp` (LastCordon has only a side muzzle), `smoke.webp`, `flames.webp`, `blast.webp`.
- **Textures** (`...\Zona\public\assets\tex\`, CC0): `clay_roof_tiles_02_*`, `grey_roof_tiles_02_*`, `medieval_blocks_06_*`, `garage_floor_*`, `damaged_concrete_floor_*`, `sparse_grass_*`, `marks.webp`, `posters.webp`.
- **Not in Zona.** No machine gun, tripod or sandbag model. The tripod in 1.1 is built in code.
