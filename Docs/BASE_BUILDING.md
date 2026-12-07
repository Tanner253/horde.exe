# HORDE.EXE - Base building and production

Status: replaces the landmark, district, outpost and Arsenal parts of GAME_DESIGN.md (sections 3.2-3.6 and the M2-M6 build steps that depend on them). Everything else in GAME_DESIGN.md (ledger, seed, crates, threat budget, push roles, Reckoning, checkpoint) still stands.

## 1. The idea in one paragraph

You start with a command post in a park and a handful of riflemen. Everything else you get by building it, the way StarCraft 2 works: a Barracks lets you train more kinds of soldiers, an Armory unlocks heavier weapons and upgrades, a Motor Pool makes trucks, a Helipad makes helicopters, a Comms Tower brings air support. Each production building takes one add-on: a **Tech Annex** that unlocks its advanced units, or a **Double Bay** that trains two at a time. You build on any open ground you can see. The park fills up fast, so to grow you blow up the city blocks around you and build on the rubble. Every building you demolish is a rooftop you can no longer stand on, so space and defence pull against each other. The horde attacks what you build.

## 2. Why this plays well

- **Every unit type has a reason to exist and a price to unlock it.** Today you can buy anything from wave 1, so nobody buys anything but the best value. With a tech tree, which path you take first is a real decision (trucks early, or shotgunners and grenades, or air support).
- **Small start, visible growth.** You begin with 6 riflemen and train one man at a time. Your base visibly grows wave by wave, which is the satisfying part of an RTS.
- **Space is a resource.** Room to build costs you charges and costs you buildings you could have garrisoned. Players who plan their layout (walls of depots, buildings shielding the post) do better.
- **The base is a target.** Pushes chew through buildings in their way and storm pushes go for production. Losing a Barracks mid-wave hurts; walling it in is strategy.
- **SC2 players already know it.** Add-on choice, supply depots, rally points, queues, hotkey grid.

## 3. Rules

### 3.1 Placing a building
- Open the **BUILD** menu (button bottom right, key B). Cards show name, cost, build time and footprint. A locked card is dimmed and says what it needs ("Needs Barracks"); tapping it shows that requirement in the tech tree.
- Pick a card: a ghost of the building follows the cursor, snapped to the 2 m grid, its cells green where it can go and red where it cannot. R or a rotate button turns it 90 degrees. Click to place (touch: tap to drop the ghost, drag to adjust, then the check button; X cancels). Shift-click places another of the same.
- **Legal ground:** every footprint cell open (road, pavement, park, lot or rubble; no building, structure, tree trunk or water), inside the map margin, and **in sight** (within the sight range of one of your units or structures). No awake infected inside the footprint. The reason for a red ghost is written under it ("Blocked by a building", "Out of sight", "Infected in the way").
- **Building it:** supply is paid when placed. The building rises over its build time (scaffold rising out of the ground, dust, a progress bar over it). It has a quarter of its health while building. Cancel refunds 75%.
- Buildings are solid: troops and infected path round them, and the horde attacks one that blocks its way, like sandbags.

### 3.2 Clearing land
- Any city building can be demolished (select it, DEMOLISH, confirm). Price by size: 60 + 0.06 x floor area, so a small house is about 85 and a whole block about 175. The charges and collapse already exist.
- The rubble left behind counts as open ground for building. A building's loot, if not yet searched, is half recovered as salvage when it comes down. Infected inside it die.
- Trees in the park can be built over (they are cleared when the footprint goes down).

### 3.3 The buildings

Footprints are in 2 m cells.

| Building | Footprint | Cost | Build time | Needs | What it does |
|---|---|---|---|---|---|
| Command Post | (exists) | - | - | - | Trains Riflemen. Force +10. Losing it ends the run, as now. |
| Depot | 4x4 | 100 | 20 s | - | Force +8. Low and solid: good wall piece. |
| Barracks | 7x6 | 150 | 35 s | - | Trains Rifleman, Assault, Medic. Takes one add-on. |
| Armory | 6x6 | 175 | 40 s | Barracks | Research: weapon and armour levels, special rounds. Unlocks Grenadier and Flamer at a Barracks with a Tech Annex. Unlocks Mortar pits. |
| Comms Tower | 4x4 | 150 | 30 s | Barracks | Unlocks the Airstrike call. Research: Gunship support, then AC-130 support (needs a Helipad). |
| Motor Pool | 8x7 | 225 | 45 s | Armory | Trains Gun Trucks. Takes one add-on. |
| Helipad | 7x7 | 250 | 45 s | Motor Pool | Trains Light Helicopters. |

Add-ons (3x3, built against the right side of a Barracks or Motor Pool; one per building; can be swapped by demolishing the add-on):

| Add-on | Cost | Build time | Effect |
|---|---|---|---|
| Tech Annex | 100 | 25 s | Barracks: Breacher (shotgun), Machine Gunner, Sniper; plus Grenadier and Flamer once an Armory stands. Motor Pool: research Armour Plating and Twin Gun for trucks. |
| Double Bay | 125 | 30 s | The building trains two at once: every order produces two of that unit in the same time (for two prices). |

Fortifications stay as they are (sandbags, wire, barrier, barrels, MG nest). Mortar pit needs an Armory. The Forward base is replaced by the Depot plus production anywhere in sight.

### 3.4 Training
- Units are trained **one man at a time** (two with a Double Bay), from the building, out of its door, to its rally point.
- Each building has a queue of 5. A progress ring shows on the building and on its button.
- Per-man price and time (squads are gone; a squad of four riflemen used to cost 120):

| Unit | From | Price | Time |
|---|---|---|---|
| Rifleman | Command Post, Barracks | 35 | 9 s |
| Assault | Barracks | 45 | 10 s |
| Medic | Barracks | 60 | 14 s |
| Breacher (shotgun) | Barracks + Tech Annex | 75 | 14 s |
| Machine Gunner | Barracks + Tech Annex | 120 | 18 s |
| Sniper | Barracks + Tech Annex | 95 | 18 s |
| Grenadier | Barracks + Tech Annex + Armory | 110 | 16 s |
| Flamer | Barracks + Tech Annex + Armory | 130 | 18 s |
| Gun Truck | Motor Pool | 280 | 30 s |
| Light Helicopter | Helipad | 340 | 35 s |

- Trained men of the same type that come out together join one squad, so box-select and F-select still work as now.
- Force limit is checked when an order is queued (a queued man holds his slot).

### 3.5 Research (Armory unless stated)

| Research | Cost | Time | Effect |
|---|---|---|---|
| Infantry Weapons I / II / III | 100 / 175 / 250 | 40 / 55 / 70 s | +12% infantry damage per level |
| Body Armour I / II / III | 100 / 175 / 250 | 40 / 55 / 70 s | +12% infantry health per level |
| Incendiary Rounds | 200 | 50 s | Rifle and machine-gun hits set a small burn |
| Armour-Piercing Rounds | 200 | 50 s | Rifle, machine-gun and sniper hits ignore armour (brutes) |
| Armour Plating (Motor Pool, Tech Annex) | 150 | 40 s | Trucks +40% health |
| Twin Gun (Motor Pool, Tech Annex) | 175 | 45 s | Trucks fire 50% faster |
| Gunship Support (Comms Tower) | 200 | 45 s | Unlocks the Gunship call |
| AC-130 Support (Comms Tower, needs Helipad) | 300 | 60 s | Unlocks the AC-130 call |

One research at a time per building. The draft cards stay, but any card that only duplicates a research (flat damage, flat health) is removed or changed so research is the main path; card damage stays capped at x1.5 total.

### 3.6 Starting state
- Command Post, 6 riflemen (from the crashed transport), 1 gun truck (arrives by road, as in the film), 500 supply.
- Force limit 10 from the post. The first Depot is usually the first or second building.
- Calls: none at first. Airstrike comes with the Comms Tower; Gunship and AC-130 by research. (The free sorties after Reckonings in GAME_DESIGN.md 3.11 still give everyone a taste of the gunship and the AC-130.)

## 4. Interface

All of it works with mouse and keys, and with touch in landscape down to 812x375.

1. **Build menu** (B). A sheet of building cards. Locked cards dimmed with the requirement written on them. Placement ghost with green and red cells and the reason for red. Touch: tap to drop, drag to move, rotate, check, cross.
2. **Command card.** Selecting a building opens its card in the bottom-right panel: train buttons (portrait, price, time, hotkey), the queue with progress, the add-on choice, research, rally, demolish. Hotkeys on the SC2 grid: Q W E R / A S D F / Z X C V. Selecting several buildings of one kind trains at whichever is least busy.
3. **Army bar (QOL).** Along the bottom, one button per unit type you can train anywhere. Clicking trains at the least busy building that makes it; a small number shows how many are queued in total. Locked types show a lock and, on hover or long-press, exactly what is missing ("Needs Barracks + Tech Annex"). Tapping a locked type opens the tech tree with the path lit. This replaces the current recruit panel, so the old "buy a squad" flow keeps working with one click.
4. **Tech tree** (T, and a button by the build menu). One screen: buildings and research as nodes, built ones lit, buildable ones outlined, locked ones grey with their requirement.
5. **Building marks.** Over each building: construction or training progress, an icon of what it is making, a red flash when hit. Rally flags drawn on the ground when the building is selected.
6. **Idle production (QOL).** A small button at the left of the army bar shows how many production buildings are idle; clicking cycles through them.
7. **Force readout** "FORCE 14 / 18" turns amber at 2 below the limit with "Build a Depot", and the announcer says it once.
8. **Teaching.** After the opening film three short coach steps, each cleared by doing it: "Build a Barracks (B)", "Train an Assault trooper", "Need room? Select a building and DEMOLISH it". Then one-time tips the first time you meet: a locked unit, the force limit, an add-on choice.
9. **Announcer** lines (through the existing voice pipeline, once recorded): "Construction complete", "Unit ready", "Research complete", "We need more depots", "Building under attack", "Not enough supply".

## 5. Visuals
- Buildings are made from kit already in the project (EnvLibrary and Zona props: containers, sandbags, tents, fences, crates, masts, lights) plus simple MeshBuilder shapes. Each kind has a clear silhouette: Barracks = long tent with sandbagged door; Depot = stacked containers; Armory = container block with racks and a red stripe; Comms Tower = lattice mast with blinking light and dish; Motor Pool = open hangar frame; Helipad = pad with an H and corner lights; add-ons = small prefab block on the side.
- No colour coding to decode: buildings are told apart by shape, an icon over them, and their name on hover.
- Construction: scaffold outline at full size, the building rising inside it, dust at the base.
- WebGL: a run will rarely have more than 20 of these; they are static meshes, batched by material.

## 6. Build steps (each leaves the game playable)

- **B1 Placement and the first buildings.** Building data, build menu, ghost and rules, construction, Depot and Barracks, force limit from depots, per-building train queue and rally, one-man training at the post and Barracks. Army bar replaces the recruit panel. Editor check: build a Depot and a Barracks in the park, train three assault men one by one, they walk to the rally; force limit rises by 8; a red ghost explains why.
- **B2 Demolish for land.** Price by size, rubble buildable, salvage. Editor check: demolish a house next to the park, build a Barracks on the rubble.
- **B3 Add-ons and the tech tree.** Tech Annex, Double Bay, Armory, unlock rules, locked buttons with reasons, tech tree screen. Editor check: Barracks + Tech Annex trains Breachers; Double Bay produces two per order; Grenadier unlocks only once the Armory is done.
- **B4 Motor Pool, Helipad, Comms, research.** Research queue and effects, calls gated by Comms research. Editor check: each research applies its numbers (print damage before and after); AC-130 call appears only after its research.
- **B5 Horde vs base, teaching, polish.** Infected attack buildings in the way and storm pushes target production; under-attack alert; coach steps and tips; announcer lines; idle production button; touch layout pass at 812x375. Editor check: a push breaks a Depot wall; coach steps advance by doing them; every control usable by touch.
- **B6 Balance.** Bench autopilot learns to build (Barracks first, Depot when 2 from the limit, Armory by wave 4, Tech Annex, Motor Pool by wave 7, Comms by wave 8) and the wave curve is retuned so a player with no production beyond the post dies around wave 6, a good build reaches wave 20+.
