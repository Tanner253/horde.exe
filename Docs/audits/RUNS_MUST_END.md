# HORDE.EXE ranked audit: must every run end?

Repo `C:\Users\perci\source\repos\Unity\LastCordon`, branch `ui-touch-rework`, head `12bdb02`. Read-only analysis; nothing in the repo was changed.

## Verdict

**In the limit, yes; in practice it is not proven, and there are two holes that a prize hunter will look for.**

- The only way a run ends is the Command Post dying (`Game.cs:1040` is the only `End(...)` call; `TotalWaves = 8` at `Game.cs:22` is unused, there is no win).
- From wave 9 the horde's health, bites and stones grow geometrically (x1.07 a wave on top of a quadratic, `Game.Director.cs:65-67, 71, 94`; `ZombieHorde.cs:877`; `Game.cs:742`). Every term on the player's side is bounded or grows as a polynomial of time (section 2). So no defence lasts for ever, as long as the horde's pressure actually reaches it.
- **Hole 1 (pressure falls with the wave number).** The live cap counts sleeping infected (`Game.Director.cs:289` gates spawns on `horde.count`, which includes sleepers). The sleeper goal rises 25 a wave with no top (`Game.Director.cs:426`) and stragglers that find nobody doze and stay (`ZombieHorde.cs:845`, `248-258`). So the number of wave bodies that can be alive at once is 2,600 minus sleepers: about 2,190 at wave 6, 1,840 at wave 20, 1,340 at wave 40, and a floor of 200 from about wave 86. A player who leaves sleepers alone (the natural thing, they pay 1 supply per 5) gets this for free; one who can hoard dozed stragglers could choke a wave to a trickle. Not tested in play.
- **Hole 2 (nothing makes a long wave cost anything).** A wave has no clock. It ends only when every body has spawned and few are left awake (`Game.Director.cs:298`). Spawning past the cap waits on kills. Meanwhile crates (200 per 70-100 s, `Game.cs:1762-1771`) and Salvage Crews (up to 1.5 a second, `Upgrades.cs:64`, `Game.cs:1543-1545`) keep paying, research keeps running, and men keep training.
- **The practical ceiling is unknown and probably far above the design target.** BALANCE_HARD 2.1 wants "No policy reaches wave 25". My estimate (section 4, formulas only, no simulation): a single-target gun line falls at about wave 15-20; a massed grenadier army with both High Explosive cards and endless Infantry Weapons research plausibly lasts to wave 30-45, because shell damage scales with research (`Unit.cs:281, 671`) and each shell hits every body in a 9.1 m circle with no limit (`ZombieHorde.cs:557-573`). Confidence: low. No bench run has gone past wave 12; the longest evidence is "alive at wave 10" on some head-start seeds.

So the answer for a prize mode today: **every run ends eventually, but you cannot yet state the wave by which perfect play must lose, and one mechanism (hole 1) makes late waves structurally easier, not harder.** Section 6 has a bench plan to measure the bound and three small changes that would guarantee it without touching waves 1-8.

## What I checked, and what I did not

Read in full: `Docs/BALANCE_HARD.md`, `Game.Director.cs`, `Game.cs`, `Upgrades.cs`, `UnitSpec.cs`, `Meta.cs`, `Game.Research.cs`, `Game.Build.cs`, `Bench.cs`. Read the relevant parts of: `ZombieHorde.cs` (lines 1-1100: spawn, damage, tick, dozing, bites, climbing), `Game.Base.cs` (specs, force, site limits, refunds), `Unit.cs` (power, health, firing, reload), `Game.Skilled.cs` (knobs, head start, steps, card order), `Game.Bot.cs` (spare research), `MapGrid.cs` (flow field), `Spectre.cs`, `Gunship.cs`, `Game.Lots.cs`, `Probe.cs`, `Hud.Menus.cs` (end screen), `RtsController.cs` (debug keys), `ProjectSettings` (run in background, max timestep). Grepped `Docs/GAME_DESIGN.md` and `Docs/PLAYTEST.md` for score and ranked rules.

Not done: no bench run (the Windows build is stale), no Editor, no play. Every number below marked "estimate" comes from the code's formulas plus stated assumptions. The two scratch scripts that made the tables are in `ranked-quality\scratch\curve.py` and `god.py`.

Searches behind "missing" claims:
- No score: `grep -i "score|leaderboard|ranked"` over `Assets/Scripts/*.cs` finds only bot placement scores and one comment. The end screen (`Hud.Menus.cs:418-430`) shows waves held (`wave - 1`), kills, men lost, time and commendations.
- No wave clock or enrage: `grep -i "enrage|overtime|sudden|timeLimit|maxWave|waveClock"`; `waveClock` is only used to time pushes (`Game.Director.cs:274-287`).
- No win: `grep "End(true|End(false|TotalWaves"`.
- No ranked switch: `Meta.Apply` only checks `Bench.Running` (`Meta.cs:45`); BALANCE_HARD 3.6 says the same.

## 1. How the horde's pressure grows

All at K values (the shipped ones, BALANCE_HARD 3.4), confirmed in code.

| Term | Formula | Where |
|---|---|---|
| Bodies asked | 400 / 750 / 1,250 / 2,000 / 2,900 / 4,000 / 5,300 / 6,800, then +900 a wave | `Game.Director.cs:57, 73-82` |
| Bodies sent | min(asked, 3,600); twist factors (Tide x1.5, Encircle x1.1, Runners x0.8) are applied before the cap | `:156-161` |
| Weight W | asked / sent, at least 1; sqrt(W) multiplies health and special shares | `:162, 309-310` |
| Endless E(w) | 1.07^(w-8) for w > 8 | `:65-67` |
| Ordinary health | (30 + 5w + 0.4w^2) x sqrt(W) x E | `:85, 310` |
| Brutes | share min(12%, min(7%, 0.8% + 0.45% w) x sqrt(W)) from wave 4, health x16, lead each push at its pace | `:104, 222, 313-321` |
| Armoured | min(35%, min(16%, 3% + 1% w) x sqrt(W)), health x1.6, small arms do 35% | `:331`, `ZombieHorde.cs:476` |
| Spitters | min(5%, 0.5% + 0.2% w) x sqrt(W), health x2. **The 5% cap is applied before the weight, so the real share passes 5% at wave 13 and is 8.8% at wave 20, 12% at wave 30** | `:101-102, 330` |
| Bloaters, screamers | 1.8% + 0.2% w (x3 health); 0.6% + 0.06% w (x2.5) | `:326-329` |
| Bite on a man | 12 (brute 34) x (1 + 0.04w) x E, every 0.75-1.1 s | `ZombieHorde.cs:876-877` |
| Bite on works | 9 x (1 + 0.08w) x E; x0.5 on buildings, x0.3 on the post, x card on bags | `Game.Director.cs:94`, `Game.cs:985-994` |
| Brute blow on works | 75, **flat**: not scaled by wave or E, so from wave 24 an ordinary bite (77.6) is heavier than a brute's blow | `Game.Director.cs:93`, `ZombieHorde.cs:938` |
| Door of a held building | 9 (brute 60), flat by design | `ZombieHorde.cs:892` |
| Stone | 16 (roof 6.4, helicopter 24, nest 40) x E | `Game.cs:676-678, 742-743` |
| Pace | 2.1-2.4 m/s a push; runners up to 42% of a wave by wave 20; no growth after that. Speed is capped by the gait (`natural x maxRate`) | `Game.Director.cs:103, 178, 304-308`, `ZombieHorde.cs:973-976` |
| Pushes | 1 / 2 / 2 / 2 / 2 / 4, pairs from wave 5, south from 6; a push pours in 6-26 s | `Game.Director.cs:96-99, 180-184` |
| Live cap | 2,600 alive on web, sleepers included | `Game.cs:54-57, 124`, `Game.Director.cs:289` |

Worked table (`scratch\curve.py`; averages include the specials):

| Wave | Bodies | W | Ordinary hp | Brute hp | Brutes | Spitters | Health pool (M) | Pool growth | Bite on a man | Bite on works | Stone | Purse | Live slots left after sleepers |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 2,900 | 1.00 | 65 | 1,040 | 88 | 42 | 0.30 | x1.76 | 14.4 | 12.6 | 16 | 1,100 | 2,215 |
| 6 | 3,600 | 1.11 | 78 | 1,255 | 133 | 62 | 0.48 | x1.60 | 14.9 | 13.3 | 16 | 1,230 | 2,190 |
| 8 | 3,600 | 1.89 | 131 | 2,102 | 218 | 98 | 0.99 | x1.42 | 15.8 | 14.8 | 16 | 1,490 | 2,140 |
| 10 | 3,600 | 2.39 | 212 | 3,398 | 295 | 128 | 1.88 | x1.37 | 19.2 | 18.5 | 18.3 | 1,750 | 2,090 |
| 12 | 3,600 | 2.89 | 329 | 5,261 | 379 | 159 | 3.38 | x1.33 | 23.3 | 23.1 | 21.0 | 2,010 | 2,040 |
| 15 | 3,600 | 3.64 | 597 | 9,557 | 432 | 212 | 6.72 | x1.22 | 30.8 | 31.8 | 25.7 | 2,400 | 1,965 |
| 20 | 3,600 | 4.89 | 1,444 | 23,106 | 432 | 315 | 16.6 | x1.19 | 48.6 | 52.7 | 36.0 | 3,050 | 1,840 |
| 25 | 3,600 | 6.14 | 3,170 | 50,716 | 432 | 392 | 37.0 | x1.17 | 75.8 | 85.3 | 50.5 | 3,700 | 1,715 |
| 30 | 3,600 | 7.39 | 6,503 | 104,051 | 432 | 431 | 76.6 | x1.15 | 117 | 136 | 70.9 | 4,350 | 1,590 |
| 40 | 3,600 | 9.89 | 23,844 | 381,499 | 432 | 498 | 286 | about x1.14 | 272 | 329 | 139 | 5,650 | 1,340 |
| 50 | 3,600 | 12.39 | 77,240 | 1,235,847 | 432 | 558 | 944 | about x1.13 | 617 | 772 | 274 | 6,950 | 1,090 |

Reading it:
- **Bodies stop at wave 6** (3,600). After that a wave is the same count, pouring in the same 50-60 s, at the same pace. What grows is health and damage.
- **The health pool grows x1.37 a wave at wave 10, x1.19 at 20, x1.15 at 30, and tends to about x1.12-1.13.** It decelerates: the brute share hits its 12% cap at wave 14 and the armoured share at wave 20, the quadratic's ratio shrinks, and only the x1.07 stays. Doubling time settles at about 6 waves.
- **Does the live cap flatten it?** The count, yes, already from wave 6: 3,600 bodies against about 2,190 free slots, so the last 1,400 wait on kills. A later wave is not more bodies at once; it is the same crowd with more health, so it takes longer to kill in proportion to pool / damage per second.
- **Does waiting cost the player?** By rule, no. The purse is fixed (`Game.cs:1085`), so slow kills earn nothing extra from kills, but there is no clock, no enrage, no next wave until this one ends. Time income continues (hole 2). The only cost of time is attrition: walls chewed, men bitten.
- **The live slots shrink as the run goes on** (last column). `TickCity` refills sleepers each break up to `260 + 25 x wave` while the total is under 2,400 (`Game.Director.cs:426`); they stand 80-220 m out (`:410`), mostly beyond gunfire noise (rifle 42 m, grenadier 50, gunner 60, sniper 75, `Unit.cs:783-796`; the men stand within about 20 m of the post), and have trivial health (`:416`, no weight, no E). Each one is a wave slot that cannot bite.

## 2. The player's ceiling

| Term | Ceiling | Growth | Where |
|---|---|---|---|
| Start | 400 (+50 a Stockpile rank, perks are on in every run today) | fixed | `Game.cs:55`, `Meta.cs:46` |
| Purse | (450 + 130w) x kill pay; kill pay at most x2.34 (Bounty x2, Blood Money) | linear in w | `Game.cs:35`, `Game.Director.cs:89`, `Upgrades.cs:59, 83` |
| Wave bonus | 60 + 15w | linear | `Game.Director.cs:61, 91` |
| Early call | at most 30 a wave (seconds left of a 30 s break) | fixed | `Game.cs:1856` |
| Crates | 200 every 70-100 s of game time, in waves too; a unit must reach it | **linear in time** | `Game.cs:1762-1771, 1810` |
| Salvage Crews | +0.5 a second, 3 copies | **linear in time** | `Upgrades.cs:64`, `Game.cs:1545` |
| Loot, survivors | about 27,500 on the map in all; 3-5 free riflemen or 60 each after most waves | finite / linear | `Game.Director.cs:394, 252, 513-521` |
| Secured buildings, forward bases | +1.5 and +2 a second, but only offered under the old bench rules (`game.Classic`) | not in the live game | `Hud.cs:588, 611` |
| Force | min(120, 20 + 8 a Depot) + cards (+6 x4, +12 x2) = **168**; +8 from the Barracks perk | fixed | `Game.Base.cs:205`, `Upgrades.cs:57, 74`, `Meta.cs:47` |
| Buildings | 30 | fixed | `Game.Base.cs:154, 300` |
| Nests, mortar pits | 2 force each, so inside the 168 | fixed | `Game.cs:40`, `Game.Base.cs:167-181` |
| Sandbags, barriers, wire, barrels | **no count limit**, only money and ground; health and damage flat (barrel 520 in 7.5 m, chains to barrels within 6 m) | linear in money | `Game.Build.cs:17-20, 64-69, 407-415` |
| Repairs | instant, any time, in a wave too: fortifications half their worth for full health, buildings 1 supply per 8 health, the post at most 300 (550 fortified) for all 4,000 (6,400) | linear in money | `Game.Build.cs:296-329` |
| Draft cards | every card has a `max`; 55 takes exhaust the pool in the live game (Ceramic Plates and Elite Training are not drawn while research exists). Largest stacks: rifle damage x1.25^2, Glass Cannons x1.4 on everything, reload x0.64, blast x1.82, nest and base guns x1.56, air cooldown floor x0.4 | **bounded** | `Upgrades.cs:24, 44-85, 168-175` |
| Infantry Weapons / Body Armour research | **no top level**: x1.12, 1.24, 1.36, then +0.08 a level for ever. Price 350 + 100 x (level - 4), 80 s a level, one building per line at a time | **unbounded, linear** in levels; about sqrt(money) | `Game.Research.cs:25-28, 73-89, 109, 150-151` |
| Other research | once each | bounded | `Game.Research.cs:29-40` |
| Airstrike | 8 (13 with Carpet) bombs of 420 in 9.5 m, 60 s | flat damage | `Game.cs:63, 1127-1131` |
| Gunship | 95 a round in 1.9 m plus rockets, 30 s on station, 75 s | flat | `Gunship.cs:10, 216`, `Game.cs:53` |
| AC-130 | 150 / 360 / 1,600 a shell, 40 s (+20 x2), 150 s | flat | `Spectre.cs:27-29`, `Game.cs:46` |
| Helicopters | 30 a round in 1.3 m, x2.1 from cards; 3 force; research does not apply (not `Infantry`) | flat | `UnitSpec.cs:30, 33`, `Unit.cs:281` |
| Perks | +200 supply, +12% damage, +15% health, +8 force, -12% cost, 2 free rerolls; stored in PlayerPrefs | fixed (must be off in ranked) | `Meta.cs:18-51` |

What matters:
- **Nothing on the player's side is geometric.** Income is linear in waves and in time, the force is fixed, cards are finite, research is linear in levels and its price makes it about the square root of money. Against x1.07 a wave compounding, that loses in the end. This is the whole of the boundedness argument, and it holds only while the horde can actually bring its numbers to bear (hole 1).
- **Two terms are large enough to move the end a long way out:**
  1. **Research has no top.** At 270 s a wave it is money that limits it, not time. With half of all income after the army is built going to Weapons (my assumption), the multiplier is about x2.0 at wave 15, x2.7 at 20, x3.8 at 30, x4.7 at 40.
  2. **Blast damage scales with research and with the crowd.** A grenadier's shell does `Power` = 170 x cards x research (`Unit.cs:281, 671`) to every body within 5 m x 1.82 = 9.1 m (`Game.cs:929`), falling to half at the edge, with no limit on bodies hit (`ZombieHorde.cs:557-573`). The denser the crowd the more total damage, and the live cap is exactly what makes the crowd dense. Shells do not hurt the player's own men (`Game.cs:959-979`). Everything else that hits areas (mortar 230, barrel 520, airstrike 420, rocket 320, AC-130) is flat and is noise by wave 20.
- **Flat-damage tools all die out:** an airstrike bomb stops killing an ordinary infected at about wave 13; nests (22 x 1.56 a round) and helicopters do not take research.
- **Force is the hard ceiling** and it is reached early: BALANCE_HARD run C had 140 of 140 at wave 8 on the old economy.

Rough damage per second, perfect uptime, both damage cards and Glass Cannons, near the post, before research (my arithmetic from `UnitSpec.cs:21-30`, `Unit.cs:727-767`): rifleman about 127, machine gunner about 461 a body (up to 4 bodies a round), sniper about 269 a body (6 bodies), grenadier about 1.4 shells a second at about 178 a body a shell. Times the research multiplier for all four.

## 3. Stalls

How a wave ends (`Game.Director.cs:298`): all bodies spawned (`toSpawn == 0`) **and** either awake infected <= max(10, wave total / 14) (257 for a 3,600 wave) or 120 s since the last spawn. Then stragglers hunt the men at x2.2 pace and doze after 25 s with nobody in reach (`ZombieHorde.cs:196, 843-848`; `Game.cs:99`, `Game.Director.cs:261, 277`). If the player never kills the last infected, the wave still ends 120 s after the last spawn. That part is sound, and BALANCE_HARD 4.4 already says so.

| Candidate | Result | Evidence |
|---|---|---|
| Leave stragglers alive | No stall once everything has spawned: 120 s timeout, then they doze | `Game.Director.cs:298` |
| Hold an early wave open | Not possible in waves 1-5: all bodies fit under the cap, so they all spawn in the first minute and the timeout runs | `:289, 298` |
| Hold a wave open from wave 6 | Possible in principle: bodies past the cap spawn only as others die, and there is no timeout while `toSpawn > 0`. It needs the player to survive a full crowd without killing it, which normal play cannot | `:289, 298` |
| **Sleepers fill the cap (hole 1)** | **Open.** Spawning stops while total bodies >= 2,600, sleepers included. Sleepers never attack, never time out, and are refilled to 260 + 25 x wave for free. With about 2,600 asleep no wave body can spawn, `toSpawn` never reaches 0, the wave never ends and nothing attacks: a true deadlock the player can sit in or release a few bodies at a time by killing sleepers. Short of that, any sleeper left alive lowers the crowd the wave can field | `Game.Director.cs:289, 426`; `ZombieHorde.cs:248-258, 845, 1092-1093` |
| Getting to that state | Free part: 25 more a wave (certain). Hoarding part: up to 257 stragglers a wave doze instead of dying when there is no man in the open to hunt (all infantry on roofs, or a helicopter, nest and mortar defence: `UnitNear` skips sheltered and air units, `Game.cs:1060`, `Unit.cs:37`). They doze where they stand, often by the base, and gunfire wakes them again, so I do not know how far a player can push it. **Needs a bench or Editor test** | `ZombieHorde.cs:840-848`, `Game.cs:1574-1586` |
| Safe place: roofs | No. A held door draws the push, door bites are flat 9 against 1,400 hp mending 18 a second, and the post still has to be defended | `ZombieHorde.cs:881-893`, `Game.cs:844-862`; BALANCE_HARD 1.4, 4.4 |
| Safe unit: helicopter | Cannot be bitten; stones still hit (24 x E). Does not save the post. Flat damage | `Game.cs:741-742`; BALANCE_HARD 4.2 |
| Invulnerable set-up: sealed base | No. Structure cells cost 30 in the route and are bitten through; a building cannot be placed where it would wall in the post | `Game.cs:1587-1597`, `Game.Base.cs:309`; BALANCE_HARD 4.4 |
| Repair spam | Not a stall: repairs are instant and allowed mid-wave, but the post costs up to 300-550 a refill and a crowd on it removes that in seconds from about wave 10 | `Game.Build.cs:296-329`, `Game.cs:994` |
| Pause (P), draft screen, tech screen | Freeze the simulation completely (`Update` returns, or time scale 0). No income, no cooldowns, no orders while paused. Unlimited thinking time, nothing else | `Game.cs:390-400, 516, 526, 1643-1645`; `RtsController.cs:349, 395` |
| Hidden or sleeping tab | The project runs in background (`runInBackground: 1`) with a 0.333 s frame cap and at most 6 steps of 0.05 s a frame (`Game.cs:1647-1648`), so a throttled tab runs the same game in slow motion with nobody at the controls. No gain | `ProjectSettings.asset:89`, `TimeManager.asset:7` |
| Kiting | No: the post pulls the horde at cost 0 | `Game.cs:1594`; BALANCE_HARD 4.4 |
| Money pumps | None found. Undo refunds full price only for untouched pieces, salvage 60%, demolish 50%, cancelled research 100% | `Game.Build.cs:106-118, 306-311`, `Game.Base.cs:962-985`, `Game.Research.cs:184-195` |
| Debug and cheat hooks | F9 (jump to wave 100 with +5,000) and F10 (autopilot) are off in the browser (`RtsController.cs:422-426`). But a page opened with `?probe` in the address gets a `Probe` object whose `Begin` gives 20,000 supply, units with 1,000,000 health and a post with 10,000,000 (`Probe.cs:16, 40-46`). That run cannot end. It pays through `Source.Debug`, so a ranked ledger can reject it, but only if ranked checks that row | `Probe.cs` |

One thing I could not settle by reading: the post is excluded from the "cannot be climbed" rule (`ZombieHorde.cs:928`: `tall` is false for `StructType.HQ`), so ordinary infected packed four to a cell beside it start a climb at 0.7 a second each instead of biting. Once on its cells the route has nowhere lower to send them (`MapGrid.FlowNextSpread` returns -1 at a source cell) and the bite branch is not reached, so they appear to stand on the post doing nothing until shoved off. If that is what happens, a denser crowd bites the post less. Brutes never climb and BALANCE_HARD reports the post falling in under 20 s once reached, so it is not a stall, but it is worth one look in the Editor.

## 4. When must the best defence fall? (estimate)

Assumptions, all mine:
- Ranked rules as the code is now, perks off, 168 force, all useful cards taken, the full army standing by wave 12-14 (income by then is about 40,000-50,000 with two Bounty cards and every crate fetched; the army, depots and walls cost about 25,000).
- 270 s a wave including the break. Half of income after 40,000 goes to Infantry Weapons.
- The army is split evenly over four sides (pushes come in pairs from wave 5 and from four sides from wave 6): 42 men a side.
- The test is the brute pack, because it leads each push (`Game.Director.cs:313-321`), cannot be slowed, and breaks walls: 108 brutes a push from wave 14. A machine gunner sees it for about 13 s (29 m at 2.1-2.4 m/s). A barrier line buys roughly 5 s a layer (1,100 hp, blow 75 x 0.49 with both Reinforced Sandbags, several brutes a piece).
- Perfect uptime and targeting. Real play is worse, so these are upper bounds on the defence.

| Wave | Research | Gun line: seconds for 42 gunners to kill one push's brute pack | Grenadiers: seconds for 42 launchers on one spot to kill a brute standing in it | Shortest possible wave (pool / all 168 gunners at 60% uptime) |
|---|---|---|---|---|
| 15 | x2.0 | 13 | 0.5 | 36 s |
| 20 | x2.7 | 24 | 0.8 | 66 s |
| 25 | x3.3 | 43 | 1.5 | 121 s |
| 30 | x3.8 | 76 | 2.6 | 215 s |
| 35 | x4.3 | 131 | 4.5 | 376 s |
| 40 | x4.7 | 225 | 7.7 | 653 s |
| 45 | x5.2 | 373 | 12.8 | 18 min |
| 50 | x5.7 | 607 | 20.8 | 30 min |

- **Single-target armies (rifles, gunners, snipers, nests) must fall at about wave 15-20.** The brute pack outlasts its 13 s in range at wave 15-16; walls and a second line buy a few waves. This matches the plan's intent.
- **A massed grenadier army is the line I cannot bound below wave 30.** On paper a brute standing in the focus of 42 launchers dies in under 3 s until wave 30 and under 13 s until wave 45. Real shells are spread (all launchers aim at the thickest cell, not at the brutes; flight time about 1.1 s; the pack is several blast circles deep), so I put the fall at **wave 30-45**, most likely the low 30s. Spawn-point camping (gates are known a break ahead, a push spawns inside about 12 m) would favour it further.
- **With hole 1 exploited** (wave bodies let in a handful at a time) the gun line's table stops applying, since it never faces a pack. The limit becomes one brute's health against the whole army's fire and the hours a wave takes: wave 60 is about 2.9 billion health, over an hour a wave. I cannot put a number on that; it is a patience limit, not a difficulty limit.
- What the bench has actually shown: skilled bot from a normal start dies in wave 4-5 on 32 of 32 seeds (BALANCE_HARD 4.8); from a wave 6 head start with 5,700 the median is 8, with 2 of 8 seeds alive at wave 10 (4.2); grenadiers at 1 in 4 gave 8.5 (4.2). Nothing has been run past wave 12, with more than about 60 men, or with research above level III.

Confidence: high that single-target lines fall by 20; low on the grenadier number (it could be 25, it could be 45); none on hole 1 until it is tested. The target "no policy reaches wave 25" is **not established**.

## 5. Scoring today

- There is no score. `Meta.Award` gives commendations of `wave x 2 + kills / 500` (`Meta.cs:54-62`), and `bestWave` is kept in PlayerPrefs (`Meta.cs:29, 59`), which is client storage. The end screen shows waves held, kills, men lost, time and the supply ledger (`Hud.Menus.cs:418-430`).
- `wave` is the wave the run died in; "held" is `wave - 1`.
- Can today's numbers be farmed without surviving?
  - Waves: no, a wave only counts by being cleared.
  - Kills: bounded per wave (at most 3,600 wave bodies, the sleepers refilled once a break, a few risen and infested). Sleepers do not refill during a wave. So kills cannot be farmed on an early wave.
  - Supply: time-based income can be farmed in any wave that is held open, but supply is not scored.
- The score GAME_DESIGN 3.17 plans (not built) is `1000 per wave cleared + ... + 50 per crate + 100 per window + kills / 100`. **The crate term is time income**: crates drop every 70-100 s whether or not the wave advances, so any stall is worth about 2,100 points an hour, two waves' worth. If that formula is built, count crates per wave with a cap, or drop the term.
- Same seed, different fights: twists, pushes and drafts are seeded, but spawn positions, runner rolls and hits use `UnityEngine.Random` seeded with a constant and consumed per frame (`Game.cs:131`, `Game.Director.cs:303-334`), so two players on one seed do not get the same crowd. Not my question, but a ranked board should know.
- Fire rate depends on frame time: a gun fires at most once a step and resets its timer (`Unit.cs:727`), and steps are frame time capped at 0.05 s (`Game.cs:1647-1648`). A machine gunner (0.075 s) fires about every 0.083 s at 60 fps, every 0.1 s at 20 fps or at 3x speed on 60 fps, and every 0.1 s in the bench (fixed 1/30 s steps, `Bench.cs:230`). So the bench undercounts gunners and assault troops by about 20% against a 60 fps player, and players on fast machines hit harder than players on phones.

## 6. Proving the bound, and guaranteeing it

### 6.1 What the bench can run today

`HORDE.exe -batchmode -nographics -auto out.txt N -seed S -policy skilled -towave W -maxtime T -twists seeded -tune file` (`Bench.cs:8-24, 85-101`). A run stops when the post falls, at `-maxtime` (default 14,400 s), at `-towave`, or as a **stall when the wave number has not changed for 900 s** (`Bench.cs:250-253`). `-curve file` prints the wave table with no simulation. `-tune` reaches every public static field of `Game` (`Game.x=`), `ZombieHorde` (`Horde.x=`), unit specs, `Works.*`, `Site.*`, `Nest.*`, `Mix.*`, `Sk.*` (`Bench.cs:153-196`). Useful statics: `StartSupply`, `purseBase`, `purseStep`, `CratePay`, `crateMin`, `crateMax`, `bodyCap`, `endless`, `endlessFrom`, `NestForce`, `MortarForce`, `skHead`, `skHeadBudget`, `skHeadBreak`, `skGren`, `skMortar`, `skHeli`, `skRoof`, `skBarrels`, `skSearch`. Not reachable: `HordeCap` (reset in `Awake`), the force cap, research price and time, card choice.

Note the 900 s stall rule will misfire on honest late waves (wave 35 and up need more than 900 s on my numbers), so raise it or key it on kills, not on the wave number.

### 6.2 Runs that need no new code

All: seeds 1-16, web limits, perks off (the bench already skips them), `-twists seeded`, `-towave 60`, `-maxtime 40000`.

1. **Money is not the limit.** `Game.StartSupply=1000000`, policy skilled, normal start. If the bot still dies in wave 4-6, its deaths are about placement, not about balance, and it proves nothing about the bound. (BALANCE_HARD 3.2 already suspects this.)
2. **God head start, gun line.** `Game.skHead=12`, `Game.skHeadBudget=60000`, `Game.skHeadBreak=1800` (two Barracks with Double Bays train about 4 specialists every 16-18 s, so 168 take about 12 minutes; the default break is 300 s), `Game.StartSupply=1000000`. Record wave of death per seed. Repeat with `skHead` 16 and 20.
3. **God head start, grenadiers.** The same with `Game.skGren=1`. This is the line section 4 cannot bound.
4. **God head start, helicopters and mortars.** `Game.skHeli=40`, and `Game.skMortar=40` with `Game.MortarForce=0`, to confirm flat damage dies early.
5. **Sleeper share.** Any of the above, logging `horde.dormant` at each horn (it is already in the ledger's reach: add it to the wave line if it is not there), to see how many wave slots sleepers hold by wave 15, 20, 30.

Pass condition for "bounded": across all lines and seeds no run passes wave M (name M; the plan says 25), and no run ends as "stall" or "time". Report the maximum, not the median.

### 6.3 What a real proof needs (bench-only code)

The bot is the weak link: it dies in wave 4-5 for reasons of its own, so "the bot died" is not "the best defence dies". Two additions would make the proof independent of bot skill:

- **A fortress fixture.** A bench mode that builds a fixed, hand-laid best base (three barrier lines on four sides, 168 force in a chosen mix placed behind them, every card applied, Weapons and Armour at a given level, unlimited supply with repairs every second), jumps to wave N (like `skHead`, without the walk through earlier waves) and plays exactly one wave. Sweep N = 10, 15, 20, 25, 30, 40 and research level 3, 10, 20, 40, for the mixes: gunners, snipers, grenadiers, half and half, 56 helicopters, and grenadiers standing 20 m from the gates. Output per cell: held or fell, seconds, men lost, closest approach. The first N at which every mix falls even at level 40 with unlimited supply is a defensible upper bound.
- **A sleeper-hoard test.** Start wave N with 2,000 and with 2,500 sleepers placed 150 m out and count how many wave bodies are ever alive at once and how long the wave takes. If the wave trickles, hole 1 is confirmed.

Also log, per wave: dormant count at the horn, peak awake, seconds, research level, supply earned from crates and cards. The ledger already has `livePeak` (`Game.cs:1694`).

### 6.4 Changes that would guarantee the bound

None of these alters waves 1-8 as tuned. In order of value:

1. **Sleepers must not eat the wave's slots** (closes hole 1). In `Game.Director.cs:426` stop the goal rising past wave 8 (`cityGoal + Mathf.Min(wave, 8) * 25`), and in `ZombieHorde.Doze` remove a dozing straggler that is out of sight once sleepers are over the goal (or simply do not count sleepers above the goal against the cap at `:289`). At wave 8 the goal is 460, as now.
2. **A wave clock** (closes hole 2 and bounds run time). Simplest form: the next horn sounds at most X seconds after the last one whether or not the wave is cleared, with the unspawned remainder added to the new wave's pushes. BALANCE_HARD 2.7 already treats waves over 240 s as a fault, so X = 360 s leaves waves 1-8 untouched. With it wave w begins by 45 + 390 (w - 1) s at the latest, time income per wave is capped, and a slow defence drowns instead of stalling. Softer form: after 300 s of a wave everything alive is enraged (the screamer effect, `ZombieHorde.cs:976`) and bites x1.25 more every 30 s.
3. **Give Weapons and Armour research a top level, or a geometric price** (`Game.Research.cs:77-89, 109`). With a top (say level X, +92%) every player term is a constant, so the maximum damage per second is a constant and the geometric health must pass it. Without one the bound depends on an income model. Players reach level III-V in runs today, so a top at X changes nothing in waves 1-8.
4. **Make the endless step accelerate** (`Game.Director.cs:65-67`): keep x1.07 to wave 12, then add 0.01 to the rate each wave (x1.08 at 13, x1.09 at 14, ...). Health against today: wave 15 x1.06, wave 20 x1.39, wave 25 x2.26, wave 30 x4.5 (a brute has 473,000 at wave 30 against 104,000). A rate that itself rises beats any polynomial and any fixed exponential a later card might add, so the proof no longer depends on auditing every new card. Waves 1-12 are identical. This is the cheapest way to pull the grenadier line's fall from the 30s to the mid 20s.
5. **Bound blast damage per shell** if 6.2 run 3 confirms the grenadier line: a cap on bodies hurt per shell (as the flamer's cone has, `ZombieHorde.cs:686-690`), or blast damage that does not take the research multiplier.
6. **Cap the time income** if no wave clock is added: crates only while fewer than N are uncollected and none after 240 s of a wave; Salvage Crews paid per wave cleared instead of per second.

For ranked specifically: refuse a run whose ledger has a `Debug` row, ship ranked builds without `Probe`, and turn perks off (`Meta.Apply`, `Meta.FreeRerolls`), as GAME_DESIGN 3.17 already says.

## Side findings (doc and code disagree)

- Spitter share is not capped at 5% after the weight (`Game.Director.cs:330` multiplies the capped value by sqrt(W)); BALANCE_HARD P1 and the comment at `:100` say 5%. Real share: 8.8% at wave 20, 12% at 30. It makes late waves harder, which helps the bound, but BALANCE_HARD 2.9 calls spitters "the sharpest new knob".
- The brute's blow on works (75) is not scaled by wave or by the endless step (`ZombieHorde.cs:938`), while ordinary bites are; from wave 24 an ordinary infected hits a wall harder than a brute. BALANCE_HARD P2 says bites grow.
- `TotalWaves = 8` (`Game.cs:22`) is dead: nothing reads it.
- The repair button on the post says "1 supply for 8 health" (`Hud.Works.cs:274`) but the post is priced by the other rule (at most 300 for 4,000, `Game.Build.cs:299-301`).
- The Last Stand card counts units, not force (`Unit.cs:281`: `game.units.Count <= 10`), so ten helicopters, or ten men beside 79 crewed nests, fight at x2.
