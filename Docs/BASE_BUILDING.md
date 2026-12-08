# HORDE.EXE - Base building and production

Status: replaces the landmark, district, outpost and Arsenal parts of GAME_DESIGN.md (sections 3.2-3.6 and the M2-M6 build steps that depend on them). Everything else in GAME_DESIGN.md (ledger, seed, crates, threat budget, push roles, Reckoning, checkpoint) still stands, with one exception written in 3.7 below: kill pay stays as the code has it today.

Revision note: this version was checked by walking waves 0-12 against the real code (section 7). Changes from the first draft are marked "Changed:" with the reason, so they can be argued with.

## 1. The idea in one paragraph

You start with a command post in a park and a handful of riflemen. Everything else you get by building it, the way StarCraft 2 works: a Barracks lets you train more kinds of soldiers, an Armory unlocks heavier weapons and upgrades, a Motor Pool makes trucks, a Helipad makes helicopters, a Comms Tower brings air support. Each production building takes one add-on: a **Tech Annex** that unlocks its advanced units, or a **Double Bay** that trains two at a time. You build on any open ground near your base. The home park holds the first handful of buildings; to grow past that you blow up the city blocks around you and build on the cleared lots. Every building you demolish is a rooftop you can no longer stand on and a hole in the street wall the horde can now walk through, so space and defence pull against each other. The horde attacks what you build.

## 2. Why this plays well

- **Every unit type has a reason to exist and a price to unlock it.** Today you can buy anything from wave 1, so nobody buys anything but the best value. With a tech tree, which path you take first is a real decision (trucks early, or shotgunners and grenades, or air support).
- **Small start, visible growth.** You begin with 8 riflemen and a truck and train one man at a time. Your base visibly grows wave by wave, which is the satisfying part of an RTS.
- **Space is a resource.** Room to build costs you charges and costs you buildings you could have garrisoned. Players who plan their layout (walls of depots, buildings shielding the post) do better.
- **The base is a target.** Pushes chew through buildings in their way. Losing a Barracks mid-wave hurts; walling it in is strategy.
- **SC2 players already know it.** Add-on choice, supply depots, rally points, queues, cancel for a refund.
- **The game always says what to build next and why.** A one-line NEXT goal (4.9) walks a new player up the tree, so nobody stares at a menu of buildings wondering what they are for.

## 3. Rules

### 3.1 Placing a building
- Open the **BUILD** menu (button bottom right, key B). Cards show name, cost, build time and one line saying what it gives you in plain words ("Trains Assault troopers and Medics"). A locked card is dimmed and says what it needs ("Needs Barracks"); tapping it shows that requirement in the tech tree.
- Pick a card: a ghost of the building follows the cursor, snapped to the 2 m grid, its cells green where it can go and red where it cannot. An arrow on the ghost shows the door, where new units come out. R or a rotate button turns it 90 degrees. Click to place (touch: tap to drop the ghost, drag to adjust, then the check button; X cancels). Shift-click places another of the same; on touch the Depot ghost stays armed after a placement until X, since depots are bought in runs.
- **Legal ground:** every footprint cell open (road, pavement, park, lot or cleared lot; no city building, structure, wrecked car or water), inside the map margin, and **in reach**. No awake infected inside the footprint. Your own men standing in the footprint step out of the way by themselves. The reason for a red ghost is written under it ("Blocked by a building: demolish it to build here", "Too far from your base", "Infected in the way", "Would wall in your post").
- **In reach** (Changed: was "in sight"). The code has no per-unit sight or fog of war to test against, so the rule is distance: within 40 m of the Command Post or of any finished building of yours, or within 25 m of one of your ground units, and never more than 110 m from the Command Post. The 110 m limit keeps buildings out of the ring where pushes spawn (125-165 m), where a building would sit on top of a spawn point. Reach is drawn as a faint outline on the ground while a ghost is up.
- **Would wall in your post:** a placement is refused if it leaves no walking route from the Command Post to the new building's door. One path search when the ghost settles, not every frame.
- **Building it:** supply is paid when placed. The building rises over its build time (scaffold rising out of the ground, dust, a progress bar over it). It has a quarter of its health while building. Cancel in the first 5 seconds refunds everything (a misplaced tap on a phone should cost nothing); after that 75%.
- Buildings are solid: troops and infected path round them, and the horde attacks one that blocks its way, like sandbags. Infected do not climb over them (they climb sandbags today), and they do not block your own men's fire (sandbags do not either).
- **Health and repair** (Changed: the first draft gave no health at all). Depot 1200, Comms Tower 1200, Barracks 2000, Armory 2000, Helipad 2000, Motor Pool 2500; an add-on shares its parent's health bar. Bites do half damage to these buildings. Reason: an ordinary infected hits a structure for 9 about once a second and a brute for 60, so thirty of them at a wall do about 300 a second; at half damage a Barracks stands about 13 seconds under a full crowd and several minutes against stragglers, which is long enough to answer the "Building under attack" call. REPAIR on the command card mends it between or during waves for 1 supply per 8 health (the existing repair sink).
- **Losing a building:** men in its queue are refunded in full. Research in progress there is refunded in full; finished research is kept. Anything it unlocked locks again until it is rebuilt, and the lock text says so ("Needs Armory - yours was destroyed"). Losing a Depot lowers the force limit; men you already have stay, but nothing trains until you are back under it.
- **Selling your own building:** DEMOLISH on a finished building of yours returns 50% and frees the ground at once.
- At most 30 buildings stand at once (depots included). Reason: every building cell is a target cell for the horde's route map, and phones should not carry more.

### 3.2 Clearing land
- Any city building can be demolished (select it, DEMOLISH, confirm). Price by size: 60 + 0.06 x floor area. City buildings come in three sizes, so the prices are about 85 (20 x 20 m), 110 (20 x 44 m) and 175 (a whole 44 x 44 m block). The charges and collapse already exist.
- **The first charge of a run is free**, and the coach points at a house beside the park when it is time (4.9), so every player sees a building come down and learns what it is for.
- **A demolished building becomes a cleared lot: open ground.** Changed: today the rubble stays solid (the cells remain walls and only a forward base can stand there). The collapse must now open the cells, drop the building from the grid, replace the tall rubble heap with a flat scatter of debris, and rebuild the horde's route map. This is a real rule, not only a code note: a cleared lot is also a new way through for the horde and for your trucks.
- A building's loot, if not yet searched, is half recovered as salvage when it comes down. Infected inside it die.
- **Brakes, so charges are land and not a cheap bomb** (Changed: at 85 supply a demolition was a better weapon than a 150 airstrike, because today's collapse kills everything within the building's radius plus 10 m):
  - A ground unit of yours must be within 30 m, and no awake infected within 15 m of the building, when the charges are set ("Too many infected close by to set charges").
  - The fuse is 10 seconds, shown as a countdown ring on the building.
  - The collapse kills infected inside the footprint and within 4 m of it. It still hurts your own men that close; the confirm draws that ring on the ground.
  - Your own production buildings and depots are not damaged by your own charges (today the collapse destroys every structure nearby, which would flatten the Barracks next to the house you are clearing). Sandbags, wire and nests inside the ring are still lost, and the confirm says how many.
- Trees in the park can be built over (they are cleared when the footprint goes down). Wrecked cars cannot; pick another spot.

### 3.3 The buildings

Footprints are in 2 m cells and **include the pad for the add-on** where a building can take one.

| Building | Footprint | Cost | Build time | Needs | What it does |
|---|---|---|---|---|---|
| Command Post | (exists) | - | - | - | Trains Riflemen. Force +20. Losing it ends the run, as now. |
| Depot | 4x4 | 100 | 20 s | - | Force +8. Low and solid: good wall piece. |
| Barracks | 10x6 (7x6 plus a 3x3 pad) | 150 | 35 s | - | Trains Rifleman, Assault, Medic. Takes one add-on. |
| Armory | 6x6 | 175 | 40 s | Barracks | Research: weapon and armour levels, special rounds. Unlocks Grenadier and Flamer at a Barracks with a Tech Annex. Unlocks Mortar pits. |
| Comms Tower | 4x4 | 150 | 30 s | Barracks | Unlocks the Airstrike call. Research: Gunship support, then AC-130 support (needs a Helipad). |
| Motor Pool | 11x7 (8x7 plus a 3x3 pad) | 225 | 45 s | Armory | Trains Gun Trucks. Takes one add-on. |
| Helipad | 7x7 | 250 | 45 s | Motor Pool | Trains Light Helicopters. |

Changed: the add-on pad is part of the footprint. The first draft built the add-on "against the right side", which has a dead end: the player fills that ground with a Depot or sandbags and then cannot add the Annex, with no obvious reason. With the pad reserved from the start the add-on always fits, the ghost shows where it will go, and rotation is unambiguous. The pad is walkable until an add-on stands on it.

Changed: Command Post gives Force +20, not +10. The run starts with 8 riflemen and a truck (that is what the code and the opening film spawn), which is 10 force. At a limit of 10 the first thing the game would say to a new player is "Force limit reached", with 500 supply in hand and a coach telling them to train someone.

Add-ons (3x3, on the building's pad; one per building):

| Add-on | Cost | Build time | Effect |
|---|---|---|---|
| Tech Annex | 100 | 25 s | Barracks: Breacher (shotgun), Machine Gunner, Sniper; plus Grenadier and Flamer once an Armory stands. Motor Pool: research Armour Plating and Twin Gun for trucks. |
| Double Bay | 75 | 20 s | The building trains two at once: every order produces two of that unit in the same time (for two prices). If you can only pay for one, or only one force slot is free, it trains one. |

Changed: Double Bay 75 (was 125). At 125 it cost nearly as much as a second Barracks (150), which also gives a second queue and survives the loss of the first; nobody would buy the add-on. At 75 it is the cheap, compact way to double output and the second Barracks is the safe, roomy way.

- The building keeps training its basic units while the add-on is going up.
- SWAP on the add-on replaces it with the other kind for that kind's price and build time. Advanced units already trained stay; queued ones that are no longer allowed are refunded.
- Two Barracks, one with each add-on, is the owner's example in full: the Annex one unlocks shotgunners, the Double Bay one turns each Assault order into two men.

Fortifications stay as they are (sandbags, wire, barrier, barrels, MG nest). Mortar pit needs an Armory. The Forward base is replaced by the Depot plus production anywhere in reach. Securing a building for income (the old "depot") is removed with the outposts; the name Depot now only means the force building.

### 3.4 Training
- Units are trained **one man at a time** (two with a Double Bay), from the building, out of its door, to its rally point. If the door is blocked they come out at the nearest open cell beside the building. A Motor Pool cannot be placed unless the two cells in front of its door are open (a truck is 4 m wide).
- Each building has a queue of 5. A progress ring shows on the building and on its button. Supply is paid when the order is queued.
- **Cancel:** click or tap a slot in the queue to cancel it for a full refund. Escape cancels the last one.
- **Keep training (QOL, matters most on phones):** long-press or right-click a train button to turn on a loop mark. The building then requeues that unit whenever its queue is empty, supply allows and the force limit allows. Tap again to turn it off. This is what stops a touch player having to revisit every building every 10 seconds. Changed: a long press on a phone shows what a button is everywhere else in the game, so on touch the loop is the REPEAT button on the card's top row (it repeats the last troop ordered there, for every building picked); a mouse also right-clicks a train button. The mark is REPEAT on the button.
- Shift-click a train button fills the queue with it.
- Per-man price and time (squads are gone; a squad of four riflemen used to cost 120):

| Unit | From | Price | Time | Force |
|---|---|---|---|---|
| Rifleman | Command Post, Barracks | 35 | 9 s | 1 |
| Assault | Barracks | 45 | 10 s | 1 |
| Medic | Barracks | 60 | 14 s | 1 |
| Breacher (shotgun) | Barracks + Tech Annex | 75 | 14 s | 1 |
| Machine Gunner | Barracks + Tech Annex | 120 | 18 s | 1 |
| Sniper | Barracks + Tech Annex | 95 | 18 s | 1 |
| Grenadier | Barracks + Tech Annex + Armory | 110 | 16 s | 1 |
| Flamer | Barracks + Tech Annex + Armory | 130 | 18 s | 1 |
| Gun Truck | Motor Pool | 280 | 30 s | 2 |
| Light Helicopter | Helipad | 340 | 35 s | 3 |

Changed: trucks take 2 force and helicopters 3 (was 1 each, because the code counts heads). At 1 each the best army at the limit is nothing but helicopters. The force a unit takes is written on its button.

- **Squads:** a man joins the newest squad of his type from that building until it is full (4 riflemen, 3 assault, 2 breachers, 2 snipers; the sizes in UnitSpec), then starts a new one. Box-select and F-select still work as now.
- Force limit is checked when an order is queued (a queued man holds his slot).
- **Force limit:** 20 from the post, +8 per Depot, plus the force cards, to at most 120 from buildings (13 depots). Today's flat 60 goes. Reaching 60 takes 5 depots (500 supply), 100 takes 10 (1000).

### 3.5 Research (Armory unless stated)

| Research | Cost | Time | Effect |
|---|---|---|---|
| Infantry Weapons I / II / III | 100 / 175 / 250 | 40 / 55 / 70 s | +12% infantry damage per level |
| Infantry Weapons IV and up | 350, then +100 each | 80 s | +8% infantry damage per level, no top level |
| Body Armour I / II / III | 100 / 175 / 250 | 40 / 55 / 70 s | +12% infantry health per level |
| Body Armour IV and up | 350, then +100 each | 80 s | +8% infantry health per level, no top level |
| Incendiary Rounds | 200 | 50 s | Rifle and machine-gun hits set a small burn |
| Armour-Piercing Rounds | 200 | 50 s | Rifle, machine-gun and sniper hits ignore armour (brutes) |
| Armour Plating (Motor Pool, Tech Annex) | 150 | 40 s | Trucks +40% health |
| Twin Gun (Motor Pool, Tech Annex) | 175 | 45 s | Trucks fire 50% faster |
| Gunship Support (Comms Tower) | 200 | 45 s | Unlocks the Gunship call |
| AC-130 Support (Comms Tower, needs Helipad) | 300 | 60 s | Unlocks the AC-130 call |

One research at a time per building; a second Armory researches in parallel. A research in progress can be cancelled for a full refund. The draft cards stay, but any card that only duplicates a research (flat damage, flat health) is removed or changed so research is the main path; card damage stays capped at x1.5 total.

Changed: open-ended levels IV and up. Everything in the first draft (all buildings, both add-ons, all research) costs about 3,500 supply, and income from wave 10 is about 2,700 a wave and rising (3.7), with the force limit already reached. Without a standing sink supply piles up from wave 10 and decisions stop mattering. These levels are also what replaces the ammunition grade from the old Arsenal as the answer to infected health growing every wave.

### 3.6 Starting state
- Command Post, 8 riflemen in two squads (from the crashed transport), 1 gun truck (arrives by road, as in the film), 500 supply. Changed from 6 riflemen: the code and the film already spawn 8, and the first wave is 400 infected with half the infantry the current game fields at that point.
- Force 10 of 20. The first Depot is wanted before the second wave.
- First wave 60 seconds after the run starts; 45 seconds between waves (GAME_DESIGN 3.7; the code today has 45 and 30). The longer first minute is there so a Barracks (35 s) can be standing before the first push arrives.
- Calls: none at first. Airstrike comes with the Comms Tower; Gunship and AC-130 by research. (The free sorties after Reckonings in GAME_DESIGN.md 3.11 still give everyone a taste of the gunship and the AC-130.)

### 3.7 Money: what comes in against what the tree costs

Kill pay stays as the code has it today (one supply per kill at wave 1, thinning to one per 3.5 kills by wave 8), not the lower budget K(w) = 300 + 120 x wave from GAME_DESIGN 3.7. Reason: that budget was sized for a game where outposts and landmarks paid half of all income. They are gone, so kills, the wave bonus and crates are the whole economy.

Income per wave from kills plus the wave bonus, full clear, no cards:

| Wave | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| This wave | 475 | 645 | 835 | 1085 | 1330 | 1585 | 1850 | 2125 | 2395 | 2665 | 2940 | 3210 |
| Running total with the starting 500 | 975 | 1620 | 2455 | 3540 | 4870 | 6455 | 8305 | 10430 | 12825 | 15490 | 18430 | 21640 |

On top: crates (150 + 40 x wave each, about two a wave; a new player fetches perhaps one in three, a strong one most), loot from searched buildings (50-130 each), survivors.

What things cost: every building once 1,250 with both Annexes; all one-off research 2,275; depots to a force of 60: 500, to 100: 1,000; a force of 60 about 3,600 in men.

How that plays:
- **Waves 1-4, money is tight and that is the point.** About 3,500 in total has to cover a Barracks, an Annex, an Armory, two or three depots and thirty-odd men. You cannot have everything; you pick a path.
- **Waves 5-8, the tree fills in.** Motor Pool around wave 6, Comms or Helipad by 8, force 50-60.
- **Wave 9 on, money is loose** unless there are sinks: replacing the dead, calls (150 / 350 / 500 a use), repairs, demolition, fortifications and the open-ended research levels.
- **Production time** is not what limits you early: a wave and its break last about three minutes, the post alone can turn out twenty riflemen in that time, and wave 1 pays for thirteen. From wave 5 income passes what two queues can spend, which is when the Double Bay and a second Barracks earn their place.

## 4. Interface

All of it works with mouse and keys, and with touch in landscape down to 812x375. Every touch target is at least 44 px.

1. **Build menu** (B). A sheet of building cards. Locked cards dimmed with the requirement written on them. Placement ghost with green and red cells, the door arrow, the add-on pad outlined, and the reason for red. Touch: tap to drop, drag to move, rotate, check, cross. The ghost's validity is recomputed only when it moves to another cell.
2. **Command card.** Selecting a building opens its card in the bottom-right panel (the existing structure panel): train buttons (portrait, price, time, force, key), the queue with progress, the add-on choice, research, rally, repair, demolish. A price you cannot pay is shown in red on the button; there is no error until you press it.
   - Keys: the number keys 1-9 press the card's buttons in order, the same keys the deck cards use today. Changed: the first draft used the SC2 grid Q W E R / A S D F / Z X C V. Those keys are taken: W A S D move the camera, Q and E turn it, R, F, G, X, Z and V are recruit, select all, fall back, stop, undo and support.
   - Selecting several buildings of one kind trains at whichever is least busy. Double-click (double-tap) a building selects every building of that kind. Shift+number stores buildings in a control group as it does units.
   - On a phone the card shows at most six buttons in a row; a Barracks with an Annex has eight units, so its card scrolls sideways, basic units first.
3. **Troops deck (QOL).** The existing recruit deck (R) stays as the one-tap way to train: one card per unit type you can train anywhere. Tapping trains at the least busy building that makes it; a small number shows how many are queued in total. Locked types show a lock and, on hover or long-press, exactly what is missing ("Needs Barracks + Tech Annex"). Tapping a locked type opens the tech tree with the path lit. Changed: this was a new "army bar along the bottom"; at 812 px there is no room for a second row beside the deck, and the deck already is that row.
4. **Tech tree** (Y, and a button by the build menu; T stays the cutaway key). One screen, left to right: Command Post, Barracks, then Armory and Comms Tower, then Motor Pool, then Helipad, with the add-ons under their buildings. Built ones lit, buildable ones outlined, locked ones grey with their requirement. Each node lists the units and research it gives, in words. Tapping a buildable node starts placing it. Research is listed inside its building's node, not as separate nodes, so the screen fits a phone.
5. **Building marks.** Over each building: construction or training progress, an icon of what it is making, a red flash when hit. Rally flags drawn on the ground when the building is selected.
6. **Rally.** With a building selected, right-click the ground (touch: RALLY, then tap) sets its rally point. Rally on a city building: new men go in and garrison it. Rally on one of your units: new men walk to where that unit is when they come out. A building with no rally of its own uses the base rally (the existing one), or the ground in front of its door.
7. **Idle production (QOL).** A small button by the troops deck shows how many production buildings are idle; clicking cycles through them.
8. **Force readout** "FORCE 18 / 20" turns amber at 2 below the limit with "Build a Depot", and the announcer says it once. Tapping the amber readout starts placing a Depot.
9. **Teaching: the NEXT goal.** Changed: the first draft had three coach steps (Barracks, train an Assault, demolish) and then stopped. Three problems: nothing told the player to train riflemen at the post in the first minute, when it matters most; the demolish step made a new player spend supply and blow up a building for land they did not yet need; and after step three nobody explained the Annex, the Armory or why to build either. Instead one line sits under the wave header for the whole early game. It names the next thing and what it buys you, and tapping it starts the action. It moves on when the thing is done and can be switched off in settings.

   | Order | NEXT line | Cleared by |
   |---|---|---|
   | 1 | Select the Command Post and train 2 Riflemen | two rifleman orders |
   | 2 | Build a Barracks: it trains faster, tougher squads | Barracks placed |
   | 3 | Train an Assault trooper at the Barracks | one trained |
   | 4 | Build a Depot: +8 force (shown when force is within 4 of the limit) | Depot placed |
   | 5 | Add a Tech Annex to the Barracks: unlocks Breachers, Gunners, Snipers | Annex placed |
   | 6 | Build an Armory: weapon upgrades, Grenadiers, Flamers | Armory placed |
   | 7 | Research Infantry Weapons I | started |
   | 8 | Running out of room? Demolish this house: first charge free | one demolition |
   | 9 | Build a Comms Tower: airstrikes | placed |
   | 10 | Build a Motor Pool: gun trucks | placed |
   | 11 | A second Barracks with a Double Bay trains two men per order | placed |
   | 12 | Build a Helipad: helicopters, and the AC-130 | placed |

   A step is skipped if already done. Changed: a building step is done while one of that kind stands (finished or going up), not once one was ever placed, so a lost Barracks is asked for again before the Armory that needs it. A step the player cannot yet afford shows its price and waits. Then one-time tips the first time you meet: a locked unit, the force limit, an add-on choice, a building under attack, a red ghost blocked by a city building ("Demolish it to build here").
10. **Announcer** lines (through the existing voice pipeline, once recorded): "Construction complete", "Training complete" (when a queue empties, not per man, and at most once in 20 seconds), "Research complete", "We need more depots", "Building under attack", "Not enough supply".

## 5. Visuals
- Buildings are made from kit already in the project (EnvLibrary and Zona props: containers, sandbags, tents, fences, crates, masts, lights) plus simple MeshBuilder shapes. Each kind has a clear silhouette: Barracks = long tent with sandbagged door; Depot = stacked containers; Armory = container block with racks and a red stripe; Comms Tower = lattice mast with blinking light and dish; Motor Pool = open hangar frame; Helipad = pad with an H and corner lights; add-ons = small prefab block on the pad.
- No colour coding to decode: buildings are told apart by shape, an icon over them, and their name on hover (on touch, the name shows when selected).
- Construction: scaffold outline at full size, the building rising inside it, dust at the base.
- Cleared lot: flat pale ground with a scatter of low debris, so it reads as "you can build here" and not as an obstacle.
- WebGL: at most 30 of these; they are static meshes, batched by material.

## 6. Build steps (each leaves the game playable)

- **B1 Placement and the first buildings.** Building data (footprint with pad, door, health), build menu, ghost and rules (reach, wall-in check, own men step aside), construction, cancel, Depot and Barracks, force limit from post and depots with force weights, per-building train queue with cancel and rally, one-man training at the post and Barracks. The troops deck trains through buildings. The headless bench keeps the old instant `Buy` until B6, so balance runs do not break in between. Editor check: build a Depot and a Barracks in the park, train three assault men one by one, they walk to the rally; force limit rises by 8; a red ghost explains why; cancel in 5 seconds returns the full price.
- **B2 Demolish for land.** Price by size, first charge free, fuse and brakes, the collapse opens the cells and leaves a cleared lot, own buildings spared, salvage. Editor check: demolish a house next to the park, walk a squad across the lot, build a Barracks on it; a Depot beside the house is unharmed.
- **B3 Add-ons and the tech tree.** Tech Annex, Double Bay, swap, Armory, unlock rules, locked buttons with reasons, tech tree screen. Editor check: Barracks + Tech Annex trains Breachers; Double Bay produces two per order and one when only one can be paid for; Grenadier unlocks only once the Armory is done and locks again when it is destroyed.
- **B4 Motor Pool, Helipad, Comms, research.** Research queue and effects, open-ended levels, calls gated by Comms research. Editor check: each research applies its numbers (print damage before and after); AC-130 call appears only after its research.
- **B5 Horde vs base, teaching, polish.** Building health, half bite damage, no climbing, repair, under-attack alert; the NEXT goal and tips; announcer lines; keep-training loop; idle production button; double-tap select; touch layout pass at 812x375. Editor check: a push breaks a Depot wall; the NEXT line advances by doing each step; every control usable by touch.
- **B6 Balance.** Bench autopilot learns to build (the NEXT order in 4.9: Barracks first, Depot when 4 from the limit, Annex after wave 1, Armory by wave 3, Motor Pool by wave 6, Comms by wave 7, Helipad by wave 9) and the wave curve is retuned so a player with no production beyond the post dies around wave 6, a good build reaches wave 20+. Checks to run first: wave 1 is cleared by the starting force plus a Barracks and six trained men with the post untouched; supply banked at wave end from wave 10 is under 1.5 times that wave's income.

## 7. Play-through

A new player who only does what the NEXT line says. Times are from the end of the opening film. Supply figures are rounded and assume kills and the wave bonus from 3.7 plus one crate in three.

| Time | Wave | What the player sees and does | Supply after | Force |
|---|---|---|---|---|
| 0:00 | - | 8 riflemen and a truck by the post, 500 supply. NEXT: "Select the Command Post and train 2 Riflemen". They tap the post; the card shows one button, Rifleman 35. Two taps. | 430 | 12 / 20 |
| 0:10 | - | NEXT: "Build a Barracks". Tapping the line opens the ghost. They drop it in the park north of the post; the door arrow points at the street. | 280 | 12 / 20 |
| 0:20 | - | While it rises they train two more riflemen at the post (the button is still there, the first two have walked out). | 210 | 14 / 20 |
| 0:45 | - | "Construction complete". NEXT: "Train an Assault trooper". They train three (135). | 75 | 17 / 20 |
| 1:00 | 1 | Horn. 400 infected from the north; they arrive about a minute later. Force readout is amber: "Build a Depot", but there is only 75 supply, so the line shows the price and waits. Kills start paying at once. | 75 | 17 / 20 |
| 2:15 | 1 | 100 supply in from kills. They tap the amber readout and place the Depot behind the post. | about 150 | 17 / 20, then 28 |
| 3:00 | 1 ends | Wave repelled: about 475 earned over the wave. Draft card. NEXT: "Add a Tech Annex: unlocks Breachers, Gunners, Snipers". The pad beside the Barracks is already outlined. | about 350 | 17 / 28 |
| 3:10 | break | Annex 100. Three more Assault while it builds (135). | about 115 | 20 / 28 |
| 3:45 | 2 | 750 from north and east. Annex done at 3:35: the Breacher, Gunner and Sniper buttons unlock with a short flash and the one-time tip. They train two Breachers as kills pay in. | rises through the wave | 22 / 28 |
| 6:30 | 2 ends | About 645 earned. NEXT: "Build an Armory". 175. Then "Research Infantry Weapons I", 100. A Machine Gunner, 120. | about 250 | 23 / 28 |
| 7:15 | 3 | 1,250 from three sides, first runners. The first building is bitten: "Building under attack", red flash on the Barracks, edge pin. Men are lost for the first time; they queue replacements, and try the loop mark on Rifleman. | | 26 / 28 |
| 10:30 | 3 ends | About 835 earned. Second Depot (amber readout again). Grenadier button is lit now the Armory stands; they buy two. | about 300 | 28 / 36 |
| 11:15 | 4 | 2,000, first brutes and armoured. Weapons I done. | | 32 / 36 |
| 15:00 | 4 ends | About 1,085 earned. NEXT: "Running out of room? Demolish this house: first charge free", with the house beside the park outlined. They do; ten-second fuse, collapse, a pale cleared lot. Third Depot goes on it. Weapons II, Body Armour I. | about 350 | 34 / 44 |
| 15:45 | 5 | 2,900. Reckoning in the old design; the first Alpha. A new player may lose a Depot here and see "We need more depots" and nothing training until it is replaced. | | 38 / 44 |
| 19:30 | 5 ends | About 1,330 earned, plus a free gunship sortie. NEXT: "Build a Comms Tower: airstrikes". 150, then the first airstrike, 150. | about 500 | 40 / 44 |
| 20:15 | 6 | 4,000, south side opens. NEXT: "Build a Motor Pool: gun trucks", 225; first truck 280 mid-wave. | | 44 / 52 |
| 24:30 | 6 ends | About 1,585 earned. Fourth and fifth Depot. NEXT: "A second Barracks with a Double Bay". 225 for both. | about 600 | 48 / 60 |
| 25:15 to 34:00 | 7-8 | Income 1,850 then 2,125. Second Barracks turns out Assault in pairs; Gunship Support researched; Armour-Piercing for the brutes; trucks to four. Force near 60. | 500-900 banked | 55-60 / 60-68 |
| 34:00 to 43:00 | 9-10 | Income 2,400 then 2,665. NEXT: "Build a Helipad". Helicopters, AC-130 Support. The home park is now full of buildings and the player is demolishing a second and third house, or crossing the road to the east park. | 800-1,500 banked | 65-75 / 76 |
| 43:00 to 52:00 | 11-12 | Income about 3,000 a wave. The tree is complete; money goes on replacing the dead, calls every wave, Weapons and Armour IV and V, repairs. The NEXT line has nothing left and hides. | 1,000-2,000 banked | 75-90 |

What a strong player does differently on the same clock:
- Sends the truck for every crate from wave 1 (about +400 to +600 a wave) and garrisons the houses round the park for loot, so they are a full building ahead by wave 3.
- Skips the early Depot (10 of 20 is room enough for wave 1) and puts that 100 into the Annex before the first horn.
- Goes Barracks, Armory, Motor Pool for a truck by the end of wave 2 (550 of buildings before the first 280 truck), or Barracks and Comms Tower before wave 1 (300) to have the airstrike for wave 2.
- Builds the second Barracks with a Double Bay by wave 4 and runs both on the loop mark.
- Demolishes on purpose: the house whose lot gives a Barracks a short walk to the east street, never the tall ones their snipers stand on.
- Calls waves early for the early-call pay once the base is safe.

Risks this walk turned up that only the bench can settle (B6): whether 8 riflemen, a truck and six trained men hold wave 1 comfortably (the current game fields about twice the infantry at that point; if not, raise the starting supply to 600 before touching prices); whether half bite damage is enough for a Barracks at the front on waves 6-8; and whether supply still piles up after wave 10 once the open-ended research is in.

## 8. Balance log

### 8.1 Making it hard (BALANCE_HARD.md sections 2 and 3)

The owner's verdict on the live build was "the game seems too easy". The plan is in BALANCE_HARD section 2; what shipped, and every bench number, is in section 3.

Changes to what this spec says:
- **Supply:**
  - starting supply 500 -> 400;
  - kills pay a fixed purse per wave (450 + 130 x wave, x1.25 on Tide and Encircle), shared over that wave's bodies, instead of a rate per body;
  - stray and sleeper kills pay 1 supply per 5;
  - crates 250 -> 200, every 70-100 s.

  The break line shows the next wave's bounty.
- **Fortifications:**
  - sandbags 16 (Stack higher 20, x2), 300 hp;
  - the Barrier 45 and needs an Armory;
  - the MG nest 220, 22 a round, needs a Barracks and takes 2 places in the force while it stands.

  The cards say what they need, and the nest says FORCE FULL.
- **Waves:**
  - at most 3,600 bodies, with the surplus paid in health and specials;
  - from wave 9, x1.07 a wave;
  - pushes 1 / 2 / 2 / 2 / 2 / 4, leaving in pairs from wave 5;
  - south from wave 6;
  - one pace a push;
  - the brutes of a push lead it and hit works for 75;
  - bites on works grow 8% a wave;
  - spitters from wave 3 throw over walls at men in the open and at nests;
  - snipers and gunners pick out the specials.

  Each new threat is forecast in the break before it, with a one-time tip; the BREAKERS pin follows the brute pack.
- **Cards and perks:**
  - draft cards are smaller (BALANCE_HARD D1);
  - meta perks are halved;
  - the airstrike rearms in 60 s.

Bench, seeds 1-8, browser limits, seeded twists, no perks. The live columns are the values before this change. "alive" means still standing at wave 12.

| Policy | Live: wave of death | Median | Now: wave of death | Median |
|---|---|---|---|---|
| post (nothing beyond the post) | 4,4,4,4,5,5,5,9 | 4.5 | 4,4,4,4,4,4,4,5 | 4 |
| build (the NEXT order) | 4,4,4,5,6,7,8,alive | 5.5 | 3,4,4,5,5,5,7,7 | 5 |
| skilled (walls, crates, split army) | 5,5,5,6,alive x4 | 9.25 | 4,4,4,4,4,5,5,5 | 4 |

- Wave 1 costs no policy a man, before or after.
- Under the skilled policy the first man is now lost by wave 3 on 6 seeds of 8 (live: 1 of 8).
- The bank no longer runs away. Live, the skilled policy held 2,400 to 14,000 after wave 11 on the seeds that lived.

What this does not show:
- The bench is still well short of a human. On live values the skilled policy dies in wave 5-6 on half the seeds, mostly because it builds outside its wall; the owner finds the same game easy.
- The targets in BALANCE_HARD 2.1 are not yet met for build (6-8) or skilled (median 12). Reaching them needs the policy's building placement fixed and then the owner's own runs.
- The knobs to ease it, in order, are `Game.purseStep`, `Game.pairFrom` and `Game.StartSupply`. All are bench `-tune` names.
