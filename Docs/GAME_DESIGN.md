# HORDE.EXE - Game Design: Ground Held

Status: the one design the game follows. Spine: "Ground Held" (the map is the economy). Grafted: threat budget and flat late health curve, push roles, seeded runs and ledger (from "The Reading Enemy"); munitions grade, intermission windows, Reckoning waves, locked cards that name their building, the end-screen sentence, bench grant flags (from "Strongpoints and Sorties"); ammunition types against infected classes, the forecast panel, spitters that hit roofs (owner decision pending, section 7), draft gates (from "Arsenal").

File names are under `Assets/Scripts`. Line numbers come from a code map made before commits `23619c4` and `e56a2f7`, and some are already stale (the building panel is at `Hud.cs:482-491`; `Unit.cs` has shifted). Treat every number as a hint: find the method by name and re-check at the start of each milestone.

Words used one way only in this document and in code names:

| Word | Means | Not |
|---|---|---|
| Fortification | Anything the player builds: sandbags, wire, barrier, barrel, MG nest, mortar, forward base (`Structure` in code) | "works" |
| Nest | The MG nest fortification only | a group of infected |
| Pack | A group of infected placed at a site: landmark pack, Lost pack, crate guards, window guards | "nest" |
| Outpost | An ordinary building bought as a holding (replaces "depot"; `Game.Secure` and `Building.secured` are deleted) | "secured building" |
| Controlled district | Landmark Held + 2 outposts | "secured district" |
| Foundry | The east tier-2 district | "Works" |
| Motor Pool | The vehicle landmark | "Fuel Depot" |

---

## 1. Pitch and pillars

You hold a command post in a city of six districts. Income, population, vehicles, air support and the ammunition that keeps up with the horde all come from buildings you are holding right now with men inside. The horde attacks what you hold. Staying home is safe, poor, and ends around wave 10.

Pillars:

1. **Money is out in the city.** Kills and the wave bonus pay about 30% of what a wave-20 army needs. The rest comes from manned holdings and street crates.
2. **Holding costs men.** 2 soldiers per outpost, 4 per landmark, from a population of 60 that territory raises to about 100 (3.11). Expansion and the home line use the same bodies.
3. **Capability is a place.** Six landmarks each switch on one thing. The Arsenal, downtown, gives the ammunition grade and ammunition types needed past wave 15. Lose the building and it goes dark until retaken.
4. **The enemy has intent and shows it.** Each push has a visible job (hunt troops, storm the post). Every fifth wave an Alpha goes for your best holding.
5. **Few rules, all on screen.** Three building states. Every disabled button says why. Every threat gets a pin, an icon and an announcer line before it lands.
6. **Measured before trusted.** One supply ledger, a run seed, autopilot policies and a bench matrix exist before any balance number is final.

---

## 2. Core loop and run arc

### 2.1 Minute by minute

**Break (45 s; 60 s before wave 1).**
- 0-5 s: wave report (paid per source, holdings lost), draft card.
- 5-45 s: read the forecast (sides, push jobs, infected mix). Read the window pin (one timed opportunity, its timer runs into the next wave). Decide: send 6-8 men to open an outpost or start a landmark capture; reinforce the holding the push will reach first; pull a 2-man outpost that cannot be held; pick the ammunition type if the Arsenal is held; recruit; fortify a door.

**Wave, first minute.** Each push starts 110-165 m beyond your outermost anchor on its side (3.9) and reaches your forward doors before the post. Storm pushes ignore troops and go for the post, so the home line cannot be empty. You watch door bars on the holdings strip, move a reserve, spend an airstrike on the crowd at a door.

**Wave, middle.** A crate lands (every 70-100 s) in a district where you hold little. It is worth 150 + 40 per wave, lives 90 s, wakes sleepers within 70 m, and needs a ground unit standing on it for 4 s. The window party is still out. A landmark capture runs as a 40-80 s hold while the building's alarm wakes the district.

**Wave end.** Stragglers frenzy at 8% remaining; the wave ends at 3%. Every holding manned for the whole wave pays its hold bonus. A holding whose door fell is Lost: no pay, and it must be cleared and retaken.

**Every fifth wave: Reckoning.** No random twist. An Alpha with brutes leads a push at your most valuable held landmark (or the post). The wave after is a lull (0.7x), meant for expansion.

### 2.2 Run arc

**Early, waves 1-4 (about 9 min).** 500 supply, 8 rifles, 1 truck. The first crate lands in a tier-1 district during wave 1 and is worth 190, close to half of that wave's kill pay; it teaches leaving. First decision: which tier-1 district. Clinic (infantry regenerate, half of nearby casualties come back) or Freight Yard (crates x1.25, +6 population). Both tier-1 landmarks are 120-134 m from the post, so the choice is about the capability, not the walk. By wave 4 a good player holds one tier-1 landmark and 2-3 outposts with about 10 men on roofs and earns about double a player who stayed home.

**Mid, waves 5-12.** Tier-2 districts: Radio Mast (gunship, AC-130, exact forecast), Motor Pool (trucks, helicopters, forward bases), Machine Shop (mortar, level-3 fortifications, crewless nests stop being free). Pushes come from three sides (north, east, west; the south edge has no gates) and lean toward the side where you hold most. Spitters hit roofs if the owner confirms it (section 7). First Reckoning at wave 5; clearing it grants one free gunship sortie so every player sees the air support (3.11). The player learns to fortify the door about to be hit and to give up a weak outpost before the wave, not during it.

**Late, waves 13-30+.** Downtown. The Arsenal sits 240-247 m out with a pack of 45 + 2 per wave inside. Holding it needs a 4-14 man garrison in the first building every northern push reaches. While held, its ammunition grade rises every second wave. Income is mostly territory and crates. The late game is a rotation: reinforce, fortify, lose one, retake it, never leave the Arsenal dark for more than a wave.

A run to wave 30 takes about 100-160 minutes. The run is checkpointed at every break so a closed tab does not lose it (3.19).

### 2.3 What a strong player does that a weak one does not

| Weak (dies wave 9-12) | Strong (wave 30+) |
|---|---|
| Buys more squads and nests at the post | Treats the post as a depot and the city as the position |
| Ignores crates past wave 3 | Fetches 70%+ of crates; they are a fifth of income |
| Holds whatever is next door | Controls one district fully (landmark + 2 outposts) before starting the next |
| Never goes downtown; fires grade-0 ball at wave 15 health (x1.5 of wave 10), with card damage capped at x1.5 | Takes the Arsenal by wave 10-12, holds it, is at grade 6 (x3.5) by wave 22, and switches ammunition type to the forecast |
| Leaves 10 snipers on one roof | Mixes roofs (close-range men over the door), sets roof facing, pulls garrisons before a Reckoning hits them |
| Reacts to alarms | Moves garrisons in the break from the forecast and push weights |
| Loses a landmark and leaves it | Retakes it within one wave |

---

## 3. Systems

### 3.1 Ledger, seed, static prices (tools first)

Ledger
- All supply changes go through `Game.Earn(amount, Source)` and `Game.Spend(amount, Sink)`. No other code writes `supply`.
- Sources: Start (500 plus the Stockpile perk), Kills (wave-spawned infected), Strays (everything else killed, 3.7), WaveBonus, Outposts, Landmarks, HoldBonus, Crates, Loot, Windows, Survivors, EarlyCall, Alpha (Reckoning bounty), Cards (the Requisition fallback card), Refund, Debug (any debug or cheat grant; a ranked run with a non-zero Debug row is rejected).
- Sinks: Units, Fortifications, Calls, Repairs, Holdings, Rerolls, Demolish, Ammo (mid-wave type change and grade rush).
- `up.income` and the Salvage Crews card are removed (3.18), so there is no untracked per-second income.
- The run log writes one row per wave: income by source, spend by sink, supply banked at wave end, holdings, holdings lost, men in garrisons, live peak, clear time, rifle hits-to-kill.

Seed
- One 32-bit run seed. Four `System.Random` streams: City (layout, landmark placement, loot), Director (sides, twists, pack order), Draft (offers, rerolls), Field (crates, windows). Effects and combat rolls stay on `UnityEngine.Random`. The seed gives equal conditions, not a bit-exact replay.
- The city is built in `Game.Awake` today from the fixed seed 20261128 (`Game.cs:99`), before the title screen. New rule: `static int Game.nextSeed`. `Awake` uses `nextSeed` if set, else a fresh random seed, and builds the city from the City stream. Casual play therefore gets a new city on every page load and every "Again" (`Game.Again` already reloads the scene) with no extra reload. Choosing Ranked on the title, or passing `-seed`, sets `nextSeed` and reloads the scene once through the `Game.Again` path, then starts.
- Moving these rolls off `UnityEngine.Random` changes every other roll, so the new build cannot be compared with the old one run for run. That is accepted.

Prices
- Prices at `Game.cs:41` become static fields so `Bench -tune` can sweep them.

Touches: `Game.cs` Awake (97-99), Again, Spend (385-396), new Earn, OnZombieKilled (833), TickEconomy (1177), TickDrops (1506), early call (1590), runLog (906, 919), StartRun (339); `Game.Build.cs` direct debits in PlaceRun (75), Repair (301), Upgrade (318), Restore (358, 366); `Game.Director.cs` EndWave (154), PickTwist (56), PlanWave (77), SeedCity (268), StartRescue (352); `CityBuilder.cs` random calls; `Upgrades.cs` Draw (81-99); `Meta.cs` Stockpile grant; new `Rng.cs`, `Ledger.cs`; `Bench.cs` args `-seed`, `-plandump`.

### 3.2 Districts, landmarks, capacity

Geometry (from `CityBuilder.MakeBlocks`): the map is +-210 m. Blocks 1-6 on each axis are full blocks (24 cells, 48 m) centred at -150, -90, -30, 30, 90, 150 m. Blocks 0 and 7 are 12 cells deep and cannot hold a landmark. The post is at about (-29, -149), in the park block bx 3, by 1, so the city is not symmetric about it. The districts below are drawn around the post, not around the map centre.

| District | Tier | Blocks | Landmark candidate blocks (distance from post) | Side |
|---|---|---|---|---|
| Cordon (home, no yield) | - | bx 2-4, by 0-2 | none | - |
| Rowhouses | 1 | bx 0-1, by 0-2 | bx 1 by 1 (120 m), bx 1 by 2 (134 m) | West |
| Freight | 1 | bx 5-7, by 0-2 | bx 5 by 1 (120 m), bx 5 by 2 (134 m) | East |
| Market | 2 | bx 0-1, by 3-7 | bx 1 by 3 (170 m), bx 1 by 4 (216 m) | West |
| Midtown | 2 | bx 2-4, by 3-4 | bx 2 by 4 (190 m), bx 4 by 4 (190 m) | North |
| Foundry | 2 | bx 5-7, by 3-7 | bx 5 by 3 (170 m), bx 5 by 4 (216 m) | East |
| Downtown | 3 | bx 2-4, by 5-7 | bx 2 by 5 (247 m), bx 3 by 5 (240 m), bx 4 by 5 (247 m) | North |

Rules
- One landmark per district: a whole inner block, not split, 43.5 m footprint, fixed height per kind, roof colour, a sign, a thin lit beacon column. The candidate block is picked per run from the table (City stream).
- The two tier-1 slots are mirror images (120 or 134 m), so shuffling Clinic and Freight Yard between Rowhouses and Freight does not change difficulty. The three tier-2 kinds (Radio Mast, Motor Pool, Machine Shop) are shuffled between Market, Midtown and Foundry; all candidates are 170-216 m. The Arsenal is always Downtown.
- The Arsenal is at by 5, never by 6, so the nearest north gates are about 124 m from it (3.9 needs this).
- `Building` gains: `district`, `kind` (None, Clinic, FreightYard, RadioMast, MotorPool, MachineShop, Arsenal), `state` (Wild, Held, Lost), `capture` (0-1), `cap`, `lastHit`, `fortLevel`, `face`, `doorFixed`.
- Capacity replaces the flat 10, by footprint area (footprints are rectangles: 19.5x19.5, 19.5x43.5, 21.5x43.5, 43.5x43.5 and smaller edge sizes): under 500 m2: 6; 500 to under 1500 m2: 10; 1500 m2 and over: 14. Only men Inside or on the Roof count as "n / cap". Walkers reserve a slot and show as "n en route". Men refused get a toast "3 could not fit".
- Landmarks cannot be demolished or salvaged.

Fixed doors
- Today `DoorOf` moves `doorCell` to the open edge cell nearest whoever arrives while the garrison is empty (`Game.cs:590-616`). New rule: a landmark's door is chosen at city build (the edge cell nearest the post) and never moves. An ordinary building's door still follows the first arrival while it is Wild and empty; it becomes fixed (`doorFixed = true`) the moment the building is first garrisoned or becomes an outpost, and is released only when the building returns to Wild.
- The 3x3 attack area (3.6) is written into `grid.doorOf` when the door is fixed and cleared when it is released or, for a Wild building, moved. `DoorOf` clears the old 9 cells before marking new ones.
- Cars and barriers are kept off the 3x3 area and the two road cells in front of every landmark door at build time. Ordinary buildings get no such guarantee; if the first arrival's nearest edge cell is blocked, `DoorOf` takes the next open one (as now).

Numbers: 6 districts + Cordon, 6 landmarks, 15-25 ordinary buildings per district.

Touches: `CityBuilder.cs` Building (6-25), Build block loop (87-120), Split (249-261), AddBuilding (263-302), MaxGarrison (16), car/barrier placement (237, 348); `Unit.cs` Garrison; `Game.cs` DoorOf (590-616), OrderGarrison (651-669), Demolish (1209); `Hud.cs:482-491` uses `b.cap`; `Minimap.cs` Redraw (51-81) district tint (static texture built once) and landmark diamonds.

### 3.3 Outposts (replace depots)

Rules
- "Make depot" is removed. Any ordinary building outside the Cordon can become an outpost when it has been searched and has 2+ infantry sheltered inside: building panel, "Establish outpost".
- It pays only while 2+ men are inside. Below 2 it pays nothing; after 60 s unmanned a Held outpost reverts to Wild with no refund.
- If its door falls it is Lost (3.6). The unmanned timer does not run on a Lost outpost.
- Maximum 3 outposts per district. A Lost outpost still counts toward the 3 until it is retaken or abandoned ("Abandon", free, on its panel; it returns to Wild). Helicopters neither establish nor count.
- Controlled district: landmark Held + 2 Held outposts in that district. Effect: all yields there x1.5, +6 population, sleepers stop refilling there. Nothing else.

Numbers
- Cost 100 x tier.
- Trickle 0.4/s x tier x (1 + 0.05 x wave).
- Hold bonus at wave clear, if manned the whole wave: 40 x tier x (1 + 0.05 x wave).
- Example, wave 10, tier 2, 200 s cycle: 0.8 x 1.5 x 200 = 240 + 120 = 360 per wave for 2 population.

Touches: `Game.cs` Secure (1045-1060) is replaced by EstablishOutpost; TickEconomy (1177-1199) per-holding yield and unmanned timer; PopCap (22-24) cached, recomputed on holding change; UnitWithin (1024) gains `groundOnly`; `Game.Director.cs` EndWave pays hold bonuses; `Hud.cs` UpdateInfo Offer (482-491) with reasons ("Needs 2 men inside", "District already has 3 outposts", "Search it first"); `Hud.Marks.cs` tags (101-112) "OUTPOST +x/s". New partial `Game.Territory.cs` holds the holdings list, `Has(kind)`, yields, capture tick.

### 3.4 Landmark capture and capabilities

Capture rules
- A landmark starts with a pack inside. When a ground unit first comes within 30 m of its door the pack bursts out (spawned then, so it costs nothing against the live cap before).
- Capture needs 4+ infantry sheltered inside for the hold time. Progress pauses below 4 and decays at half speed when empty.
- While capturing, the building alarm calls `Game.Noise` (70 m) every 5 s.
- Held: capability on, yields like a large outpost. Below 4 men inside for 20 s: capability and yield suspend (it is not lost). Door falls: Lost.
- Units already bought stay when a capability suspends. New purchases, calls and multipliers stop.

Numbers
- Pack: 15 x tier + 2 x wave infected (at most 90) at current-wave health, half sprinters; tier 3 adds 3 brutes.
- Hold time 40 / 60 / 80 s by tier.
- Yield 1.0/s x tier x (1 + 0.05 x wave); hold bonus 100 x tier x (1 + 0.05 x wave).

Capabilities

| Landmark | Tier | While Held |
|---|---|---|
| Clinic | 1 | Infantry regenerate 2 hp/s after 3 s without firing. An infantry death within 60 m of the post, a forward base or a Held landmark has a 50% chance to return at the Clinic 40 s later (never rises). Medics heal 4 targets. |
| Freight Yard | 1 | Crates worth x1.25. +6 population. |
| Radio Mast | 2 | Unlocks Gunship (with the cockpit option) and AC-130. Air damage x (1 + 0.04 x (wave - 8)) from wave 9. Forecast shows exact numbers. Infested buildings are marked. |
| Motor Pool | 2 | Unlocks buying gun trucks and helicopters, and forward bases. Burn duration x2. |
| Machine Shop | 2 | Unlocks mortar and level-3 fortifications (+50% hp and damage). Repairs cost half. Nests, mortars and base guns follow the ammunition grade. |
| Arsenal | 3 | Ammunition grade and ammunition types (3.5). |

- Start roster: rifles, assault, breachers, gunner, snipers, grenadier, flamer, medic, sandbags, wire, barrier, barrel, nest levels 1-2, airstrike, and the one starting truck.
- Locked cards stay in the deck, greyed, with the landmark's name; clicking one jumps the camera to that landmark.

Draft gates
- `Offer.when` is `Func<Upgrades,bool>` today (`Upgrades.cs:15`) and cannot see the wave or holdings. It becomes `Func<Game,bool>`, and `Draw(n)` becomes `Draw(n, game)`.
- Cards that need a capability (the five AC-130 cards need the Radio Mast, Door Gunner needs the Motor Pool, and so on, 3.18) are not offered until it is Held.
- Rare cards need wave 4+. Elite cards and bargains need wave 8+ and one landmark Held.
- Two repeatable fallback cards so the pool never runs dry: Requisition (+150 + 25 x wave supply, ledger source Cards) and Fortify (every held door +1 fortify level for free).

Touches: `Game.Territory.cs`; `Game.Director.cs` SeedCity (268-283) skips loot rolls for landmarks, infested release (313-326) reused for the pack with full health, TickCity (327-343) capture beside search; `Game.cs` Buy / CostOf (562-585, 398), CallGunship / CallSpectre (542, 478), CanFob (1064), TickBases gun (1166), nest damage (1486-1492), Fallen (Director 421-442) for the Clinic; `Game.Build.cs` StructSpec (15-25) level 3 and mortar gate, Repair (277-283); `Unit.cs` regen, medic loop; `Hud.cs` AddCard (220-299) locked state; `Upgrades.cs` Offer.when (15, 85), Draw; `Sfx.cs` Say keys `captured`, `holdinglost`, `suspended`.

### 3.5 Ammunition grade and types (the Arsenal)

Grade rules
- Grade is 0 until the Arsenal is first captured, then 1.
- At each wave clear where the Arsenal was Held (4+ inside) for the whole wave, a counter rises; every second such wave the grade goes up by 1, to a maximum of 6.
- Grade rush (money sink, 3.11): once per break, while the Arsenal is Held, pay 400 x the next grade to raise the grade one step now.
- While the Arsenal is suspended or Lost the effective grade is half, rounded down, and the type reverts to Ball. Retaking restores it.
- `static float[] gradeMul = {1.0, 1.3, 1.6, 2.0, 2.4, 2.9, 3.5}` multiplies the damage of all unit weapons (small arms, grenades, flame, truck and helicopter guns). It is applied where the shooter's damage is computed (`Unit.Power`), not inside `ZombieHorde.Damage`. Nests, mortars and base guns apply it in their own damage lines only while the Machine Shop is Held.

Damage source (needed so the type cannot leak)
- Today nests and base guns call `horde.Damage` without the heavy flag (`Game.cs:1170, 1492`), exactly like small arms, and snipers and trucks pass `heavy = true` and skip armour. A force-wide setting read inside `Damage` would therefore change nests and base guns and do nothing for snipers and trucks.
- `Damage`, `DamageRadius` and `DamageCone` take `Src src` in place of the `heavy` bool: `Small` (infantry small arms, helicopter gun), `Heavy` (snipers, trucks), `Fort` (nests, base guns, mortars), `Blast`, `Fire`, `Air`. The default value is `Fort`, so a caller that is missed gets no ammunition effect. Every unit call site is updated in the same commit.
- The ammunition type is applied only when `src == Small`.
- `Heavy` ignores armour and the Alpha's small-arms resistance, as heavy does now. Piercing therefore adds nothing to snipers and trucks; they are the answer to armour for a player without the Arsenal, and the card texts say so.

Type rules
- One force-wide setting `game.ammo`, chosen on the between-wave bar or the Arsenal panel. Free between waves; during a wave it costs 150 supply (sink Ammo) and puts every unit into an 8 s reload.

| Type | Effect on Small hits |
|---|---|
| Ball | No change. |
| Piercing | Armoured take full damage (not 0.35). Brutes x1.5. +1 body passed through. Everything else x0.9. |
| Incendiary | Each hit lights a burn of 15% of the hit per second for 2 s. Bloaters x1.4 and burst without hurting friends. |
| Shredder | Unarmoured ordinary infected x1.25. Flinch chance 80% (from 45%). Armoured take 0.2. |

Burn storage
- Burn is a fixed 16/s today, so "a share of the hit" has nowhere to live. Add `float[] burnDps` beside the existing burn timer. Flame and Dragon's Breath set `burnDps = max(burnDps, 16 x up.fire)`. An Incendiary hit sets `burnDps = max(burnDps, 0.15 x hit)` and the timer to `max(timer, 2 s)`. A new hit refreshes and never stacks. The burn tick uses `burnDps` with `Src.Fire`.

Class rules made true in code (cheap, on existing paths): armoured take 0.7 from Blast; brutes take 0.6 from Blast and 0.5 from Fire. New twist from wave 8: Plated (armoured share x3, bodies x0.9).

Touches: `Game.cs` fields `grade`, `ammo`, `gradeMul`, nest and base gun damage (1170, 1492); `Unit.cs` Power, pass-through in Fight; `ZombieHorde.cs` Damage (370-384), DamageRadius (411-427), DamageCone (496-521), burn tick, swap-remove (3.8), bloater burst (840-846); every `horde.Damage*` caller; `Game.Director.cs` Twist enum, PickTwist, TwistName/Line/Note (13-66); `Hud.cs` PREPARE bar (684-707), UpdateInfo.

### 3.6 Doors, roofs, losing a holding

Door rules
- The door is fixed while the building is held (3.2). It can be attacked from the door cell and the open cells next to it on the street side (3x3 area, up to about 8 attackers).
- Regeneration (18/s) stops for 6 s after any hit.
- Door max hp = 1400 + 150 per man inside + 800 per fortify level.
- "Fortify door": level 1 costs 150, level 2 300, level 3 450. Levels are lost when the door falls. "Repair door" in a break: 1 supply per 4 hp (half with the Machine Shop). Both are late-game money sinks (3.11).
- Toast, alarm pin and announcer at 50% and 25%. Holding alarm pins last 20 s.
- Door at 0: garrison evicted with 30 damage (as now). An outpost or landmark becomes Lost at once: no yield, capability off.

Lost holdings
- Nothing is spawned when the door falls; the infected that broke it are already there.
- At the end of that wave, if the holding is still Lost, it gets a dormant Lost pack of 8 + wave infected. Like a landmark pack it is only spawned when a ground unit comes within 30 m of the door, so it costs nothing against the live cap until someone goes to retake it.
- Retake: clear the pack (or, in the same wave, the infected around the door), put the headcount back inside; an outpost is re-bought at half price; a landmark is re-captured at half hold time.
- A Lost landmark stays Lost until retaken. A Lost outpost stays Lost until retaken or abandoned (3.3).

Roof threat (owner decision 1, section 7)
- Commit `217297e` deliberately made `Game.HighTarget` skip everything that is not airborne ("throwers only hit aircraft"). This design wants spitters (the existing throwers) to hit roof troops, because otherwise a roof is safe from everything but the door. That reverses the owner's choice, so it ships behind `static bool Game.spittersHitRoofs`, default false, and is switched on only after the owner agrees.
- When on: `HighTarget` includes roof units; a hit does 16 x (1 + 0.04 x wave), 34 m reach, 4-6.5 s cooldown. Live spitters are limited (3.8) so the number of rocks in the air is bounded.
- When off: roofs are threatened only through the door, and the bench band for men lost on roofs (6.1) is dropped.
- Airstrike friendly-fire rule made the same as the AC-130 either way: it spares roof units and aircraft only with Danger Close; otherwise all three calls hurt ground troops in the open and none hurt roofs.

Roof control (the owner's "troops on top don't know what they're doing")
- Seats by weapon: long reach (snipers, gunners, rifles) on the rim of threatened sides; short reach (flamers, breachers, assault) on the side of the fixed door, and they shoot infected standing in the door area first.
- Re-plan only moves men whose side changed; men keep firing while walking to a new seat.
- Target order on a roof: infected attacking this building's door, then spitters within reach, then nearest.
- Player order "Face": on the building panel, a four-way control (N, E, S, W, Auto). A set side gets at least 60% of the seats until changed. `OrderMode.Face` lets the player drag from the building toward a direction; touch uses the four buttons.
- Fix: `Unit.Go` computes the leave delay before setting `post = Leaving` (the `post == Inside` test there is always false today).
- Box select and F (select all) never pick sheltered units, so one right-click no longer empties every building. Sheltered men are selected through the building panel ("Pick them"), by clicking the building, or by a control group. No modifier key: Shift already means "add to selection" (`RtsController.cs:81`).

Touches: `ZombieHorde.cs` door block (677-690), thrower block (606-631); `Game.cs` DoorBeaten (619-637), DoorOf (590-616), HighTarget (491-504), ThrowRock/TickRocks (509-540), TickEconomy door regen (1186), HurtUnits (893-902); `Unit.cs` PlanRoof, TickRoof, Go, Evict; `RtsController.cs` OrderMode (8), selection (565-568), SelectAll; `Hud.cs` UpdateInfo; `Game.Territory.cs` Lose(building).

### 3.7 Crates, loot, kill pay, wave bonus

Crates
- Land on a road cell in a district picked with weight 3 where you hold nothing, 1 where you hold something, 0 in the Cordon. Highest tier allowed: 1 before wave 4, 2 before wave 9, then 3.
- Guards: 6 + 2 x wave sleepers (at most 40) within 12 m, flagged as guards. Site noise (the crate flare, the Wreck's smoke, 3.10) skips guards of that site, otherwise the flare would wake them and they would walk off toward the player. Guards wake when a unit comes within 14 m, when one of them is hit, or to any other noise.
- Landing flare: one `Game.Noise` of 70 m, after the guards are placed.
- Pickup: a ground unit within 4.5 m for 4 s; progress resets if it leaves. Helicopters cannot collect.
- Value 150 + 40 x wave (wave 1: 190, wave 10: 550, wave 20: 950), x1.25 with the Freight Yard. Every third crate also grants one draft.
- Interval 70-100 s, life 90 s, at most 2 alive. Pin text reads the real value.

Kill pay (one definition)
- Each wave has a kill budget K(w) = (300 + 120 x wave) x up.killPay.
- Kills (ledger source Kills): an infected spawned by the wave pays r(w) x its threat cost, where r(w) = K(w) / B(w) and B(w) is the budget actually bought for that wave after every multiplier (3.8). A fully killed wave therefore pays exactly K(w), whatever its size; Blood Money's larger waves do not pay more by themselves.
- Strays (ledger source Strays): everything else (sleepers, landmark and Lost packs, crate and window guards, the risen, infested buildings) pays 0.5 x r(max(wave, 1)) x cost. Before wave 1 the wave-1 rate is used.
- `up.killPay` is at most x2.34 (Bounty +25% twice, Blood Money x1.5; 3.18), not x4.5.
- The Alpha pays nothing per point; its bounty is the Alpha source (3.10).

Other
- Wave bonus stays 60 + 15 x wave.
- Loot = round10(rand(60,120) x tier x (1 + 0.05 x wave at search)). Cordon buildings 0.
- Early call pays seconds left x (2 + 0.5 x wave).
- Break 45 s; first wave at 60 s.

Target income at wave 10 for a player with 3 landmarks (two tier 1 including the Freight Yard, one tier 2) and 6 outposts (four tier 1, two tier 2), fetching 70% of crates over a 200 s cycle:

| Source | Supply | Share |
|---|---|---|
| Kills 1500 + Strays about 150 | 1650 | 26% |
| Wave bonus | 210 | 3% |
| Outposts | 1440 | 23% |
| Landmarks | 1800 | 29% |
| Crates: 200 / 85 s = 2.35 crates x 0.7 x 550 x 1.25 | 1130 | 18% |
| Total | about 6230 | |

Without the Freight Yard crates are about 905 (15%). Home-only player: 1500 + 210 = about 1710 (27%).

Touches: `Game.cs` TickDrops (1499-1560), OnZombieKilled (833-840) with the cost and wave flag passed from `ZombieHorde.cs` Kill, early call (1590-1598); `Game.Director.cs` BeginWave (130), SeedCity loot (279), TickCity (327-343); `Hud.Marks.cs:128` and the other two hard-coded "+250"; `Hud.cs:704` label.

### 3.8 Threat budget, health curve, packs

Rules
- Each wave has a budget B(w) in threat points. An ordinary infected costs 1.
- Costs: sprinter 1.5, armoured 2, bloater 3, spitter 4, screamer 6, brute 14, Alpha 400. From wave 14 a special can be bought Hardened (hp x1.8, damage x1.3, cost x1.8, darker coat).
- The director spends B by the mix table below, then enforces the body cap: while the body count is over the cap it removes ordinary infected and spends their points first on Hardening specials (most expensive first, until half of the specials are Hardened; before wave 14 this step is skipped) and then on extra brutes. Past the cap a wave gets meaner, not longer.
- Composition is bought into a queue per push; the independent per-spawn rolls in `SpawnZombie` go away, and so do uncapped bloater and screamer rates. Brutes are placed in the first 15% of their push.
- Specials keep today's health multipliers on top of `HpAt`: armoured x1.6, spitter x2, screamer x2.5, bloater x3, brute x16. Hardened multiplies again by 1.8.
- At most 4 + wave / 2 spitters are alive at once (`spitterLive`, tunable); the rest wait in the queue. This is the main dial for whether roof garrisons survive.
- Twists modify the purchase: Runners (65% of bodies as sprinters, bodies x0.8), Tide (body cap x1.5, rate x0.6), Encircle (every side), Brutes (brute share x2, front-loaded), Bloaters (share x4), Screamers (share x4), Plated (armoured share x3), Fog (sight -25%, noise radius x0.5), Night (sight -18%, bite x1.25), Rising.
- Cycle: wave % 5 == 0 is a Reckoning (3.10); wave % 5 == 1 (from wave 6) is a lull at 0.7x budget.

Special mix (share of budget points; the rest is ordinary; starting values in a static table `mix`, tuned by the bench)

| Waves | Sprinter | Armoured | Bloater | Spitter | Screamer | Brute | Ordinary |
|---|---|---|---|---|---|---|---|
| 1-2 | 5% | 0 | 0 | 0 | 0 | 0 | 95% |
| 3-4 | 10% | 5% | 3% | 0 | 0 | 0 | 82% |
| 5-7 | 12% | 8% | 5% | 2% | 2% | 5% | 66% |
| 8-12 | 15% | 10% | 6% | 3% | 3% | 8% | 55% |
| 13-19 | 15% | 12% | 7% | 4% | 4% | 12% | 46% |
| 20+ | 15% | 14% | 8% | 5% | 4% | 16% | 38% |

Check at wave 10 (B 7.9k): about 59 spitters over the wave, 9 alive at once; 45 brutes; 395 armoured. The forecast's "two largest special classes" reads from this table after the twist.

Health
- One function `HpAt(w)` is used by wave spawns, sleepers when they wake, infested buildings, packs, guards and the risen.
- Wake has two code paths today: `Wake()` and the noise loop, which sets `sleep[i] = false` directly. Both go through one new `WakeAt(i)`, which is where health is set to `HpAt(wave)` x class multiplier x the fraction of health it had.

Per-infected data
- New arrays: `byte[] field` (3.9), `ushort[] cost` in half points (ordinary 2, sprinter 3, Alpha 800; a byte cannot hold 1.5 or 400), `byte[] flags` (bit 0 spawned by the wave, bit 1 guard, bit 2 Hardened), `float[] burnDps` (3.5).
- `ZombieHorde.Kill` swap-removes by copying every array by hand. Each new array must be added there. `Bench -selfcheck` spawns and kills 10,000 infected in random order and fails if any array disagrees with a shadow copy.

Wave end
- `horde.awake` counts woken sleepers, burst packs and anything cut off from the distance field, so it cannot be the end test once the 120 s `sinceSpawn` fallback goes. A new counter `horde.waveAlive` counts only infected with the wave flag.
- The wave ends when spawning is finished and `waveAlive <= max(15, 3% of bodies)`. At 8% remaining stragglers frenzy: speed x1.6, gait cap lifted.
- Safety: if spawning is finished and no wave-flagged infected has dealt or taken damage for 90 s, the wave ends anyway. Leftovers lose the wave flag, pay the Strays rate and keep hunting.
- No wave overlap; nothing is hidden behind a deadline.

Live cap shares on web (the cap is 2600 for everything alive)
- Wave spawns always have at least 1700 slots.
- Off-budget infected have at most 900: sleepers at most 600 (the refill goal becomes min(260 + 25 x wave, 600)), landmark and Lost packs at most 150 together, crate and window guards at most 100 together, risen at most 50.
- A pack or guard group that would pass its share spawns smaller. The run log records each share's peak.

Numbers
- B(w): waves 1-8 keep 400, 750, 1250, 2000, 2900, 4000, 5300, 6800. From wave 9: 6800 x 1.08^(w-8): w10 7.9k, w15 11.7k, w20 17.1k, w25 25.2k, w30 37.0k. Times up.horde and waveScale. `budgetGrowth` is a static field.
- Body cap: min(B, 5000 + 150 x w) under web limits; x2 otherwise (6.3).
- HpAt(w) = 30 + 5w + 0.4w^2 through wave 10 (120), then 120 + 12 x (w - 10): w15 180, w20 240, w30 360, w40 480 (today 195 / 290 / 540 / 870).
- Growth of the wave health pool (B x HpAt, base curve without lull or Reckoning): x1.19 at wave 11, x1.15 at wave 16, x1.13 at wave 20, x1.12 at wave 28. This is what the M7 check tests.
- Bite stays 12 x (1 + 0.04w).

Touches: `Game.Director.cs` WaveSizeOf (50-54) becomes Budget, Push class (31) gains `role`, `queue`, `ref`, PlanWave (77-128), SpawnZombie (201-231), TickWaves end rule and rush (180, 198), Cluster (293-298), SeedCity goal (268), infested (319), TickRisen (437), Noise (238); `ZombieHorde.cs` Spawn (216-290), Wake and the noise loop, Kill swap-remove (319), Coat (878), gait cap (745-756); `Bench.cs` `-curve` prints B, bodies, the mix, special counts, HpAt, pool growth and K for waves 1-50 with no simulation; `-selfcheck`.

### 3.9 Push roles, spawn placement, forecast

Fields and roles
- Two distance fields. PREY is today's field (units 0, post 0, held doors 20, live crate cells 40) with fortification cells raised from 30 to 70 so hunters go round a wall when the detour is under about 7 cells. POST has only the post and forward bases as sources (fortifications 40, no crowd cost); it is rebuilt when fortifications change or every 1.4 s at most.
- Each infected has a 1-byte field index set at spawn. Sleepers, packs, guards and risen use PREY.
- Roles: HUNT pushes use PREY. STORM pushes use POST and still bite anything within reach on the way. Waves 1-2 are all HUNT. From wave 3, about 35% of each wave's budget is STORM, placed as whole pushes where there are 2+ pushes.

Sides
- Three sides have gates: North, East, West. Districts map to sides as in the 3.2 table (West: Rowhouses, Market; East: Freight, Foundry; North: Midtown, Downtown).
- Side weight: 1 + 0.5 per holding (outpost or landmark) in that side's districts. The HUD says where they lean ("Massing against Foundry").

Spawn placement (one rule)
- Anchors are the post, forward bases and Held landmarks. Outposts are not anchors.
- Each push has one reference anchor: the anchor in its side's districts that is farthest from the post, or the post if there is none. A Reckoning push's reference is its target landmark.
- Legal spawn cells for a push are road cells that are: 110-165 m from the reference anchor; at least as far from the post as the reference anchor is (so a push never appears between a forward landmark and the post); at least 80 m from every other anchor; at least 45 m from every unit.
- If there are fewer than 3 legal cells, the band widens to 80-165 m. If there are still fewer than 3, the push uses that side's edge gates, farthest from all anchors first. With the 3.2 candidate table every landmark has gates on its side at 108 m or more, so this last step should be rare; the bench counts how often it happens.
- Plans are made at wave end, 45 s before the first spawn, so troops can walk onto a spawn cell in the break. `PlanWave` stores the 3 best legal cells per push. At the push's first spawn the 45 m rule is checked again; if it fails the push moves to the next stored cell, then to the gate.
- The Arsenal's legal cells to its north are mostly the north gates themselves (about 124 m away), so northern pushes spawn at the edge and reach the Arsenal first.

Forecast
- Push pins show a role glyph (skull HUNT, flag STORM, horned head Reckoning) and the minimap block is coloured by role.
- Forecast panel on the PREPARE bar: next twist, sides with role glyphs, and the two largest special classes with one line of counsel ("armour: Piercing, snipers, fire"). With the Radio Mast held: exact percentages and per-side counts.

Fallback if the second field costs too much on web: POST becomes a static field rebuilt only when fortifications change.

Touches: `MapGrid.cs` ComputeFlow (51-82) takes a target array and seed list, FlowNextSpread (106-135) takes a field index; `Game.cs` RebuildFlow (1320-1348) split into SeedPrey / SeedPost, scheduler (1431); `ZombieHorde.cs` `byte[] field`, movement block (702-723); `Game.Director.cs` PlanWave candidates (92-94) and weights, first-spawn recheck in TickWaves, BeginWave banner, push toast (182-189); `Hud.Marks.cs` PinAt (137); `Minimap.cs`; `Hud.cs` (684-707); `Bench.cs` `-spawncheck`.

### 3.10 Windows and Reckoning

Windows (one timed opportunity per break; replaces the 80% rescue roll)
- Opened at each wave end from wave 1. One at a time. Shown as an edge pin with kind, reward and countdown. The timer overlaps the next wave. Passing is allowed; a missed window is listed on the end screen.
- All three kinds share one mechanic (a headcount held at a place for a time), so one `Window` class covers them.

| Kind | Requirement | Timer | Reward |
|---|---|---|---|
| Survivors | 3 men inside the house for 30 s | 100 s | 3-5 riflemen as one squad, or 60 supply each over the population cap |
| Wreck (downed transport) | 2+ ground units within 5 m for 40 s; smoke makes 60 m noise every 5 s | 140 s | 200 + 40 x wave supply and one draft |
| Convoy (stalled gun truck) | 2+ infantry within 5 m for 40 s | 140 s | The truck joins if the Motor Pool is held, else 400 supply |

- Distance from the nearest anchor: clamp(60 + 10 x wave, 70, 220) m.
- Guards: 10 + 3 x wave sleepers within 15 m (at most 60), placed around the site with the guard flag, so the Wreck's own smoke does not wake them (3.7). This also fixes the `Cluster(0, 1e4)` rescue bug.
- Weights: Survivors 3, Wreck 3, Convoy 2; no immediate repeat.

Reckoning (every fifth wave, announced one wave ahead)
- No random twist. Budget x1.15.
- One push targets the player's most valuable Held landmark (highest tier, ties to the farthest). That landmark is the push's reference anchor, so it spawns 110-165 m from it by the 3.9 rule and its infected use a third, small field whose only source is that door (built once at wave start, radius 180 m). With no landmark held it is a STORM push.
- That push is led by an Alpha with 6 + wave/5 brutes spawned in its first 2 s. The Alpha cannot be flinched, hits doors and fortifications for 120, and takes 0.35 from `Small` hits unless Piercing is loaded. `Heavy` hits (snipers, trucks), blast and air do full damage, so a player without the Arsenal still has an answer.
- Alpha health 60 x HpAt(w): w5 3,900; w10 7,200; w20 14,400; w30 21,600.
- Reward: Alpha killed: 400 + 60 x wave supply (source Alpha). Target landmark still Held at wave end: a draft with rarity forced to rare or better. Clearing the wave-5 and wave-10 Reckonings grants free sorties (3.11).
- Boss health bar on the wave header.

Touches: `Game.Director.cs` EndWave (151-164), StartRescue / TickRescue (352-415) generalised to Window, PickTwist, PlanWave, SpawnZombie boss branch; `ZombieHorde.cs` type constant (159), flinch (379), damage values (688, 718), Coat; `Game.cs` OweOffer with a minimum tier (430-449), SpawnUnit for the convoy truck (305); `Upgrades.cs` Draw forced tier; `Hud.Marks.cs` PinAt kind 5 (click to send, reuses `RtsController.Fetch` 645); `Hud.cs` wave header.

### 3.11 Brakes, population, sinks, free sorties

Brakes on solved builds
- Nests and mortars each use 1 population (their crew).
- Forward bases: no income. They keep +6 population, healing, the gun, the arrival point. Buildable only with the Motor Pool captured and in a district where you hold an outpost (or the Cordon). The 40 m spacing rule applies on rubble too. The build banner says "New recruits now arrive here", and "Reinforce here" on the post switches it back.
- Demolish: needs a ground unit within 30 m; not on landmarks or Held buildings; kill radius = building radius + 6 m; two-click confirm.
- Helicopters cannot pick up crates, establish outposts or complete windows.
- Support cooldowns start when the call ends; the HUD ring uses base x up.strikeCd, and up.strikeCd is never below 0.4. A second gunship cannot be called while one is up. Airstrike radius scales with up.blast. Game speed is restored after the AC-130.

Population (replaces "60 to about 110")
- Base 60, plus the Barracks perk in casual.
- +6 Freight Yard, +6 per Controlled district (at most 36), +6 per forward base.
- Cards: Conscription +5 (twice), Deep Reserves +10 (once): at most +20 (3.18). Skeleton Crew -15.
- Typical expander at wave 20: about 100. Ceiling with everything: about 140.

Late-game money sinks (so supply does not pile up from wave 15)
- Fortify levels 2 and 3 and door repair (3.6).
- Grade rush, 400 x the next grade (3.5).
- Casualties: holdings and Reckonings kill garrison men every wave; replacing them is the standing sink.
- The run log's "supply banked at wave end" shows whether these are enough (6.1 target 17). If not, raise the fortify and rush prices before adding anything new.

Free sorties (so the features the owner asked for are seen)
- Gunship, cockpit and AC-130 sit behind the Radio Mast, a tier-2 landmark, and a player who never expands dies at waves 9-12 without seeing them.
- Clearing the wave-5 Reckoning grants one free gunship sortie; clearing the wave-10 Reckoning grants one free AC-130 sortie. Each is a token shown on its card ("1 free sortie", with FLY IT on the gunship), usable once without the Radio Mast, no supply cost. They are in ranked too, since everyone gets them.

Touches: `Game.cs` PopCap / Population (22-24), Buy (567), CanFob / BuildFob (1064-1136), TickEconomy FOB line (1189), Demolish (1209-1216, 1300), cooldown starts (481, 545, 860), CallAirstrike (875), CallGunship / CallSpectre token path, SetSpeed (482); `Game.Build.cs` PlaceRun pop check; `Hud.cs` cards (270-275), demolish and salvage confirm.

### 3.12 Orders

Two verbs, so micro has something to express:
- **Attack-move** (Ctrl + right-click; button on the orders panel): units walk, stop to fire when a target is in reach, then continue. Not the A key: A pans the camera left (`CameraRig.cs:134`).
- **Hold** (toggle, key C): units do not chase or re-form, and keep firing in place.
- Right-click a crate or window pin with troops selected sends them there.
- Tap on empty ground twice within 0.4 s with troops selected on touch deselects.

Keys already taken (do not reuse): W A S D and arrows (camera), Q E (turn camera), R, B, V, Tab, T, Space, X, G, Z, F, H (go home), P, L, Esc, Delete, F9, F10, 0-9. New keys in this design: C (hold), N (next alert), M (city map), Y (fly the gunship).

Touches: `RtsController.cs` OrderMode (8), Keys (247-296), UpdateMouse right-click (360-379), Tap (509-536); `Unit.cs` movement and Fight gate; `Hud.cs` BuildOrders (356-364).

### 3.13 Territory interface, teaching, messages

- **Holdings strip** under the top bar: one chip per holding (district colour, kind icon, n/cap, door bar, +x/s). Flashes red under attack. Click jumps and picks. Key N cycles to the latest alert. 12 chips visible, scroll beyond. On compact screens it is a single "HOLDINGS n" button that opens a list.
- **Minimap layer**: district tint (bright when Controlled), landmark diamonds (hollow Wild, filled Held, red Lost), outpost squares, crates in gold, window marker.
- **City map** (key M, button on touch): the same layers full-screen with a per-district line: tier, landmark and what it gives, outposts 0-3, yield, sleeper level.
- **Building panel**: kind, capability text, yield, capture progress, inside and en-route counts, search state, door numbers and fortify level, Face control, and a reason on every disabled button.
- **Building marks**: shown for the whole district under the camera, not only within 34 m of selected infantry. Cap raised from 20 to 28.
- **Toasts** get a category (info, economy, danger). Danger toasts are red, last 8 s and are clickable to jump.
- **Coach**: an intro sequence (`Intro.cs`, voice lines `intro1`-`intro6`) is in progress and uncommitted. The order is: intro sequence, the current five coach steps, then four new ones: fetch a crate, establish an outpost, capture a landmark, read the forecast. `intro5` already says "take buildings ... grab the drops"; the new steps must not repeat its wording. How-to text gains holdings, crates, windows, control groups, shift-queue.
- **Wave report** replaces the wave-end banner text: paid per source, holdings lost, where the next push leans.
- **End screen**: sources of income, holdings by wave, ammunition grade at death, windows and crates missed, seed, score, and one sentence naming the cheapest missing thing, for example: "Fell at wave 14 on grade 0. The Arsenal was never taken."
- **Web warm-up**: every new visual (beacon column, landmark sign, district tint, crate guards' coat, Hardened coat, role glyph pins, cockpit canopy) is added to `WebWarm.Begin` so its first draw does not freeze the browser.

Touches: `Hud.cs` chips (366-377), Refresh (670-707), UpdateInfo (around 420-491), Banner (586-603), Toast (606-617), UpdateCoach; `Hud.Marks.cs` (82-90, 137); `Minimap.cs` (51-81); `RtsController.cs` Keys; `Hud.Menus.cs` help (14-25), ShowEnd (349-362); `Intro.cs`; `WebWarm.cs`; `Hud.uss` compact / touch classes; `Game.cs` did* flags (33).

### 3.14 AC-130 view

What exists after commit `257ceea`: orbit 200 m, altitude 270 m (slant about 336 m), per-gun lenses 22 / 26 / 32 degrees, opening zoom 26, widest 52, pan speed 22 + 2 x fov. At 16:9 that is about 275 m across on entry, and a 250 m street already fits. If the owner's "still too small" was said after that commit, the old acceptance check proves nothing, so this section widens it further (owner question 2, section 7).

Changes
- Opening lens 34 degrees (about 365 m across at 16:9). Widest lens 60.
- Selecting a gun no longer sets the zoom (`Spectre.cs:273`); the per-gun lens is only the narrowest useful view, shown as a tick on the zoom bar. The player's zoom is kept across gun changes and remembered for the next sortie.
- Fog: `Spectre` must not write `RenderSettings.fogDensity`. `TickMood` rewrites it during its 5 s fades (`Game.Director.cs` 446-482), so a saved value goes stale if a wave ends during a sortie. Instead the director gets `float fogScale` (1 normally; the AC-130 sets 0.35, or 0.2 under the Fog twist, and sets it back to 1 on End). `TickMood` computes `fogDensity = fogWas x (1 + 3.2 x mist + 1.2 x dark) x fogScale`, captures `fogWas` before anything else changes it, and no longer returns early while `fogScale` differs from the value last applied.
- Friendly marker size (559) and reticle gap (516-517) get a minimum on-screen size of 10 px.
- The 46 m aiming ring (`RtsController.cs:799`) is removed; the AC-130 card says "Sight moves anywhere".
- Pan speed 30 + 2.5 x fov m/s.
- Acceptance: at the opening lens 350 m of street is visible across the screen; at the widest lens the whole map fits; zoom survives a gun change and the next sortie; no white-out and no stale fog when a Fog or Night wave starts or ends during a sortie.

### 3.15 Apache cockpit (optional, no infrared)

Three code changes this needs first ("just like Spectre" is not enough)
- `Gunship.Call` returns void today. It returns the instance, and `Game` keeps `game.gunship`.
- The gunship is not a `Unit`, so spitters cannot target it. New interface `IHighTarget { Vector3 Pos; bool Alive; void Hurt(float d); }` implemented by `Unit` and `Gunship`. `Game.HighTarget` returns it, `ThrowRock` takes it, and `Rock.at` becomes an `IHighTarget`.
- `Gunship.Fly` computes the wanted velocity, yaw and height inside each of its phases (`enum Phase { In, Work, Out }`). Add `Phase.Piloted` with its own branch that takes those three from input; entering and leaving it are the only ways in and out. Handing back sets `Phase.Work` with the remaining time.

Rules
- The gunship card gets a second button "FLY IT" (also key Y while a gunship is on station). The automatic gunship remains the default.
- Takeover follows `Spectre.Begin/End`: rig input off, HUD hidden, Cinemachine brain off, restore on exit. A general `game.takeover` flag replaces the `game.spectre != null` checks (`Game.cs:357, 410, 418, 1369`, `Hud.cs:551-554, 652`, `RtsController.cs:226`). `_HordeThermal` stays 0 and the Volume is not touched.
- Camera parented to the gunship body at the pilot seat, near clip 0.3 m, FOV 62. A canopy frame built in code (struts, a dash panel) so no new art is needed.
- Controls, chosen for a browser: no pointer lock and no Ctrl. W/S forward and back, A/D strafe, Space climb, C descend (Ctrl + W would close the tab). The nose turns toward the mouse cursor: yaw rate = cursor offset from screen centre x 75 deg/s, with an 8% dead zone. Because the pointer is never locked, the first Esc reaches the game and hands the gunship back to the automatic pilot for the remaining time.
- Height between roof + 8 m and 60 m, roof clearance from `HeliBody.Fly` (118-126), map clamp +-206 m.
- Weapons: `Gunship.Fire` split into `TriggerCannon(dir)` and `TriggerRockets(point)`. Left button: chin cannon at the cursor ray, limited to 38 degrees off the nose. Right button: rocket pair, 16 rockets per sortie. Same damage as the automatic gunship (`Src.Air`), with the Radio Mast air multiplier.
- Piloted time on station 45 s (automatic 30 s).
- Risk: when piloted it has 1500 hp and spitters target it (they already target aircraft, so this does not depend on owner decision 1); at 0 it leaves early.
- HUD: `Hud.SightState` reused with mode "cockpit": altitude, speed, cannon rounds, rockets, hull, time, kills.
- Touch: left thumb virtual stick, right thumb drag to aim, fire and rocket buttons (the `Spectre.Fingers` pattern).
- Sound: rotor loop through a low-pass source for the interior.
- The simulation keeps running; speed is forced to 1 and restored.
- `HeliBody.Rotor` caches its texture and materials (it leaks one set per call today).

### 3.16 Sound and announcer

- Separate source pools: 8 for interface and support, 20 for world sounds, so rapid gun fire cannot cut off booms. Interface gain stays at 0.5 of master.
- Announcer queue gets priority (danger over economy over info); a danger line drops queued info lines.
- New lines: `captured`, `holdinglost`, `suspended`, `outpost`, `controlled`, `crate`, `window`, `windowlost`, `reckoning`, `alpha`, `alphadown`, `plated`, `arsenal`, `grade`, `strike_ready`, `gunship_ready`, `spectre_ready`, `offstation`, `dangerclose`, `massing`, `freesortie`.
- The voice pipeline already exists, so these are recorded, not left as toasts: add a `key|text` row per line to `ArtSource/voice/lines.txt`, generate with `ArtSource/voice/speak.ps1`, process with the same script the current sergeant voice uses (`process.py` / `process_gideon.py`), and the clips land in `Resources/Audio/Announcer` (loaded by file name). The lines are written in the same milestone as the event they announce. A missing clip still falls back to a toast.
- "Ready" lines fire when a cooldown reaches 0 (`Game.cs:1412-1414`). `Spectre.Say` also calls `sfx.Say`.

Touches: `Sfx.cs` pool (232), Play / Ui (399-427), Say (281-303); `Spectre.cs:237`; `ArtSource/voice/lines.txt`.

### 3.17 Score and ranked rules

- Score is computed from the ledger in EndWave: 1000 per wave cleared + 150 per landmark-wave held + 40 per outpost-wave held + 500 per Reckoning with the target held + 50 per crate + 100 per window + kills / 100.
- Ranked run: published daily seed (set through `Game.nextSeed` and one scene reload, 3.1); web limits on every platform (`Game.web = true`: live cap 2600, web body cap, web sleeper goal, the live shares of 3.8), because desktop otherwise runs a 15,000 cap and a different sleeper goal; orders blocked while paused.
- No permanent perk applies in ranked. One switch `Meta.Off` (true when `Bench.Running` or `Game.ranked`) is used by `Meta.Apply`, `Meta.Award` and `Meta.FreeRerolls`. Today `FreeRerolls` (the Second Look perk) sits outside `Apply` and only checks `Bench.Running` (`Meta.cs:31`), so it would leak into ranked.
- A ranked run may be resumed from its checkpoint at most 3 times (3.19); the count is in the ledger.
- The end screen shows seed, score and the per-wave ledger.
- Casual keeps the six perks. Commendations: 2 x wave + kills/500 + 3 per landmark captured.
- Submission to a server is a separate later step. The ledger lets a server recompute the score and reject impossible rows (spend above income, kills above spawns, a Debug row); it is not tamper-proof, so a bounty needs manual review of the top entries.

Touches: `Meta.cs` Apply (42), FreeRerolls (31), Award (54-57); `Game.cs` StartRun, HordeCap (40, 97), `web`, `ranked`; `Game.Director.cs` SeedCity goal (268); `Hud.Menus.cs` title mode toggle, ShowEnd.

### 3.18 Existing cards: keep, retune, remove

The 39 cards in `Upgrades.cs` were written for the old game. Two rules first, then each card.

- Card damage cap: `up.damage[type]` is clamped to 1.5 where it is read (`Unit.Power`). Today cards alone can reach about x4.9 on rifles (Match Ammunition 1.4 x 1.4, Elite Training 1.25 x 1.25, Glass Cannons 1.6), more than the top ammunition grade (3.5), which would make the Arsenal optional. The Veterans perk (casual only, up to +20%) multiplies after the cap. Overwatch is a separate roof multiplier.
- Reload floor: `up.reload` is never below 0.7.

| Card | Verdict |
|---|---|
| Match Ammunition | Retune: rifle damage +20%, max 2 |
| Penetrators | Keep (adds to Piercing's +1) |
| Extended Magazines | Retune: reload -15%, max 2 |
| Adrenaline | Keep |
| Dragon's Breath | Keep; uses `burnDps` (3.5) |
| Choke Tubes | Keep |
| Belt Feed | Retune: +20%, max 2 |
| Raufoss Rounds | Keep; the 90 blast follows the grade; text adds "ignores armour" |
| Spotters | Keep |
| High Explosive | Keep; now also widens the airstrike (3.11) |
| Thickened Fuel | Keep |
| Ceramic Plates | Keep |
| Field Dressings | Keep; does not add to the Clinic's regeneration (the higher applies) |
| Conscription | Retune: +5, max 2 |
| Supply Line | Keep |
| Bounty | Retune: kill supply +25%, max 2 |
| Reinforced Sandbags | Keep |
| Barred Doors | Keep; multiplies door damage, on top of fortify levels |
| Forward Air Controller | Retune: cooldowns -25% |
| Carpet | Keep |
| Salvage Crews | Remove (home income with no holding). Replaced by Supply Runs: outpost and landmark trickle +15%, max 2, needs one holding |
| Heavy Barrels | Retune: +25%, max 2 |
| Door Gunner | Keep; needs the Motor Pool |
| Submachine Drills | Retune: +20%, max 2 |
| Loiter Tanks, Autoloader, Twin Bofors, Depleted Uranium, Fuel Contract | Keep; need the Radio Mast |
| Overwatch | Retune: roof damage +25%, range +25% |
| Deep Reserves | Retune: +10, max 1 |
| Danger Close | Keep |
| Chain Reaction | Keep |
| Last Stand | Remove (pays for having no army; x2 outside the cap) |
| Elite Training | Retune: all damage +10%, max 2 |
| Glass Cannons | Retune: all damage +30%, troop health -40% |
| Blood Money | Retune: kill supply x1.5, waves +25% larger |
| Air War | Keep (bounded by the 0.4 cooldown floor) |
| Skeleton Crew | Keep |

New cards arrive only with their system: Supply Runs (M4), Requisition and Fortify fallbacks (M6). Card texts keep exact numbers, as now.

Touches: `Upgrades.cs` All table, `income` field and its Stats line removed; `Unit.cs` Power clamp; `Game.cs` TickEconomy income line (1177-1199).

### 3.19 Checkpoint and resume

- A run to wave 30 is 100-160 minutes and today a page refresh loses it. At the start of every break the game writes one checkpoint (PlayerPrefs, which is IndexedDB on web): seed, wave, supply, grade and counter, ammunition type, cards by name and count, squads by unit type and count, holdings (building index, state, fortify level, men inside by type), fortifications (type, cell, level), free-sortie tokens, the ledger rows so far.
- Unit positions are not saved. On resume the city is rebuilt from the seed, garrisons are put straight into their buildings, everyone else arrives at the post, and the break starts again from 45 s.
- The title shows "Resume wave N" when a checkpoint exists. The checkpoint is deleted on run end.
- This is the same text format and loader as the bench kit (6.3), so it is built once.
- Refreshing mid-wave replays that wave from its break. In ranked that is a retry, so the resume count is recorded and capped at 3 (3.17).

Touches: new `Checkpoint.cs` (write, read, apply); `Game.cs` StartRun, EndRun; `Game.Director.cs` EndWave; `Hud.Menus.cs` title.

### 3.20 Left out on purpose

Veterancy and squad specialities, a second currency, research queues, per-squad ammunition, horde adaptation to the player's damage mix, hives, wall-climbing roof assault, wave overlap deadlines, rising prices per nest, doctrines, holding upkeep, mid-wave saves. Each adds interface load or touches every damage caller. Revisit only after milestone 12 data.

---

## 4. How the owner's asks are met

| Ask | Where |
|---|---|
| Incremental RTS; "a player who fails to take a building downtown for the special ammo won't get as far" | Arsenal grade and types (3.5); card damage cap so cards cannot replace it (3.18); landmark capabilities (3.4); balance targets 6.1 |
| "You NEED to get the drops" | Crates scale with the wave, ground-only, guarded, about a fifth of income (3.7); a run with pickup off dies 3+ waves earlier (6.1) |
| Money from the map | Outposts and landmarks pay only while manned (3.3, 3.4); home-only income is about 27%; the one home-income card is removed (3.18) |
| Key buildings | Six landmarks, placement shuffled per run between equal slots (3.2) |
| Building control and how we take buildings | Capacity by floor area, en-route count, fixed doors, capture by headcount and time, Lost and retake, reasons on buttons (3.2-3.6, 3.13) |
| Roof troops | Seats by weapon, door-first targeting, fire while moving, Face order (3.6); spitters as a roof threat only if the owner agrees (section 7) |
| Better spawn and zombie mechanics, more dynamic play | Budget and mix table, roles, one spawn rule tied to the player's footprint, side weights, Reckoning, windows (3.8-3.10) |
| Hard, real strategy | Population split between line and holdings; brakes and sinks (3.11); forecast decisions each break |
| Better UI and UX | 3.12, 3.13 |
| AC-130 wider view | 3.14 (opening lens 34, zoom kept), and seen by every player through the wave-10 free sortie (3.11) |
| First-person Apache cockpit, no infrared | 3.15, and seen by every player through the wave-5 free sortie (3.11) |
| Quiet, meaningful sounds and announcer | 3.16 (new lines recorded through the existing voice pipeline) |
| Progression feels good | A new capability roughly every 3-4 waves; grade steps every second wave; wave report; end-screen sentence |
| Leaderboard readiness | Seed, ledger, score, ranked rules with web limits and no perks (3.1, 3.17) |
| Simulate high rounds | Section 6 |
| Runs in a browser | Live cap unchanged with fixed shares (3.8); four bytes and one float more per infected; one extra distance field plus a small Reckoning field; no new models; new visuals in `WebWarm`; frame time checked with `Probe.cs`; checkpoint at every break (3.19); cockpit controls without pointer lock or Ctrl (3.15) |

---

## 5. Build plan

Each milestone leaves the game playable. "Editor" is what to check by hand; "Bench" is what a headless run must print. At the start of each milestone re-find every method named in that section's Touches line; do not trust the line numbers.

**M0 - Ledger, seed, static prices, bench base.** (3.1, 6.3 base flags; no gameplay change)
- Editor: play two waves; end screen lists income by source; totals match the supply counter; "Again" gives a different city, the same `-seed` gives the same city.
- Bench: `-auto -seed 7` twice gives identical `-plandump` (city loot, twist order, push sides, draft offers). Within one run, for every wave, ledger income minus ledger spend equals the change in `supply` exactly. `-curve` prints the current table. The run summary prints simulated seconds per real second (needed to plan the matrix, 6.3). `-web` is on by default and the log states the live cap, body cap and sleeper goal in use.
- There is no comparison with the pre-change build: it has no seed flag, and moving rolls to new streams changes every other roll.

**M1 - Support and sound fixes.** (3.14, 3.16, the cooldown and speed items of 3.11)
- Editor: AC-130 opens at lens 34 with 350 m across; zoom survives a gun change and the next sortie; no white-out under Fog; fog is right after a Fog wave ends mid-sortie; speed returns to its old value on exit; cooldown ring matches the timer with Forward Air Controller; "ready" lines play; a 25 mm burst does not cut an explosion tail.
- Bench: existing `call` trials still pass.

**M2 - Districts, landmarks, capacity, fixed doors, minimap layer.** (3.2)
- Editor: six beacons visible from the RTS camera; minimap tints; a 43.5 m square building takes 14, a 19.5x43.5 one 10, a small one 6; "en route" counts; refused men toast; a held building's door does not move when a second squad arrives from another side.
- Bench: for 20 seeds: 6 landmarks, each in a block from the 3.2 table, each reachable by road from the post, no landmark door area blocked by a car; prints the district and landmark table with distances; `grid.doorOf` has exactly 9 marked cells per fixed door and none left behind after a door moves.

**M3 - Outposts, doors, roofs.** (3.3, 3.6)
- Editor: depot button gone; outpost needs search + 2 inside; pulling the men stops pay; 8 infected at a door break it in under a minute; fortify levels add 800 each; a Lost outpost shows "Abandon"; the Lost pack appears only when approached after the wave; Face order turns the roof; men fire while reseating; F and box select no longer pick sheltered men. With `spittersHitRoofs` on: spitters hurt roof men.
- Bench: turtle policy (current bot) income within 10% of Kills + Strays + WaveBonus; a scripted 2-man outpost in a push path is Lost on 70%+ of trials from wave 6; with 8 men and a level-1 door it holds on 75%+. Both roof settings are run and reported side by side for the owner.

**M4 - Crates, kill budget, loot, brakes, card retune.** (3.7, rest of 3.11, the retunes and removals of 3.18)
- Editor: crate pin shows real value; helicopter cannot take it; 4 s timer; guards stay asleep through the landing flare and wake when approached; nest uses 1 population; demolish needs a unit near and two clicks; Salvage Crews and Last Stand never appear.
- Bench: the Kills source is within 5% of (300 + 120w) x up.killPay on every wave that is fully cleared; Strays are reported separately and stay under 25% of Kills; crates are 15-25% of income for a bot scripted to fetch, with and without the Freight Yard; rifle card damage never exceeds x1.5.

**M5 - Landmark capture, yields, bench grants and kits.** (3.4 capture and yield only; 6.3 `-grant`, `-startwave`)
- Editor: pack bursts at 30 m; bar fills with 4 inside, pauses with 3; alarm wakes the street; Lost landmark shows red and can be retaken at half time.
- Bench: new flags `-grant none|t1|all` (hands holdings to the bot at fixed waves: tier 1 at wave 2, tier 2 at waves 5-8, Arsenal at 11, with garrisons taken from its force), `-nocrates` and `-startwave W -kit file`. `-grant all` earns 2.9x to 4x what `-grant none` earns at wave 10 (the same band as target 7).

**M6 - Capabilities, locked cards, ammunition.** (rest of 3.4, 3.5)
- Editor: each landmark switches its capability on and off with the garrison; locked cards name their landmark and jump to it; rare and elite cards respect their gates; grade rises every second held wave; grade rush charges 400 x grade; type selector works; Piercing visibly kills armoured faster.
- Bench: fixed-stream trials: Piercing against 45% armoured kills 1.8x faster than Ball; Shredder against unarmoured 1.2x; Shredder against 45% armoured at most 0.8x. The Nests trial and the sniper and truck trials give the same result under every ammunition type. `-grade N` pins the grade; each step moves the median death wave by 2-4.

**M7 - Threat budget, mix, health curve, roles, spawn rule, forecast.** (3.8, 3.9)
- Editor: brutes arrive at the front of their push; storm pushes ignore a bait squad; hunters walk round a wall with a gap; pins show role glyphs; forecast panel matches what arrives; no push spawns within 45 m of troops, including troops moved onto the planned cell during the break; the wave ends with a district's sleepers still awake elsewhere.
- Bench: `-curve` shows pool growth per wave at most x1.20 for waves 11-15, x1.16 for waves 16-28 and x1.125 after. `-selfcheck` passes. `-spawncheck` prints, for 20 seeds and every side with every landmark held, the number of legal cells (at least 6) and how often the gate fallback was used (under 5% of pushes). No run hits the 90 s wave-end safety more than once. Live shares never exceed 3.8. Web build: `Probe.cs` (`?probe`) frame time at 2600 live within 10% of the M6 build. Median wave clear time 2.5-4.5 min for waves 5-25.

**M8 - Windows and Reckoning.** (3.10, free sorties of 3.11)
- Editor: one window pin per break; each kind completes by holding the headcount; guards stand around the site and do not leave when the Wreck smokes; wave 5 announces the Reckoning; Alpha bar shows; target landmark named; free gunship token after wave 5, AC-130 token after wave 10.
- Bench: Alpha time-to-kill 40-120 s at waves 10 and 20 for `-grant all`; a landmark with the minimum 4 men is Lost in 60%+ of Reckonings.

**M9 - Autopilot policies.** (6.2)
- Bench: the three policies run to death on 5 seeds without stalling; expander captures a tier-1 landmark by wave 4 on 4 of 5 seeds.

**M10 - Territory interface, orders, teaching, checkpoint.** (3.12, 3.13, 3.19)
- Editor: holdings strip, N key, city map, wave report, coach steps after the intro, Ctrl + right-click attack-move, hold, end-screen sentence; refresh the page in a break and in a wave and resume both; check compact and touch layouts at 375x812; on web, no freeze the first time a beacon, a guard pack or a role pin is drawn.
- Bench: a kit written from a checkpoint at wave 12 and loaded with `-startwave` reproduces supply, grade, cards and holdings.

**M11 - Apache cockpit.** (3.15)
- Editor: FLY IT enters and the first Esc returns with HUD, camera and speed restored, in the browser too; no thermal; canopy not clipped; cannot fly through roofs or off the map; spitters hurt it; touch controls work.
- Bench: a gunship call with no pilot behaves as before.

**M12 - Score, ranked, retune.** (3.17, section 6)
- Editor: ranked toggle on the title reloads into the daily city; perks, including Second Look rerolls, have no effect in ranked; end screen shows seed and score.
- Bench: full matrix (6.3) inside every band; a ranked run with all perks bought has the same start state and the same reroll count as one with none; desktop ranked reports live cap 2600.

---

## 6. Balance for high rounds

### 6.1 Targets (median over 5 seeds unless stated)

1. Turtle policy dies between waves 9 and 12, never past 14.
2. Expander policy reaches wave 20+; best seed 26+. A good human should reach 30+.
3. Greedy policy (never recalls) dies 3+ waves earlier than expander on the same seeds.
4. Expander forbidden the Arsenal stalls by wave 16 on 4 of 5 seeds; allowed, it passes wave 20 on 4 of 5.
5. Expander with crate pickup off dies 3+ waves earlier.
6. Income share at wave 10 for expander: kills and strays 20-30%, outposts and landmarks 40-55%, crates 15-25%, other under 10%.
7. Home-only income at waves 10, 15, 20 is 25-35% of expander income.
8. Men in garrisons for expander: 25-40% of the force at wave 10, 35-50% at wave 20.
9. Holdings lost per wave for expander from wave 8: 0.3-1.0.
10. A landmark is Lost and retaken in 60% of expander runs that reach wave 15.
11. Rifle hits-to-kill on an ordinary infected: 2-7 for expander through wave 25. A turtle that drafts every damage card (so x1.5) needs at least 1.5x the expander's hits at wave 16 and 2.5x at wave 22 (measured with `-grade 0` from a kit). The old "above 10 for turtle" band is dropped because it ignored cards.
12. Outpost payback 150-240 s at the wave it is usually bought.
13. Wave clear time 2.5-4.5 min for waves 5-25; no wave above 7 min.
14. Web: `Probe.cs` frame time at 2600 live with two fields and 30 holdings within 10% of today; live count never above 2600; off-budget infected never above 900.
15. Same seed and policy: identical plan dump; score spread across 5 repeats at most 12%.
16. Expander score at least 3x turtle on the same seed.
17. Supply banked at wave end for expander from wave 15: at most 1.5x that wave's income.
18. Population for expander at wave 20: 90-110.
19. (Only with `spittersHitRoofs` on) roof men lost to spitters per wave for expander from wave 8: 0.5-3.

Tuning order when a band is missed: `budgetGrowth` (1.08), the late hp slope (12), the `mix` table and `spitterLive`, `gradeMul`, the card damage cap, yield rates, crate value, sink prices. Change one at a time.

### 6.2 Autopilot changes

`Game.Autopilot` (`Game.cs:911-1010`) is split into policies in a new `Game.Policies.cs`, picked by `-policy`:

- **turtle**: today's behaviour. Uses `CostOf`, skips locked cards.
- **expander**: keeps a home guard of 60% of infantry. In each break it sends the 6 healthiest idle infantry to the nearest unsearched building of the lowest unfinished district, establishes an outpost when searched, leaves 2 inside. It captures landmarks in tier order when force >= headcount + 6 (walks the group in, waits for the hold, leaves headcount + 2). It refills any garrison below its minimum from the home guard. It sends the nearest ground squad to any crate or window within 150 m when the post is above 60% hp. It fortifies a door the forecast points at when supply > 400, repairs doors and rushes the grade when supply > 1500. It picks ammunition from the forecast (armoured share over 12%: Piercing; bloaters over 8%: Incendiary; else Shredder). It pulls 2-man outposts on the Reckoning target's side. It calls airstrikes as now and the gunship when available, and spends free sorties at once.
- **greedy**: expander that never pulls back or refills the home guard.

Shared changes: `RtsController.Fetch` logic moves to `Game` so the bot can use it; the bot buys from what is unlocked; the draft pick prefers cards matching what it holds.

### 6.3 Bench changes

What the bench does today (checked in `Bench.cs`)
- `Bench.On = !auto`. Under `-auto`, `Bench.On` is false, so the auto bench already runs SeedCity, base guns, base healing and random twists. Only `-bench` trials skip them. Nothing to change there.
- `-auto` stops each run at 3600 s of game time (`Bench.cs:109`). Wave 35 is roughly 2 to 2.5 hours of game time, so every long run is cut off today.
- Off WebGL, `HordeCap` is 15000 (`Game.cs:97`) and the sleeper goal is 420, so the headless desktop bench balances a different game from the browser.

Changes
- `-web` (on by default; `-desktop` turns it off) sets `Game.web`: live cap 2600, web body cap, web sleeper goal, live shares. Ranked uses the same switch (3.17).
- `-maxtime S` replaces the fixed 3600 s; default 14400 (4 hours of game time). A run also ends as "stall" if the wave number has not changed for 900 s.
- `-twists off|fixed|seeded`; seeded draws from the Director stream.
- Flags: `-seed S`, `-policy P`, `-towave N`, `-grant none|t1|all`, `-nocrates`, `-grade N`, `-noarsenal`, `-plandump`, `-curve`, `-selfcheck`, `-spawncheck`, `-startwave W -kit file`.
- `Tune` reaches: budgetGrowth, bodyCapBase, hpLateSlope, the mix table, spitterLive, gradeMul, the card damage cap, outpost and landmark yield rates, crate base and slope, kill budget base and slope, sink prices, all prices.

Kits (`-startwave W -kit file`)
- There is no save code in the game and a ledger holds no unit positions, fortifications, cards or holding states, so a kit cannot be "taken from a run". A kit is a hand-written text file that describes a made-up but plausible state, in the same format the checkpoint writes (3.19):

```
wave=20
supply=2500
grade=5
ammo=Piercing
squads=Rifle:24,Assault:8,Sniper:6,Gunner:6,Medic:4,Humvee:2
cards=Match Ammunition:2,Ceramic Plates:1,Barred Doors:1
landmarks=Clinic,FreightYard,RadioMast,MotorPool,Arsenal
landmarkmen=6
outposts=Rowhouses:3,Freight:2,Market:2,Midtown:1
forts=Nest:6:2,Sandbag:20:1
```

- The loader builds the city from `-seed`, marks the named landmarks Held with `landmarkmen` inside each (taken from the squads), establishes each district's outposts on the searched buildings nearest its landmark with 2 men each, places fortifications round the post in the bot's usual pattern, and starts the break before wave W. Three kits are kept in the repo: `kit_w12_turtle`, `kit_w20_expander`, `kit_w28_expander`. They are rewritten by hand from real run logs after M9; from M10 a real checkpoint can be used instead.

Matrix and how long it takes
- The bench runs at a fixed 1/30 s step with the frame rate uncapped, so "3x speed" means nothing; real time is whatever the machine manages. It is not measured yet: M0 prints simulated seconds per real second. Planning figure until then: a run to wave 35 is about 8,000-9,000 s of game time; if the simulation manages 5x real time at 2600 live, one run is about 30 minutes and 30 runs are about 14 hours on one core.
- So there are two matrices. Short (every milestone, under an hour): 3 policies x 2 seeds to wave 20, plus the three kits x 2 seeds for 5 waves each. Full (M9 and M12, overnight, one process per core): 3 policies x 5 seeds to wave 35, plus `-grant` ceilings (none, t1, all) x 5 seeds.
- One CSV row per wave from the ledger, and a summary line per run: wave reached, score, cause of death (which push role reached the post, or which wave the last base fell), stall or time-out if any.
- The policies are crude and are used to compare against each other and to catch regressions. Re-anchor the bands after a human play pass at M6, M8 and M12.

---

## 7. Questions for the owner

These are built behind a switch or with a stated default, so work does not wait, but each needs a yes or no.

1. **Spitters hitting roof troops.** Commit `217297e` made throwers hit only aircraft. This design wants them to hit roofs so that a roof is not free safety (3.6). Default: off (`Game.spittersHitRoofs = false`), your last decision stands. M3 reports the bench both ways. Turn it on?
2. **AC-130 "still too small".** After commit `257ceea` a 250 m street already fits at the opening lens. If the complaint came after that commit, 3.14 goes further (opening lens 34 for about 365 m across, zoom kept between guns and sorties, widest 60). If it came before, 3.14 can stop at the fog and marker fixes. Which was it?
3. **Run length.** Wave 30 takes 100-160 minutes. The checkpoint (3.19) makes that survivable in a browser. If a daily ranked board should take under an hour, the ranked mode needs a shorter format (for example start from a fixed wave-10 kit); not designed here.
