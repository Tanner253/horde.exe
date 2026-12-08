# HORDE.EXE - Making it hard

Status: findings, no balance change yet. The owner plays the live build (base building B1-B5, the old wave curve) and says "the game seems too easy...". This file is the brief for the designer who makes it hard. Section 1 says why it is easy, with the numbers; later sections will hold the plan and its bench checks.

## 1. Why it is easy

### 1.1 How this was found

- Tree: commit `4da5d66` (bench autopilot under the building rules, every balance value the live one: 500 starting supply, the wave table 400 / 750 / 1,250 / 2,000 / 2,900 / 4,000 / 5,300 / 6,800 then +900, plain health 30 + 5w + 0.4w^2, 45 s to the first wave, 30 s breaks, Command Post trains at the Barracks' pace).
- Play: the Editor, seed 1, with the browser's limits switched on by hand (`Game.web`, at most 2,600 infected alive at once, 260 sleepers), no meta perks (all ranks 0), no opening film. Every order went through the calls a player's clicks make (`TrainAt`, `PlaceSite`, `TryPlace`, `BuildAddon`, `StartResearch`, `MoveTo`, `OrderGarrison`, `CallAirstrike`, `CallGunship`, `TakeOffer`), issued between short slices of play, with the game paused while deciding at the start of a break. A temporary recorder logged each wave: men lost, damage to buildings, how near the horde came, supply at each end of the wave, and seconds with nothing in reach of any man ("dead time").
- Fidelity: runs A and B were played at 3x on a busy machine, where the Editor's frames were uneven (sim steps of 0.05 to 0.8 s). A gun fires at most once a frame, so long steps cost riflemen (0.13 s between shots) and MG nests (0.1 s) a quarter to half of their fire. Those runs understate the defence: the real game at 60 fps is easier than they show. Run C used fixed steps (0.05 to 0.1 s).
- Bot: the bench player built from the same tree, `-policy build` and `-policy post`, seeds 1-4, web limits (`b6/out/R0.sum`). Unit trials: `-bench` (equal supply of each kind against the same rising horde, `b6/out/trials2/bench.csv`).

Three approaches, all on seed 1 (wave 1 north; wave 2 east; wave 3 east then north; wave 4 fog, east then north; wave 5 bloaters; wave 6 east, west, north; wave 7 the dead rise; wave 8 the tide, 10,200 bodies):

- A, "wall and riflemen": riflemen from the post and one Barracks, then Machine Gunners; a straight sandbag line 18 m north of the post, later short side walls; 2 MG nests, 2 more on the flanks at wave 5; depots as the force filled; one Weapons level; airstrikes and a gunship from wave 5. Played sloppily: it opened by putting all 8 starting riflemen on a roof (lost, see 1.4), and banked 1,000 to 2,600 for most of the run because depots came late.
- B, "the NEXT line, mixed army, no walls": the NEXT order (Barracks, Assault, Depot, Annex, Armory, Weapons, Comms, second Barracks with a Double Bay, Motor Pool), a mixed army (riflemen, assault, gunners, grenadiers, medics), the whole army moved as an arc in front of the post facing wherever the awake horde was thickest, truck on every crate, airstrikes.
- C, "the NEXT line and walls": B's build order, with A's sandbag walls (north from the start, east after wave 1, west after wave 2, south after wave 4; 56 bags in all) and the army in a block inside them. It meant to add an MG nest a wave but never had 240 spare, so it built none.

### 1.2 What happened, wave by wave

Run A (wall and riflemen):

| Wave | Bodies | Men lost | Your buildings bitten | Nearest the horde came to the post | Supply at start -> end of wave | Earned in the wave | Notes |
|---|---|---|---|---|---|---|---|
| 1 | 400 | 8 | 0 | 27 m | 175 -> 1,048 | 1,373 (500 of it the start) | all 8 lost on a roof (1.4); a crate +250 and the roof's search +130 |
| 2 | 750 | 0 | 1,251 hp, Depot lost | 4 m | 1,018 -> 1,076 | 911 | came from the east, round the end of the wall |
| 3 | 1,250 | 0 | 0 | 9 m | 1,372 -> 2,143 | 1,067 | 18 riflemen and a truck, force full at 20, nothing to spend on |
| 4 | 2,000 | 1 | 3,281 hp, Armory and a Depot lost | 3 m | 1,087 -> 1,671 | 1,288 | buildings outside the wall bitten from the flanks |
| 5 | 2,900 | 0 | 1,691 hp | 5 m | 1,983 -> 831 | 1,661 | first airstrike and gunship |
| 6 | 4,000 | 1 | 6,392 hp, a Depot lost | 9 m | 747 -> 1,431 | 2,300 | 2,600 alive at once (the cap) |
| 7 | 5,300 | 0 | 0 | 16 m | 1,190 -> 1,120 | 1,889 | |
| 8 | 10,200 (tide) | 8 | 0 | 20 m | 787 -> 2,771 | 4,468 | 279 s long, the cap held all of it to 2,600 alive |
| 9 | | | | | 2,357 at the horn, 2,854 mid-wave | | 86 men (53 riflemen, 33 gunners), stopped here |

18 men lost in eight waves, 8 of them to the opening roof and 8 at the tail of the tide; from wave 2 to wave 7 the line lost 2 men, and the supply at the end of every break was 750 to 2,350 (average banked through the breaks: 900 to 2,600). Totals at wave 9: in 15,708 (kills 10,934, strays 1,164, wave bonus 1,020, crates 1,750, loot 130, start 500, refunds 210); out 12,854 (troops 6,505, buildings 2,300, air support 2,250, fortifications 1,324, research 475). Eight draft cards; Weapons I only.

Run B (the NEXT line, no walls):

| Wave | Men lost | Buildings bitten | Nearest to the post | Supply start -> end | Earned | Notes |
|---|---|---|---|---|---|---|
| 1 | 0 | 0 | 27 m | 40 -> 131 | 1,226 | |
| 2 | 9 | 113 hp | 11 m | 96 -> 204 | 943 | the arc was turning to face the east push when it arrived |
| 3 | 1 | 2,120 hp | 12 m | 97 -> 124 | 1,160 | |
| 4 | 6 | 5,135 hp, a Barracks and two Depots lost | 3 m | 59 -> 189 | 1,095 | |
| 5 | 4 | 489 hp | 18 m | 13 -> 199 | 1,305 | |
| 6 | 64 | everything | 3 m | 98 -> fell | | 48 men at the horn, 6 alive 90 s later; three pushes (east, west, north) came at an army standing in the open |

Supply never rested above 200 in B: every building is a tax on the army. B had 48 men at wave 6 against A's 44, but no walls; it was eaten in under two minutes.

Run C (the NEXT line and walls): 1.7.

### 1.3 The gap between the bot and a human

| Seed 1 | Wave reached | |
|---|---|---|
| Bench bot, `-policy build` | dies in wave 4 (468 s) | seeds 1-4: 4, 4, 4, 8 |
| Bench bot, `-policy post` | dies in wave 4 (455 s) | seeds 1-4: 4, 4, 4, 6 |
| Human, NEXT order, no walls (B) | dies in wave 6 | |
| Human, walls and riflemen (A), sloppy | comfortable at wave 9: 2 men lost in waves 2 to 7, 86 men and 2,357 banked at the wave 9 horn | |
| Human, NEXT order and walls (C) | comfortable at wave 9: 10 men lost in waves 1 to 8 (5 in wave 1), 139 men | |

The bot is not a model of a human, and it fails for reasons a human never has:
- It never fetches a crate (the truck stands by the post) and never searches a building: 250 every 60 to 90 s left on the street, 11% of A's income.
- It lays sandbags and nests only once "manned" (force at least the smaller of limit - 4 and 14 + 7 x wave), which under the force limit it rarely is: in seed 1 it had no wall at all.
- It spreads its men in a ring round the whole base in eight sectors, so each push meets an eighth of the army in the open.
- It spends first on buildings in the NEXT order (2,325 by wave 6 in B's version of the same order), so its army is 18 to 28 men when a human's is 30 to 45.
- It takes draft cards at random.
So the bot's wave is a floor, not a forecast. Balancing until the bot reaches wave 20 would hand a human a walk to wave 30; tuning must be measured against a human-like policy (1.6 lists what that policy does).

### 1.4 What does threaten

- A held roof draws the whole push to its door. Infected route to the nearest target; a held building's door costs 20 in their route map against 0 for a man in the open and 30 for one of your buildings, so a roof next to the approach is where the push goes. The door has 1,400 hp and mends at 18 a second; everyone standing on the door cell beats it (9 a blow, about 10 a second each), and a crowd packs several there at once. Run A put the 8 starting riflemen on the 16 m building beside the north road for wave 1: the door went and all 8 died in the street. Roofs are a trap with a small garrison, not the dominant strategy; only spitters (2% of a wave from wave 3, 6.4 a stone) touch men on a roof while the door holds.
- An army in the open is eaten. Once a crowd reaches men, each infected does 12 x (1 + 0.04 x wave) a blow (about 16 a second at wave 6) and a rifleman has 100 hp; there is no wall to stop them reaching the second rank. Run B lost 9 men in wave 2 turning to face a push and 64 in wave 6 in under two minutes.
- Buildings outside the wall. They are route targets (cost 30) and the horde comes round the end of a wall to them: A lost a Depot in wave 2, an Armory and a Depot in wave 4, a Depot in wave 6; B lost a Barracks and two Depots in wave 4. A lost Depot drops the force limit at once.
- New sides opening: east at wave 2, west at wave 3, south at wave 6. Every loss in A and B came from a side the defence was not facing.
- Spending on the tree early. Every 150 on a building is four riflemen not in the line; C lost 5 men in wave 1 and B was always broke.

Nothing else did: brutes (2.6% to 3.5%), bloaters, screamers, armoured, runners (11% to 20%), fog, night and the tide were all absorbed by a wall and a block of riflemen. No twist on seed 1 changed what A did.

### 1.5 Dominant strategies and slack

Each with the evidence. The first five carry most of it.

1. **Riflemen behind sandbags is the whole game to wave 9 and past.** A rifleman costs 35, takes 9 s and one place in the force, and does about 54 damage a second near the base (17 a hit, 88% hits, 0.13 s between shots with a short pause every fourth, 24 rounds, a 1.8 s reload cut to 1.2 within 18 m of the post). An ordinary infected has 35 hp at wave 1, 74 at wave 6, 120 at wave 10: 3, 5 and 8 hits. A walker (2.0 to 2.5 m/s) crosses a rifle's 25 m in about 11 s, so each rifleman stops about 7 walkers per lane at wave 6 before they arrive. In A, 18 riflemen and a 19-bag line held wave 3 (1,250 bodies) with no losses and nothing but sandbags damaged, and wave 7 (5,300) ended with nobody lost and nothing bitten. The unit trials agree: riflemen 133 to 138 kills per 100 supply, as good as anything on foot except the flamer (182 to 206); gunners 126 to 151, assault 116 to 118, snipers 62 to 97, grenadiers 68 to 71.

2. **Sandbags are almost free hit points.** 12 supply for 340 hp (and 12 more for 2.4 times that), placed anywhere from the first second, no prerequisite. A bite does 9; a 340 hp bag takes 38 bites, and it is being chewed inside the riflemen's 25 m while they fire. The crowd climbs only where four or more are packed in a cell, with a chance of 0.7 a second each. A 38 m line is 228 supply, the price of six riflemen. Fortifications in A cost 1,324 over eight waves (8% of what came in), and lost between 0 and 3,917 hp a wave, mended for nothing by putting the bags back.

3. **The MG nest outguns everything for its price.** 30 damage every 0.1 s that never misses and never reloads: 300 a second, for 190 supply, no place in the force, no training time, no prerequisite, 700 hp. Twin guns (150) doubles it; the Heavy Barrels card (common, taken twice in A) multiplies it by 1.5 each time: 1,350 a second for 340 supply and two cards, which is 25 riflemen. The trials: 4 nests 152 kills per 100 supply, 289 per nest. The infected route to men (cost 0) before your works (30), so a nest behind sandbags with men beside it is rarely bitten.

4. **Income grows with the horde; nothing that defends gets dearer.** Kill pay is one supply a kill at wave 1, thinning to one in 3.5 by wave 8, so a wave pays 400 at wave 1, 1,436 at wave 6, 2,457 at wave 10 in kills alone, plus a bonus of 60 + 15 x wave. A rifleman stays 35 and a sandbag 12. Men behind a wall do not die, so every wave's pay is added to an army that keeps everything it had: A's force at the ends of waves 2 to 8 was 20, 20, 28, 32, 46, 66 and 80 (the limit, not the money, held it back) while it lost 10 men. On top of that a supply drop lands every 60 to 90 s from wave 1 (+250 each), and the starting truck fetches it with no risk: 1,750 by wave 8 in A, 11% of all income, more than the wave bonuses (1,020).

5. **The live cap flattens the curve from wave 6.** On the web, no more than 2,600 infected are alive at once. Wave 6 (4,000) already fills it, and every wave after only runs longer: A's wave 8 (10,200 with the tide) took 279 s and never came nearer than 20 m to the post, against 9 m in wave 6. The damage a second the defence needs stops rising with the wave size; only health (+12% to +13% a wave around wave 8 to 10) keeps growing, slower than the army does. GAME_DESIGN's "past the cap a wave gets meaner, not longer" is not built.

6. **Everything is announced and far away.** The red gate marks show where the next wave comes from for the whole break; a toast and a voice give 10 s warning of each push; pushes start 125 to 165 m out and walk 40 to 60 s to the line; a wave pours in over 6 to 26 s per push, 14 to 22 s apart. A static block facing the right side with a wall in front is never surprised. In waves 1 and 2, 17 to 19 s of each wave passed with nothing in reach of any man.

7. **Money piles up.** The run starts with 500 and wave 1 pays 1,226 to 1,373 more. In A the supply at each horn was 1,018, 1,372, 1,087, 1,983, 747, 1,190, 787 and 2,357: a turtle is never short, it is capped by the force limit (8 more a Depot, 100 each) and by training (one man at a time per building, 9 s each at the post). The owner's own words fit: "the player is starting with too much money".

8. **The draft adds power every wave for free.** Eight cards by wave 9 in A; damage cards multiply (Match Ammunition x1.4 twice, Glass Cannons x1.6, Heavy Barrels x1.5 twice for nests and the post's gun), and Overwatch (+50% roof damage), Penetrators and High Explosive stack with research. Nothing in the horde's curve answers them.

9. **Air support pays for itself.** An airstrike is 150 and rearms in 40 s: 8 bombs of 420 damage in 9.5 m spread along about 45 m, which kills every ordinary infected up to wave 25 and leaves fire behind. At wave 5, where 2.4 kills pay 1 supply, 360 kills pay the strike back. A called 2,250 of support by wave 9 and still banked 2,354. The gunship (350, 75 s) and the AC-130 (500, 150 s) were not tested in play.

10. **Air units cannot be touched.** The light helicopter is attacked only by spitters' stones (24 if a stone finds it, and it usually moves away): in the trials it made 284 to 311 kills per 100 supply, twice anything on foot, and lost nothing. Not reached in play (it needs Motor Pool, Helipad, 340 and 35 s each), but it is the late-game version of the nest.

11. **Meta perks can be worth a whole wave.** Between runs, commendations buy +100 supply at the start (4 ranks: 900 instead of 500), +5% damage (4: +20%), +8% health (3: +24%), +4 force (4: +16), -4% recruit cost (3: -12%) and free rerolls. A run to wave 8 earns about 65 (2 a wave, 1 for every 500 killed: A had killed about 26,000), and every rank of every perk costs 507 in all, so eight good runs buy the lot. The Editor here had none; the owner's browser may have all of them. Ranked play needs them off (GAME_DESIGN 3.1, 3.17).

12. **Most of the tree is optional.** A won with the post, one Barracks with a Tech Annex, depots, sandbags and nests, and one Weapons level; B, which built what the NEXT line asks without walls, died at wave 6, and C, which built it with walls, was no safer than A, only poorer early. The buildings cost (2,325 by wave 6 in B), they stand outside the wall and get bitten, and the troops they unlock are not better per supply than riflemen (gunner about 1x, flamer 1.4x, assault 0.85x, sniper and grenadier 0.5 to 0.7x in the trials). For a player who has found the wall, the base-building half of the game is not needed.

What was looked for and is not a source of ease: roof garrisons (1.4: the door falls); doors that never break (they do, and a held building's door is where the horde goes); the horde ignoring targets (it routes to men first, then held doors, then your works, all within 6 m of each other in route cost, and it does go round a wall's end); pathing into a single kill zone (pushes come from up to four sides from wave 6 and pick a new road each wave, but a sandbag box covers all four).

### 1.6 What a human-like bench policy needs

For the next tuning pass the bench must play like A, or every number will be soft:
- fetch every crate with the truck, search the nearest buildings with a man or two (not a full garrison);
- sandbags from the first second across the gate side, then the sides as they open, put back every break; one or two MG nests by wave 2, then more with the money left;
- the army in one block inside the wall, facing the side the gates show, moved only between pushes;
- depots before the force fills; the post and one Barracks training all the time; buildings inside the wall or behind the post;
- airstrike on the thickest crowd whenever it is ready and the money is there;
- draft cards by a fixed order of value (damage, Heavy Barrels, reload, pierce, force).
Success check for that policy: it should match A on seed 1 (no losses waves 3 to 7, reaches wave 9 with 80+ men).

### 1.7 Run C: the NEXT line and walls

| Wave | Men lost | Buildings bitten | Nearest to the post | Supply start -> end | Earned | Force at the end |
|---|---|---|---|---|---|---|
| 1 | 5 | 0 | 12 m | 500 -> 101 | 1,224 | 14 / 28 |
| 2 | 1 | 3,132 hp, Comms Tower lost (outside the east wall, not yet built) | 5 m | 261 -> 404 | 1,348 | 22 / 28 |
| 3 | 1 | 1,012 hp | 21 m | 28 -> 144 | 1,120 | 30 / 36 |
| 4 | 0 | 563 hp | 13 m | 74 -> 247 | 1,053 | 34 / 44 |
| 5 | 1 | 855 hp | 21 m | 12 -> 186 | 1,332 | 52 / 60 |
| 6 | 0 | 2,104 hp | 22 m | 77 -> 186 | 1,588 | 73 / 76 |
| 7 | 0 | 3,626 hp | 25 m | 25 -> 301 | 1,891 | 96 / 96 |
| 8 (tide, 10,200) | 2 | 5,957 hp | 29 m | 102 -> 344 | 4,345 | 140 / 140 |

The same build that killed B at wave 6, with a wall round it, lost 10 men in eight waves, 5 of them in wave 1 while the wall was nine bags long. It had no MG nest and spent everything as it came (4,250 on buildings, 1,300 on research, 7,045 on troops, 672 on sandbags, 750 on air support) and reached the force limit's ceiling (120 from depots, +20 from a card) during the tide, with 105 riflemen, 13 gunners, 11 medics, 7 grenadiers and 3 snipers. The horde never came nearer than 21 m to the post after wave 2, and lost buildings were the only damage. Weapons III, Armour II. Waves 6 to 8 were the easiest of the run.

So walls are the switch between "dies at wave 6" (B) and "never in danger" (A, C), whatever is built behind them. Following the NEXT line is not a mistake once the wall is up; it only slows the force down early.

### 1.8 In short

- The defence's power grows with what it has already earned, and nothing it buys gets dearer or dies behind a wall; the horde's per-second pressure stops growing at the 2,600 cap (wave 6) and its health grows about 12% a wave.
- Twelve supply of sandbag does what a rifleman does for a second's worth of the crowd, and an MG nest does the work of 6 to 25 riflemen; neither needs a building, a place in the force or a minute of training.
- Every threat in the game is a positional one (a door, a flank, a building outside the wall, men caught in the open), and a block of men in a sandbag box facing the gate marks answers all of them by wave 3.
- The bench bot is far below a human: it dies at wave 4 on seed 1, where a careful human is in no danger at wave 9 with 86 to 140 men. Any balance target must be set by a human-like policy (1.6), not by this bot.
