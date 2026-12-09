# HORDE.EXE - Quality-of-life benchmark

Tree: `ui-touch-rework` at `12bdb02`, read on 2026-12-09. Nothing was run for this document: no Editor, no build, no browser. Every "does now" cell comes from reading the code and carries a file and line, or says what was searched for. Paths are under `Assets/Scripts` unless they start with another folder. `Ui.cs` has uncommitted changes in the working tree; its line numbers here are from that copy.

## 1. What this is

The owner's bar: a player who comes from the leading games should find nothing missing and nothing clunky. Five researchers collected 132 practices from those games and from published standards. This document sets each one against what HORDE.EXE does today and says what to build.

Benchmarked against:

- Tower defence: Bloons TD 6, Kingdom Rush (classic, 5: Alliance, Battles), Defense Grid 1 and 2, Plants vs. Zombies.
- Horde and colony defence: They Are Billions, Diplomacy is Not an Option, Age of Darkness, The Riftbreaker, Mindustry, StarCraft II (control conventions).
- Survivors and drafts: Vampire Survivors, Brotato, 20 Minutes Till Dawn, Slay the Spire.
- Phone strategy: Clash Royale, Rush Royale, Mindustry on phones.
- Standards: Apple Human Interface Guidelines, Android guidance, WCAG 2.2, Xbox Accessibility Guidelines (XAG), Game Accessibility Guidelines (GAG), MDN and Unity Web documentation, Poki and CrazyGames portal requirements, the juice talks (Nijman, Jonasson and Purho, Eiserloh), and leaderboard practice from Facebook Instant Games, Nakama, speedrun.com, Chess.com and others.

Links are in section 5. Where a researcher saw only a search snippet or wrote from memory, section 5 says so.

Audit notes read (folder `side-session-notes\...\ranked-quality`): `audit-code-ux.md`, `audit-code-rules.md`, `audit-determinism.md`, `audit-difficulty.md`. Also there: `research-backend.md` (headings read; it is a backend proposal, not an audit). Not there yet: `RANKED-PROBLEMS.md`, and any note from the two play audits (`scratch\audit-play-desktop` and `scratch\audit-play-phone` hold only scripts and screenshots). The audits' line references were checked against the code before being used here.

### The six biggest gaps

1. **The game never pauses for the player.** A hidden tab or a locked phone does not pause the run. The pause that exists is a menu: no order, placement or card can be read or given under it, and it cannot be reached from the AC-130 seat. The leading horde games pause on Space and keep taking orders.
2. **Game speed and frame rate change the fight.** A gun fires at most once a simulation step and the step follows the frame. At 3x, or on a 30 fps phone, fast guns lose a fifth to a half of their fire. The leaders make speed free of consequence; here 3x is a handicap, and a ranked board would not be a level field.
3. **The next wave says where and when, not what.** The pins give a side and a countdown. Nothing shows which infected are coming or how many per push until they arrive, and the draft screen says nothing about the wave the card is being picked for.
4. **The end of a run does not explain itself.** No cause of loss, no best to compare with, no score. Quitting from pause shows no summary and earns nothing, and the confirm does not say so.
5. **Settings are thin.** One four-step volume. No key rebinding, no camera speed, no shake, flash or motion option, no frame cap, no colour-safe cues. Players check these in the first minute.
6. **Units have no numbers, and a move order is only a move.** No card or panel states a soldier's health, damage or reach, or an infected's. Most troops cannot fire while moving and there is no attack-move, so a plain order walks them into the horde.

Ranked presentation is a separate piece of work: there is no score, board, season or run verification in the code today (section 2.12).

### How to read the tables

- **Gap**: none (meets the bar), small (works, but a leader's player would notice), large (missing or wrong).
- **Priority**: P0 must-have for the bar, P1 expected, P2 nice.
- **Effort**: S under a day, M one to three days, L a week or more.
- Row numbers (A1, B3 and so on) are used by the work items in section 3.

---

## 2. The gap table

### 2.1 Speed controls and pause

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| A1 | Named speed steps on one button with the step printed on it, and one key (BTD6 3x toggle on Space; Diplomacy is Not an Option F1/F2/F3; GAG lists game speed as a basic option). | 1x, 2x, 3x on one cycling button that shows the step (`Game.cs:537-542`, `Hud.cs:120`, `Hud.cs:915`); key L (`RtsController.cs:409`). The key is only in How to Play (`Hud.Menus.cs:18`): the button has no hover text. | small | Print L on the button for a mouse and give it a tooltip (row K4). | P2 | S |
| A2 | Speed never changes the result. BTD6 ranks on simulation time; CrazyGames requires the same behaviour at 144 Hz and 165 Hz. | The step is the frame time cut into at most six sub-steps of at most 0.05 s (`Game.cs:1646-1648`). Guns fire at most once a step, so fire rate falls at 3x and at low frame rates (worked table in `audit-code-rules.md` A1). | large | One constant step (1/60 s) run from an accumulator in `Game.Update`; the gunship and AC-130 use the same clock. | P0 | M |
| A3 | Pause-and-command: Space pauses and orders, recruiting and building still work (They Are Billions, Diplomacy is Not an Option, Age of Darkness; GAG asks for paused actions). | Pause is a state with a full-screen menu (`Game.cs:390-400`, `Hud.Menus.cs:372-387`); `RtsController.Update` returns before reading the field when not Playing (`RtsController.cs:349`) and the HUD is hidden (`Hud.cs:732-734`). The draft and tech tree also hold the fight and take no field orders (`Game.cs:516`, `Game.cs:526`). | large | A freeze that is not the menu: the sim stops, a PAUSED band shows, and selection, orders, placement and cards keep working. Esc still opens the menu. Unranked only; the ranked card states its own rule. | P0 | M |
| A4 | Pause when the tab is hidden or focus is lost, and come back behind a "tap to resume" panel (MDN Page Visibility; Mindustry Pause In Background; Brotato options). | not found (searched `Assets/Scripts`, `Assets/Plugins`, `Tools/web/page` for `OnApplicationFocus`, `OnApplicationPause`, `visibilitychange`, `document.hidden`). `runInBackground: 1` (`ProjectSettings/ProjectSettings.asset:89`). | large | Pause on hidden and on blur; mute; resume only on a tap or key. | P0 | S |
| A5 | Pause, settings and quit in one place; quit and restart confirm and say what is lost (BTD6; XAG 115). | Esc or P and a top-bar button (`RtsController.cs:385-394`, `Hud.cs:125`); RESUME, THIS RUN, HOW TO PLAY, SETTINGS, START AGAIN, QUIT TO TITLE (`Hud.Menus.cs:378-383`); the two risky ones ask "SURE?" once (`Hud.Menus.cs:76-87`). The confirm does not say the run earns nothing: `Meta.Award` runs only in `End` (`Game.cs:422`). | small | Route quit and restart through `End` so the summary and the award show (row E1), and name that on the confirm. | P1 | S |
| A6 | Pause is reachable everywhere. | Not from the AC-130: `RtsController.Update` returns before `Keys` when `spectre != null` (`RtsController.cs:344`), the HUD is hidden, and the gunner screen has only HOT / COLD and LEAVE (`Hud.Menus.cs:483-485`). | small | P and a pause button on the gunner screen. | P1 | S |
| A7 | A modal never costs the player a hit or a pick: Vampire Survivors pauses fully for a level-up; cards wait a moment before taking input. | The draft holds the fight (`Game.cs:512-516`). Cards ignore presses for 0.5 s (`Hud.Menus.cs:303-305`, `Hud.Menus.cs:318`), but keys 1 to 3 take a card on the first frame (`RtsController.cs:397-401`), and 1 to 3 are also the troop keys. `draftAt` is not reset when a second owed draft replaces the first (`Hud.Menus.cs:342`). | small | The key path checks the same guard; reset the guard whenever the offers change. | P0 | S |
| A8 | The first wave waits for the player, or a first key press cannot start it by accident (Kingdom Rush holds wave 1). | Wave 1 starts by itself after 45 s, later waves after 30 s (`Game.cs:66`, `Game.cs:372`, `Game.Director.cs:244`), with the countdown shown (`Hud.cs:904-910`). During the opening film Space is both "hold to skip" (`Intro.cs:233`) and "call the next wave" (`RtsController.cs:347`, `RtsController.cs:412`), so skipping the film starts wave 1. | small | Ignore game keys while the film runs. A timed wave 1 is fine once that is fixed. | P0 | S |
| A9 | Send the next wave early for a bonus that is printed on the button (Kingdom Rush; Mindustry). | CALL WAVE +N on the button and on Space, 1 supply a second saved up to 60 (`Hud.cs:108`, `Hud.cs:912-913`, `Game.cs:1850-1858`). | none | - | - | - |
| A10 | Fast forward is a toggle, never hold-only (Defense Grid option; XAG 107). | A cycle on press (`Game.cs:537-542`). | none | - | - | - |
| A11 | Auto-start next wave as a remembered switch (BTD6). | Waves always start on the timer; there is no "wait for me" switch (searched `Hud.Menus.cs` `SettingsPage`, `Game.cs` for `auto`). | small | Optional: "Waves: ON A TIMER / WHEN CALLED" for unranked play. | P2 | S |
| A12 | A slower-than-normal step as an assist (GAG, XAG 107). | not found: `CycleSpeed` goes 1, 2, 3 (`Game.cs:540`). | small | 0.5x under Accessibility, unranked. | P2 | S |
| A13 | In a browser, Esc belongs to full screen, so pause has a second key; leaving full screen pauses (Unity Web input docs; CrazyGames). | P pauses as well as Esc (`RtsController.cs:385`). Leaving full screen does not pause (not found; `Tools/web/page/index.html:50-58` only toggles). Whether the full-screen request is accepted from a `Btn`, which acts on pointer-up (`Ui.cs:398-409`), was not tested. | small | Pause on `fullscreenchange` when it turns off (with A4). Test the button in Chrome, Firefox and Safari. | P2 | S |

### 2.2 Placement previews, range rings, undo and sell refunds

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| B1 | The ghost shows legal or not, and says why at the cursor, with a cue besides colour (XAG 115 and 103; BTD6 placement circle). | Buildings: green and red cells, a red frame and the reason in words (`RtsController.Site.cs:188-200`, `RtsController.Site.cs:244-268`); on a phone the strip carries the reason in red (`Hud.cs:1029-1033`). Walls and guns: a tinted ghost and "Blocked" with no reason (`RtsController.cs:1199-1214`). Cell colour is the only per-cell cue (`RtsController.Site.cs:224-227`). | small | Give "Blocked" its reason. Hatch or cross the refused cells. | P1 | S |
| B2 | A range ring on every ghost and every selected defender (Kingdom Rush, BTD6). | Nests and mortars: a circle on the ghost (`RtsController.cs:1211`) and when picked (`RtsController.cs:1375-1376`); the gunship's area (`RtsController.cs:1161`). Troops: no ring anywhere. | small | A reach ring for the picked troop kind on demand (hold Alt, or a chip on touch). | P2 | S |
| B3 | True coverage: arcs blocked by line of sight, minimum range, and ring styles for colour-blind players (BTD6 v47). | A plain circle. The mortar's 15 m minimum is in the rules (`Game.Build.cs:441`) and is not drawn. | small | Draw the mortar's inner hole and blast size first; blocked arcs later. | P2 | M |
| B4 | On touch the ghost stays after the finger lifts and is built by a tick, cancelled by a cross (Mindustry, BTD6 Drop and Lock, Kingdom Rush). | Buildings and support calls: tap moves the ghost, drag adjusts it, BUILD or CONFIRM commits, CANCEL leaves (`RtsController.cs:285`, `RtsController.cs:663`, `Hud.cs:164-167`, `Hud.cs:1036-1041`). Walls: a drag places on release (`RtsController.cs:1215-1219`) with UNDO on the strip (`Hud.cs:165`, `Hud.cs:1035`). | none | Walls commit on release by design; UNDO is the answer to a slip (see B7). | - | - |
| B5 | The finger does not hide what it places: offset ghost or relative drag (BTD6 Nudge). | A building ghost keeps the offset it was grabbed at (`RtsController.Site.cs:158-159`); the tip sits 74 units above the finger (`Hud.cs:863`). A wall piece is under the fingertip. | small | Offset the first wall piece above the finger while dragging, as a setting. | P2 | S |
| B6 | Walls are drawn by dragging, with a running count and total; the tool stays armed for repeats (Riftbreaker, Diplomacy is Not an Option). | Drag a line in eight directions, up to 60 pieces (`RtsController.cs:1223-1243`); the tip shows "N x price = total" (`RtsController.cs:1214`) and the prompt the price a piece (`RtsController.cs:313`). Shift keeps placing buildings (`RtsController.Site.cs:152`, `RtsController.Site.cs:174-185`). Note: a 45 degree line does not stop the horde (`audit-code-rules.md` A3); that is a rules bug, fixed outside this document. | none | - | - | - |
| B7 | Undo with a stated full refund for a short window; after that a fixed, printed rate (They Are Billions 100% while paused; XAG 115; Brotato). | Z or UNDO refunds the last wall run in full if untouched (`Game.Build.cs:103-118`, `RtsController.cs:415`). Buildings: Cancel gives all back for 5 s, then three quarters, and the button says so (`Game.Base.cs:955-959`, `Hud.Works.cs:187`). No time limit on Z, so a gun can fight a wave and be undone (`audit-code-rules.md` B2). Z with nothing to undo is silent. UNDO is shown only in build mode (`Hud.cs:1035`). | small | Undo lasts until the next wave starts or 10 s into a wave; say "Nothing to undo"; print "UNDO: all N back" on the button. | P1 | S |
| B8 | The refund is printed on the sell button; selling needs a second tap and does not sit beside Upgrade (BTD6, Kingdom Rush, Brotato). | "Remove: get N back" (`Hud.cs:582`), 60% scaled by health (`Game.Build.cs:306-311`). Buildings: "Demolish: get N back (half)", two presses in 3 s (`Hud.Works.cs:287-295`). Remove on walls and guns acts on the first press for the whole run, beside Repair and Improve (`Hud.cs:580-582`); Delete does the same (`RtsController.cs:420`). | small | Second press for Remove when more than one piece is picked, and always on touch. | P1 | S |
| B9 | One action repairs or rebuilds everything, price shown first, all or nothing (Riftbreaker, Diplomacy is Not an Option, Mindustry). | REBUILD AND REPAIR ALL with its price, greyed when the bank is short (`Hud.cs:258-259`, `Hud.cs:1006-1011`). Repair and Improve on one picked run still spend on as many pieces as the bank covers while showing the whole price (`Hud.cs:580-581`; `audit-code-ux.md` F13). | small | Make the per-run buttons all or nothing too, or show "N of M pieces". | P1 | S |
| B10 | The ghost says what the thing will cost beyond supply: crew, what is left after (Age of Darkness yield preview). | Building ghost: name, price, build time (`RtsController.Site.cs:268`). Nest and mortar tip: price only (`RtsController.cs:1214`); the two men they take from the force are not on it (searched `RtsController.cs` for `force`). | small | Add "uses 2 force" to the nest and mortar tip. | P2 | S |
| B11 | The ghost previews how a wall would turn the horde's route (Defense Grid). | not found (searched `RtsController*.cs` for `route`, `flow`). | small | Worth a prototype after the wave card (D2); the flow field already exists. | P2 | L |
| B12 | Direct build keys (Defense Grid 1 to 0). | B then 1 to 0, - and = (`Hud.cs:370-372`, `RtsController.cs:428-438`). | none | - | - | - |
| B13 | Warn once before a costly slip, such as starting a wave with a pick unspent (XAG 115). | The UPGRADE button shows while a draft is owed (`Hud.cs:109`, `Hud.cs:914`); calling the wave with one owed gives no warning (`Game.cs:1850-1858`). | small | CALL WAVE asks once when a draft is owed. | P2 | S |

### 2.3 Upgrade paths and readable stats

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| C1 | A card prints only what changes, as before and after, signed and coloured, never behind a hover (Brotato, Kingdom Rush, XAG 114). BTD6 does not, which is the place to beat it. | Every draft card lists its changed stats as "name  now > then" (`Upgrades.cs:149-164`, `Hud.Menus.cs:355-357`), always printed. The values are percentages from the run's start ("+0% > +25%"), not real numbers, with no colour or arrow on the gain and no word on who it reaches. Research lines read "+12% damage. Now +N%." (`Hud.Works.cs:141-152`). | small | Add the real number for the main stat ("Rifle damage 12 > 15") and a count ("6 riflemen"). Gain in green with an up arrow, loss in red with a down arrow. | P1 | M |
| C2 | Rarity reads from the frame and from a second cue; a repeat shows its level (Brotato, Vampire Survivors). | Rank word (STANDARD, RARE, ELITE, BARGAIN) and a coloured edge (`Hud.Menus.cs:12-13`, `Hud.Menus.cs:360-363`); a repeat shows II, III (`Hud.Menus.cs:358-359`). | none | - | - | - |
| C3 | No dead hands (Vampire Survivors, 20 Minutes Till Dawn). | Cards for men or calls the player lacks are drawn only when too few others are left (`Upgrades.cs:168-181`, `Game.cs:588-592`). When every card is at its maximum the draw returns nothing and the draft stays owed (`Upgrades.cs:168-195`, `Game.cs:564-571`; about wave 55). | small | Pay a stated supply sum when the pool is dry. | P2 | S |
| C4 | Reroll with its price on the button, greyed with a reason, never returning the same cards (Brotato). | NEW CARDS with the price or FREE, greyed when short (`Hud.Menus.cs:329`, `Hud.Menus.cs:366-367`), 60 then +60 each (`Game.cs:612-619`). A reroll draws afresh and may repeat a card (`Game.cs:617`, `Upgrades.cs:182-193`). No key. | small | Exclude the cards just shown; key R. | P2 | S |
| C5 | Keys pick a card; on touch a pick cannot happen by accident (Brotato, Vampire Survivors). | Keys 1 to 3, printed on the cards (`RtsController.cs:397-401`, `Hud.Menus.cs:320`). A tap takes the card after the 0.5 s guard (`Hud.Menus.cs:318`). The key guard is row A7. | none | (after A7) | - | - |
| C6 | Look at the field, and at what is already held, before choosing (Age of Darkness advice; Brotato side panel). | DECIDE LATER closes the draft and UPGRADE reopens it (`Hud.Menus.cs:330`, `Hud.cs:109`). Held cards and changed stats are on the pause page THIS RUN (`Hud.Menus.cs:118-158`) and the desktop I panel (`Hud.cs:188-195`, `Hud.cs:846`), not on the draft screen. | small | A "HELD" strip of chips under the cards. | P2 | S |
| C7 | All branches visible, locked ones greyed with a one-line reason (BTD6 paths; XAG 114). | The tech tree (TECH, Y) shows every node and its state, and lights the path when a locked card is pressed (`Hud.cs:273`, `Hud.cs:384-391`, `Hud.Tech.cs:13-20`). Locked cards carry a padlock and the missing building (`Hud.cs:344-353`, `Hud.cs:993-1003`). | none | - | - | - |
| C8 | Tap a unit or an enemy for its numbers: health, damage, speed, range, resistances (Kingdom Rush; Brotato weapon tooltips). | A card's facts are price, train time and force, plus a role word (`Hud.cs:234`, `Hud.cs:292`). No health, damage, reach or fire rate is shown anywhere (searched `Hud*.cs` for `.range`, `.damage`, `.hp`: building health bars only). Picked troops show a count and one health bar (`Hud.cs:971-974`). An infected cannot be picked. | large | A stat line on every troop card and info sheet, a panel for picked troops, and a card for a tapped infected (health this wave, what it does, what counters it). | P1 | M |
| C9 | Costs are coloured only when unaffordable, and at once (Brotato patch; Clash Royale). | Amber price, red when short (`Hud.cs:1003`); the NEXT price the same (`Hud.Next.cs:252`). | none | - | - | - |
| C10 | Banish, skip and lock tools on the draft (Vampire Survivors, Brotato). | DECIDE LATER only. Banish and lock: not found (searched `Upgrades.cs`, `Hud.Menus.cs` for `banish`, `skip`, `lock`). Cards are free, so lock has nothing to hold. | small | Optional later. See section 4 before adding any that is bought with permanent upgrades. | P2 | M |
| C11 | A card that completes a pair says so (20 Minutes Till Dawn). | not found (searched `Upgrades.cs` for `synerg`, `pair`). | small | Only if pairs are designed. | P2 | M |

### 2.4 Wave previews and what is coming next

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| D1 | A marker at each entrance the next wave will use, with its time, readable without hover (Kingdom Rush skulls; They Are Billions panel). | Red pins for every push: side and countdown, held at the screen edge when out of sight, pressable to go there (`Hud.Marks.cs:129-136`, `Hud.Marks.cs:172-219`); planned a whole break ahead (`Game.Director.cs:186-196`). The same on the minimap (`Minimap.cs:64-97`). | none | - | - | - |
| D2 | What is coming and how many: types and counts per entrance, a NEW tag, and the same forecast on the draft screen (Kingdom Rush, Mindustry, Brotato, Slay the Spire intents; XAG 109). | Before the wave: "Wave N in X s", the twist name and the bounty (`Hud.cs:904-907`). A push's size is not shown until it starts (`Hud.Marks.cs:134`). When it starts a banner gives the total, health each and first sides for 4.5 s (`Game.Director.cs:228-232`). No kinds or counts of special infected anywhere. The draft screen has only the cards (`Hud.Menus.cs:307-332`). | large | A next-wave card: total, count per push, and an icon and count for each special kind, on the wave line (hover or tap), on each pin, and as a strip on the draft screen. The special mix is rolled at spawn with unseeded dice (`Game.Director.cs:301-335`; `audit-code-rules.md` B7): fix it per wave first so the card is true. | P0 | M |
| D3 | The first time a new enemy appears, one line says what it does and what answers it (Kingdom Rush, BTD6). | A toast and a one-time tip for spitters (wave 3), brutes (wave 4) and paired pushes (`Game.Director.cs:191-209`). Armoured, bloaters and screamers: no line (the only `Tip(` calls are listed in `audit-code-ux.md`; searched `Game.Director.cs` for the three names in `Tip`). | small | Three more lines, and the infected card of C8 to read them again. | P1 | S |
| D4 | Special waves flagged several steps ahead on a wave track (Plants vs. Zombies meter, Mindustry guardian warning, Brotato fixed elites). | The next wave's twist is named one wave ahead (`Game.Director.cs:249-250`, `Hud.cs:906`). No track beyond that. | small | A short track of the next five waves with twist marks, once twists are planned further ahead. | P2 | M |
| D5 | Timers and directions are always true (the Riftbreaker complaint). | The countdown runs to the start (`Hud.cs:904-910`); later pushes show their own countdown and "more to follow" (`Hud.Marks.cs:133`, `Game.Director.cs:230`). | none | Keep it so when twists are added. | - | - |
| D6 | The current goal and what is left are always visible and numeric (XAG 109; Mindustry). | Wave number, a bar and "N hostiles" (`Hud.cs:893-900`); post health with a percentage (`Hud.cs:834-837`, `Hud.cs:892`). | none | - | - | - |
| D7 | Messages stay long enough to read and can be read again (XAG 116). | Four toast lines, 5 s each, repeats merged (`Hud.cs:128-133`, `Hud.cs:795-808`). No history. Several lines are longer than the phone's two-line toast (`Assets/Resources/UI/Hud.uss:564-565`; list in `audit-code-ux.md` F12). | small | A MESSAGES list on the pause screen; shorten the long lines. | P1 | S |

### 2.5 Run summaries and stats screens

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| E1 | The summary always shows, including after Quit (Vampire Survivors changed quit to show it). | CORDON LOST with waves survived, kills, troops lost, time, commendations, cards taken, supply in and out, banked and the seed (`Hud.Menus.cs:392-433`). START AGAIN and QUIT TO TITLE reload the scene with no summary and no award (`Hud.Menus.cs:382-383`, `Game.cs:405-409`, `Game.cs:422`). Three different wave numbers describe one run: `wave - 1` here (`Hud.Menus.cs:422`), the wave reached for the best (`Meta.cs:59`). | small | Quit and restart go through `End`. One wave number everywhere. | P1 | S |
| E2 | Say why the run ended. No survivors game does; They Are Billions players and XAG 115 ask for it. A defence game has a clear story to tell. | not found: nothing on the end screen (`Hud.Menus.cs:418-433`) and nothing recorded about which side broke or what was hitting the post (searched `Game.cs`, `Ledger.cs` for `breach`, `cause`). Also `Docs/PLAYTEST.md` item 15. | large | Record the first wall lost each wave (side, time, what broke it) and damage to the post by kind over its last seconds. One sentence on the end screen, and a button that moves the view there. | P0 | M |
| E3 | Compare with the player's best and mark a new best (Mindustry, Vampire Survivors). | The best wave is one number on the title screen (`Hud.Menus.cs:249`, `Meta.cs:29`). Nothing on the end screen. `Docs/MENU_UI.md` stage 4 specifies `bestBefore` and a NEW BEST ribbon; not built (searched for `bestBefore`). | large | Build that part of stage 4. | P0 | S |
| E4 | One published score with named lines that add up (Slay the Spire; They Are Billions publishes its formula). | No score (searched `Assets/Scripts` for `score`: bot placement code only). | large | The score from the ledger that `Docs/GAME_DESIGN.md` 3.17 describes, shown line by line and live on the HUD in a ranked run. Score what stands at the end, not peaks (the They Are Billions lesson). | P0 | M |
| E5 | A row per unit type: count, kills, damage, damage per cost, the best row marked (Vampire Survivors results; Brotato damage last wave). | not tracked per kind: `horde.kills` is one total; shell kills by source exist for the bench line only (`Game.cs:901`, `Game.cs:976`). `trainedKind[]` counts men trained (`Game.Base.cs:164`). | large | Credit kills to the kind that made them; a table on the end screen and on THIS RUN, with "last wave" beside "run". | P1 | M |
| E6 | The next step is one press, in thumb reach, and a stray key cannot take it (BTD6 always offers a next step). | PLAY AGAIN and UPGRADES AND TITLE (`Hud.Menus.cs:413-414`). The screen takes input at once: Enter presses PLAY AGAIN on the first frame (`Hud.Menus.cs:415`, `Hud.Menus.cs:452`). | small | A 0.5 s guard, as on the draft. | P1 | S |
| E7 | Wave-by-wave history and graphs (StarCraft II co-op players ask for it). | The ledger keeps a row per wave (`Ledger.cs:19-29`); the end screen prints run totals only (`Ledger.cs:76-84`). | small | A collapsed wave table: income, spend, clear time, peak alive. | P2 | S |
| E8 | Look at the board as it stood at the end (BTD6 Review Map). | not found. The end screen covers the field (`Hud.Menus.cs:394`). | small | A VIEW FIELD button that hides the report. | P2 | S |
| E9 | The seed and settings are printed and can be copied; retry on the same seed (Slay the Spire). | The seed is printed (`Hud.Menus.cs:429`); every run takes a fresh one (`Game.cs:126-127`). No copy, no retry on it. | small | Copy button; "same city again" for unranked play. | P2 | S |

### 2.6 Settings

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| F1 | Reachable from the title and from pause, applied live, always saved (GAG basic; settings checklist). | SETTINGS on both menus (`Hud.Menus.cs:283`, `Hud.Menus.cs:381`), applied on press. Values are written with `PlayerPrefs.Set...` and no `Save()` (`Hud.Menus.cs:229-233`, `Ui.cs:179`, `Ui.cs:188`); `Save()` is called only in `Meta.cs:38` and `Meta.cs:60` and `Intro.cs:67`, so a setting changed before the tab closes may be lost (not tested). Cut roofs and Street view are not saved (`Hud.Menus.cs:237-238`). | small | `PlayerPrefs.Save()` after every change. | P1 | S |
| F2 | Master, music, effects and voice or alert volumes, with a sample while dragging (BTD6, Mindustry, GAG basic). | One "Sound" row: OFF, LOW, MEDIUM, FULL on a single gain (`Hud.Menus.cs:226-230`, `Sfx.cs:11`). Separate gains exist as constants and are not exposed (`Sfx.cs:287` screams, `Sfx.cs:318` voice). No music in the game (searched `Sfx.cs` for `music`). The default 0.8 lights MEDIUM (`Hud.Menus.cs:226`). | large | Sliders for Master, Effects, Announcer and Screams (the owner's 20% scream level becomes the default, not a constant). Play a sample on release. | P1 | S |
| F3 | Graphics preset plus a frame cap, an effects amount and a gore option (BTD6 Effects Scale, Riftbreaker, Mindustry, Vampire Survivors). | AUTO, HIGH, MEDIUM, LOW (`Hud.Menus.cs:231`, `Ui.cs:151-183`); Auto steps render scale and shadows by frame time and remembers where a phone settled (`Ui.cs:215-234`). Web only (`Ui.cs:153`). No frame cap choice (`Game.cs:109`), no effects or gore option; bodies lie 18 s, up to 6,000 (`ZombieHorde.cs:14-16`). | small | Add "Frame rate: 30 / 60 / FREE" and "Blood and bodies: FULL / LESS / OFF". | P1 | S |
| F4 | Every key can be rebound, with conflict warnings and a reset; prompts show the bound key (BTD6, Riftbreaker; They Are Billions is criticised for lacking it). | not found (searched all scripts for `rebind`, `InputAction`, `binding`). Keys are read straight from `Keyboard.current` (`RtsController.cs:383-440`, `CameraRig.cs:151-163`). | large | One key table that `RtsController`, `CameraRig` and the key labels read; a CONTROLS page that edits it. | P1 | M |
| F5 | Camera pan and zoom speed, edge-scroll switch (settings checklist). | Fixed pan and turn (`CameraRig.cs:161-162`, `CameraRig.cs:189`). Edge scroll only in full screen, 6 px margin, no switch (`CameraRig.cs:168-174`). | small | Two sliders and a switch. | P2 | S |
| F6 | Screen shake as a 0 to 100% slider (Mindustry; XAG 117 requires it to be adjustable). | Shake on blasts and demolitions, scaled by distance (`CameraRig.cs:132-138`, `Fx.cs:377`, `Game.Lots.cs:292`, `Game.Lots.cs:308`). No setting. | small | A multiplier in `CameraRig.Shake`. | P1 | S |
| F7 | Reduced flashes and reduced motion, starting from the device's own setting (Vampire Survivors toggle; XAG 118; MDN `prefers-reduced-motion`). | A full-screen flash on every banner and at the end (`Hud.cs:787`, `Hud.Menus.cs:431`), a fade pulse on every state change (`Hud.cs:741`). No switch (searched for `reduce`, `motion`, `prefers-reduced`). `Docs/MENU_UI.md` section 7 plans `.calm`; not built. | small | "Motion: FULL / REDUCED": no flash, no shake, fades only. Read the media query once on first launch. | P1 | S |
| F8 | Text and interface scale up to 150 to 200% (XAG 101; Brotato font slider). | Interface size SMALL, NORMAL, LARGE (0.86, 1, 1.18), desktop only (`Hud.Menus.cs:235-239`, `Ui.cs:64`, `Ui.cs:104`). A phone is fixed at 1 unit to 1.0 to 1.3 CSS px with an 11 unit floor (`Ui.cs:113`, `Docs/MOBILE_UX.md:54-56`); one 9 unit label remains (`Assets/Resources/UI/Hud.uss:384`). | small | Add EXTRA LARGE on desktop; check the 9 unit label. | P2 | S |
| F9 | Nothing essential by colour alone; shapes first, palettes second (XAG 103, GAG). | Most states carry words. Colour only: infected red against troops green on the minimap (`Minimap.cs:70-89`), ghost cells (`RtsController.Site.cs:224-227`), health bars red to green (`Hud.cs:837`, `Hud.cs:943`). No palette option. | small | Different dot shapes on the minimap; the hatch of B1; a notch on low health bars. | P1 | S |
| F10 | A switch for tips, and the tutorial can be replayed (BTD6 Game Hints, Mindustry). | "Goals and tips" turns the NEXT line and the one-time tips off together (`Hud.Menus.cs:232`, `Hud.Next.cs:25`); "Opening film: EVERY RUN" replays the film (`Hud.Menus.cs:233`). | none | - | - | - |
| F11 | Left-handed mirror and an edge-padding slider on phones (Mindustry). | Safe-area insets are read automatically (`Ui.cs:119-120`). No mirror, no manual padding. | small | Later, if phone players ask. | P2 | M |
| F12 | Assist sliders that label the run and keep it off the board (Brotato). | not found. | small | Unranked only, after ranked exists. | P2 | M |
| F13 | Labels show their state. | "Full screen: TURN ON OR OFF" shows no state (`Hud.Menus.cs:240`). | small | Show ON or OFF. | P2 | S |

### 2.7 Mobile touch conventions

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| G1 | Hit areas of 44 pt (Apple) or 48 dp (Android) with 8 px between; XAG asks more for games; WCAG's floor is 24 px. | The phone rule is 40 units with 4 between (`Docs/MOBILE_UX.md:54-56`); a unit is 1.0 CSS px at 812 x 375 (`Ui.cs:113`). Top-bar tools 40 x 40, chips 52 x 44, tabs 64 x 44, cards 64 x 60, strip buttons 44 high, queue slots 38 x 40, compass 40 x 40, settings options 42 high (`Assets/Resources/UI/Hud.uss:554`, `591`, `586`, `619`, `632`, `648`, `559`, `460`). | small | Raise the floor to 44 units, and to 48 for pause, speed, CALL NOW, the order row and the strip. Queue slots to 44. Check in CSS px on a real phone. | P1 | M |
| G2 | Switch on pointer type, not window width (web.dev; CrazyGames). | `(pointer: coarse)` decides the phone layout (`Assets/Plugins/WebGL/Horde.jslib:11`, `Ui.cs:33`, `Ui.cs:108-110`); the last input used decides the wording (`Ui.cs:201-214`). | none | - | - | - |
| G3 | Controls inside the safe area, backdrops full bleed (Apple, Android, MDN `env()`). | `viewport-fit=cover` and the four insets are passed in (`Tools/web/page/index.html:5`, `index.html:20`, `index.html:45-48`, `Ui.cs:119-120`); menus and HUD are inset (`Hud.Menus.cs:514-524`). | none | - | - | - |
| G4 | One orientation done well, with a clear card for the other (Mindustry Lock Landscape; Poki wants portrait for its portal). | A "turn your phone" card in portrait on touch devices (`index.html:18-21`, `index.html:27`); landscape lock is asked for in full screen (`index.html:56`). | none | A portrait layout only if a portal demands it. | - | - |
| G5 | Frequent actions in the bottom corners, read-only status along the top (Clash Royale, Mindustry, Hoober's study). | Army chips, tabs, order row and drawer on the bottom edge (`Hud.cs:146-159`, `Docs/MOBILE_UX.md` section 3); status, speed and pause along the top (`Hud.cs:87-126`). | none | - | - | - |
| G6 | Nothing depends on hover; long press gives detail (GAG basic, XAG 114). | Any button held for 0.45 s shows its sheet (`Ui.cs:369`, `Ui.cs:391-396`, `Hud.Phone.cs:142-172`); mouse words are rewritten for touch (`Hud.Phone.cs:157-161`, `Hud.Menus.cs:20-25`). | none | - | - | - |
| G7 | One finger pans, two zoom and turn, tap selects and orders, and every gesture has a button twin (Mindustry, Apple gestures, WCAG 2.5.7). | Tap, double tap, hold, drag from a soldier, hold then drag for a box, two fingers for the view (`RtsController.cs:654-757`, `Docs/MOBILE_UX.md` section 4). ALL, IDLE, kind and group chips replace the box (`Hud.Phone.cs:24-70`); the minimap replaces a pan (`Minimap.cs:24-27`). | none | - | - | - |
| G8 | Buttons act on release and a slide off cancels (XAG 107). | `Btn` acts on pointer-up inside itself (`Ui.cs:398-409`). | none | - | - | - |
| G9 | The page does not select text, open menus, zoom or leave by a stray gesture (CrazyGames). | `user-select: none`, `touch-action: none`, context menu and gestures blocked, a leave warning while a run is on (`index.html:5`, `index.html:11`, `index.html:33-38`). | none | - | - | - |
| G10 | Interface at native sharpness, scene scaled; pixel ratio capped; quality drops by itself when frames run long (Unity Web docs, Android vitals). | Pixel ratio capped at 2 (`index.html:71`); the interface is drawn at screen resolution and the scene's render scale steps down on Auto (`Ui.cs:151-173`, `Ui.cs:215-234`). No 30 fps battery mode (see F3). | none | - | - | - |
| G11 | A run survives a phone call or a discarded tab: save at each wave, offer Resume (Clash Royale rejoin, Mindustry autosave). | not found (searched for `checkpoint`, `SaveRun`, `resume`). The page warns before leaving (`index.html:38`). | large | Save at every wave boundary and offer RESUME on the title. A resumed run is unranked unless the server can check it. | P1 | L |
| G12 | A short tick on placing and on a breach, with an off switch (Apple haptics; MDN vibrate). | not found (searched for `vibrat`). | small | Android browsers only, off by default. | P2 | S |
| G13 | Support calls sit on the surface with a recharge wipe (Kingdom Rush ability portraits). | SUPPORT cards with a cooldown fill and seconds (`Hud.cs:326-338`, `Hud.cs:1001-1004`), inside a drawer on a phone: two taps. | small | A ready call could show as a pill on the right edge, like BUILD DEPOT. | P2 | S |

### 2.8 Onboarding without text walls

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| H1 | Into play in one press, no menu tour (CrazyGames, Poki, Clash Royale; George Fan: do, not read). | A first-time player's title opens on the HOW TO PLAY page, a goal line and three columns of keys (`Hud.Menus.cs:285`, `Hud.Menus.cs:160-171`). PLAY then runs the opening film, skippable by holding (`Game.cs:385`, `Intro.cs:233`), then 45 s to wave 1. | small | Open on PLAY with the goal line under it; keys stay one press away. | P1 | S |
| H2 | The download is small enough that most visitors reach play (Poki: 40 MB loaded in 29.5 s and half the visitors left; CrazyGames caps the first download at 50 MB). | The web build on disk (`Builds/Web/Build`, 8 December): `Web.data.br` 63.3 MB and `Web.wasm.br` 7.9 MB, about 71 MB before the title. A name, a real bar and a note show while it loads (`index.html:26`, `index.html:39`, `index.html:72`). The deployed copy was not measured. | large | Measure click to title on a mid phone. Then cut: audio and texture compression, strip unused engine modules, load later content after the first wave. | P1 | L |
| H3 | One prompt at a time, tied to the real control, gone when the thing is done, about eight words (George Fan; Mindustry; Apple). | The NEXT line: one step at a time with its price, pressing it starts the step, it moves on when done and waits during a fight (`Hud.Next.cs:27-40`, `Hud.Next.cs:103-255`). Steps run 8 to 14 words (`Hud.Next.cs:112`, `Hud.Next.cs:118`). Nothing points at the control itself. | small | Pulse the tab or card the step names. Trim the long lines. | P1 | S |
| H4 | Tips appear when the player needs them, once, and can be read again (Diplomacy is Not an Option advice system; George Fan's adaptive messages). | Ten one-time tips keyed to events (`Hud.cs:389`, `Hud.cs:888`, `Hud.cs:963`, `Hud.cs:1031`, `Game.Director.cs:206-208`, `Game.Build.cs:479`, `Hud.Works.cs:116`, `Hud.Works.cs:177`). A tip is marked seen when queued, a fourth waiting tip is dropped, and its ten seconds run down while hidden under a banner, draft or card (`Hud.Next.cs:43-52`, `Hud.Next.cs:223`, `Hud.Next.cs:240`). No place to read one again. | small | Count down only while shown; mark seen when first drawn; list seen tips under HOW TO PLAY. | P1 | S |
| H5 | The first wave shows the game working; the second asks for one obvious action; new threats arrive alone (Kingdom Rush, Plants vs. Zombies, BTD6 tutorial quest). | Waves 1 and 2 are held by the starting riflemen with no order, and wave 3 is the first two-sided attack (`Docs/PLAYTEST.md` "Is it too easy?", items 13 and 14). Spitters and brutes do arrive one wave apart with a line each (`Game.Director.cs:191-196`). | small | Give wave 2 a small second push so the split is taught before wave 3. Bench it before shipping. | P1 | M |
| H6 | Touch and mouse get their own words (Mindustry). | Yes, in the NEXT line, the key lists and the sheets (`Hud.Next.cs:112`, `Hud.Menus.cs:14-25`, `Hud.Phone.cs:157-161`). | none | - | - | - |
| H7 | The control list is complete and findable. | HOW TO PLAY on title and pause (`Hud.Menus.cs:282`, `Hud.Menus.cs:380`). Missing from the mouse list: P, I, backquote, group keys, Delete, Shift and Alt clicks, double click, arrows, right-click repeat (`Hud.Menus.cs:14-19` against `RtsController.cs:383-440`). | small | Add them, generated from the key table of F4. | P1 | S |
| H8 | A lesson on the first defeat (BTD6 first-loss tutorial). | not found. | small | Covered by the cause line of E2. | - | - |
| H9 | No sign-in or name before play (Clash Royale, Apple onboarding). | None is asked (no account code: searched for `UnityWebRequest`, `login`). | none | Keep it so when ranked arrives: ask for a name at the first posted score. | - | - |

### 2.9 Hit feedback, screen shake, damage numbers and other juice

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| J1 | Every shot and kill registers: muzzle flash, tracer, impact, flinch, bodies and marks that stay (Nijman). | Tracers, muzzle flashes, blood, blasts, scorch marks (`Fx.cs:192-240`, `Fx.cs:296-377`); infected flinch when hit (`ZombieHorde.cs:484`); bodies lie 18 s (`ZombieHorde.cs:14-16`). | none | - | - | - |
| J2 | Shake only for big events, capped so many small ones cannot stack (Eiserloh's trauma model). | Only blasts and demolitions shake, scaled by size and distance (`Fx.cs:377`, `CameraRig.cs:132-138`). Each adds its own impulse with no cap (`CameraRig.cs:137`), so a mortar ring or an airstrike stacks. | small | One trauma value, clamped, squared, times the setting of F6. | P1 | S |
| J3 | Damage numbers off, or big hits only (BTD6 has none; survivors games offer a switch). | None in the game (searched for `damage number`, `floating`, `Popup`). The AC-130 counts kills (`Hud.Menus.cs:560`). | none | Do not add per-hit numbers (section 4). | - | - |
| J4 | The game answers an order on the same frame: ring, ping, voice, a pressed state (Jonasson and Purho; Swink). | Selection rings (`RtsController.cs:372-378`), a ground ping (`Fx.cs:474`, `RtsController.cs:740`, `RtsController.cs:755`), an acknowledgement (`Sfx.cs:279`), a pressed class on every button (`Ui.cs:389`), a click on menu items (`Hud.Menus.cs:61`). | none | - | - | - |
| J5 | Each kind of event has its own sound, and alerts for the wall are distinct (Kingdom Rush; They Are Billions warning music). | Horn and announcer at wave start (`Game.Director.cs:226-227`), announcer lines with repeat gaps (`Sfx.cs:345`), buy, deny, place, click (`Sfx.cs:13`). A wall, nest or mortar falling makes no alarm, toast or line (`Game.cs:982-1003` raises one only for the post and for buildings). No music. | small | A "wall down" sound and pin (row T7). Music layers are a later, larger job. | P1 | S |
| J6 | The biggest animation is saved for rare, earned moments and can be skipped (Vampire Survivors chests). | Banners for a wave repelled and for the AC-130's tally (`Game.Director.cs:250`, `Spectre.cs:630`). A rare or elite card arrives like any other (`Hud.Menus.cs:340-368`). | small | A short sting and edge sweep for ELITE cards and for a wave held with no wall lost. | P2 | S |
| J7 | Counters roll and bars ease; interface motion does not block input (juice talks; CrazyGames no button delays). | Supply rolls, the post bar eases, banners scale in over 0.3 s, all on unscaled time (`Hud.cs:832-837`, `Hud.cs:788`). | none | - | - | - |
| J8 | In a crowd, threats and health are drawn on top, and the player can thin their own effects (Brotato, Riftbreaker). | The graphics tier lowers the horde's detail (`Ui.cs:173`). No effects amount and no highlight option (searched `Fx.cs`, `Hud.Menus.cs` for `density`, `highlight`, `outline`). | small | Covered in part by F3. An outline for special infected is worth a test. | P2 | M |
| J9 | Flashes stay under about three a second over a fifth of the screen (XAG 118). | A 0.22 alpha flash for 0.14 s on each banner, 0.55 at the end (`Hud.cs:787`, `Hud.Menus.cs:431`). Blast light in the world was not measured. | small | Covered by F7; measure an airstrike on a packed street once. | P1 | S |

### 2.10 Menu polish and transitions

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| K1 | Play is one press from the title; the home screen has few, fixed entries (BTD6, Clash Royale). | PLAY, UPGRADES, HOW TO PLAY, SETTINGS and the best wave (`Hud.Menus.cs:270-288`). | none | A RANKED entry joins it later (section 2.12). | - | - |
| K2 | Back closes exactly one layer; menus work by keys; the place in the menu is lit (XAG 112; settings checklist). | Esc closes the draft, the tree, a placing mode, a card, then pauses (`RtsController.cs:385-394`). Arrows, W and S, and Enter work the menus with the item lit (`Hud.Menus.cs:98-105`, `Hud.Menus.cs:435-453`). With a building picked, Esc first cancels its last queued man (`RtsController.cs:391`). No gamepad (searched for `Gamepad`). | small | Esc closes the card before it touches the queue. | P2 | S |
| K3 | A sound and a quick, non-blocking transition on every menu action (Vampire Survivors; Apple). | A click on each item (`Hud.Menus.cs:61`), a 0.3 s fade between states (`Hud.cs:741`, `Hud.cs:767-773`). The FIELD KIT front end of `Docs/MENU_UI.md` is specified and not built (searched for `Front.uss`, `Hud.Front.cs`, `UiFx`). | none | FIELD KIT is the polish pass; this document does not change it. | - | - |
| K4 | Every desktop button shows its name and key on hover (StarCraft II). | Keys are printed on cards, tabs and offers (`Hud.cs:270`, `Hud.cs:277`, `Hud.cs:372`, `Hud.Menus.cs:320`). A hover plate exists for deck cards, REPEAT and research (`Hud.cs:373`, `Hud.cs:513`, `Hud.cs:1013-1021`). None for speed, full screen, STATS, pause, CALL WAVE, BUILD DEPOT, REBUILD ALL, the order buttons, the army chips or the post bar: the held sheet is finger-only (`Ui.cs:391`). | small | The held sheet also opens on mouse hover after a short wait, with the key in it. | P1 | S |
| K5 | Locked things say how to unlock them in one line (Kingdom Rush mode cards). | A padlock, the missing building, a toast and the tech path (`Hud.cs:384-391`, `Hud.cs:1001`). | none | - | - | - |
| K6 | Confirm only what cannot be undone, and name the action (Clash Royale, Mindustry, Apple). | Demolish asks twice and names the refund (`Hud.Works.cs:287-295`); city demolition names the losses (`Hud.Works.cs:369-388`). Quit is row A5; Remove is row B8. | none | - | - | - |
| K7 | Words and colours never contradict the game (Brotato's patch list). | Cards that buy one man describe squads ("Four riflemen", `UnitSpec.cs:21-25`, shown at `Hud.cs:1018-1020`); FORCE FULL shows from two below the limit (`Hud.cs:885-887`, `Hud.cs:1012`); two button sets carry the same key numbers when a building card is open (`Hud.cs:372`, `Hud.Works.cs:56`); more in `audit-code-ux.md` F9, F10, F12. | small | One pass over those lists. | P1 | S |
| K8 | A short card before the run: rules and the record to beat (Kingdom Rush briefing; Vampire Survivors stage modifiers). | PLAY starts the run at once (`Hud.Menus.cs:290-295`). | small | Needed when ranked exists (L1); not before. | P1 | S |

### 2.11 Troop control and alerts (RTS conventions)

The owner's topic list has no row for these, but 14 of the practices are about them and RTS players judge a game on them in the first minute.

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| T1 | One key selects the whole army; a chip does it on touch (They Are Billions F2, Mindustry). | F (`RtsController.cs:416`); ALL chip, double tap centres (`Hud.Phone.cs:26-27`). | none | - | - | - |
| T2 | Control groups: assign, recall, double-press to centre (They Are Billions, StarCraft II). | Shift or Ctrl + 1 to 9 sets, Alt + 1 to 9 recalls, twice centres (`RtsController.cs:428-456`); digits alone press cards. Touch has group chips (`Hud.Phone.cs:38-70`); a mouse has none (`Hud.Phone.cs:44`, touch-only) and the keys are not in the list (`Hud.Menus.cs:14-19`). | small | Show the group chips for a mouse too; list the keys. | P1 | S |
| T3 | Select all of a type by double click or a chip (They Are Billions, StarCraft II). | Double click or double tap (`RtsController.cs:826`, `RtsController.cs:935`); kind chips with counts (`Hud.cs:470-481`). | none | - | - | - |
| T4 | Attack-move as the safe default, plus hold, stop, patrol and Shift queues (They Are Billions Q, StarCraft II). | Move, line up, stop (X), fall back (G), take a roof (`RtsController.cs:413-414`, `RtsController.cs:521-529`, `Hud.cs:454-460`); Shift + right-click queues up to eight points (`RtsController.cs:987`, `Unit.cs:190-194`). Only Assault troops and trucks fire while moving (`Unit.cs:622`). Attack-move and patrol: not found (searched `RtsController.cs`, `Unit.cs` for `patrol`, `AttackMove`). | large | Attack-move: troops halt and fight when infected come into reach, then go on. A + click on desktop; the default tap on a phone, with a MOVE ONLY chip for retreats. | P1 | M |
| T5 | An idle badge with a count that cycles through idle units (StarCraft II F1). | IDLE chip on touch only (`Hud.Phone.cs:30-31`, `Hud.Phone.cs:90`); `SelectIdle` has no key (`RtsController.cs:143`; only callers are the chip). Idle buildings have a NOT TRAINING chip and backquote for both (`Hud.Next.cs:277-312`, `RtsController.cs:419`). | small | Show the IDLE chip for a mouse and give it a key. | P1 | S |
| T6 | Rally points with a flag and a line (Age of Darkness, StarCraft II). | A card button, right-click with a trainer picked, a flag; onto a building or a soldier too (`Hud.Works.cs:272`, `RtsController.cs:510`, `RtsController.Site.cs:377-396`). New men otherwise join the line by the post (`Docs/PLAYTEST.md` fix 6). | none | - | - | - |
| T7 | One press takes the view to the latest alert; the wall breaking is always one of them (StarCraft II Space, Diplomacy is Not an Option Enter, They Are Billions alert icon). | Red pins at the screen edge with words; pressing one goes there and opens the card (`Hud.Marks.cs:144`, `Hud.Marks.cs:172-219`); up to four alarms of 6 s (`Game.Build.cs:465`). Raised for the post and for buildings (`Game.cs:985-1003`), not for a wall, nest or mortar. No key. | large | Raise "WALL DOWN" and "GUN LOST" with a side, merged per stretch of wall. A key (Enter) jumps to the newest alarm. | P0 | S |
| T8 | Alerts are merged, ranked and capped (the Riftbreaker complaint). | Four alarms at most (`Game.Build.cs:465`), announcer lines have repeat gaps (`Sfx.cs:345`), equal toasts merge (`Hud.cs:799-800`). | none | Keep the cap when T7 adds alarms. | - | - |
| T9 | The minimap shows the front and alarms and takes orders (They Are Billions, Age of Darkness, StarCraft II). | Click or drag moves the view; infected, pushes, survivors, crates, own buildings, troops and the view box are drawn (`Minimap.cs:24-27`, `Minimap.cs:64-97`). No orders through it and no alarm marks (searched `Minimap.cs` for `alarm`, `Send`). | small | Flash alarms on it; right-click orders later. | P2 | M |
| T10 | Camera bookmarks and a way back to north (Diplomacy is Not an Option F6 to F8). | H returns to the post (`RtsController.cs:417`). `North()` is called only by the touch compass (`Hud.Phone.cs:129`), so a mouse cannot reset a turn. Bookmarks: not found. | small | H also faces north; bookmarks later. | P2 | S |
| T11 | Production queues and repeat (StarCraft II). | A queue of five, a slot press cancels, REPEAT and right-click repeat (`Hud.Works.cs:82`, `Hud.Phone.cs:198-228`). | none | - | - | - |

### 2.12 Leaderboard and ranked presentation

Nothing in this group exists yet. Searched `Assets/Scripts` for `ranked`, `leaderboard`, `season`, `score`: one comment (`Game.cs:126`) and bot code. `Docs/GAME_DESIGN.md` 3.17 describes the rules; `research-backend.md` proposes the server. The rows say what the screens must show when it is built.

| # | What leaders do | What HORDE.EXE does now | Gap | Fix | Pri | Eff |
|---|---|---|---|---|---|---|
| L1 | Ranked is a switch before the run, with a card that lists what changes: no bought power, the seed rule, the pause and speed rule, the attempt count (BTD6, They Are Billions, Slay the Spire). | not found. Permanent perks apply to every run (`Meta.cs:42-51`); web and desktop run different limits (`Game.cs:123-124`). | large | `Game.ranked` and one `Meta.Off`; a RANKED entry on the title that opens the rule card; a RANKED tag and live score on the HUD. | P0 | M |
| L2 | Everyone plays the same run: shared seed, same drafts, a stated attempt limit (They Are Billions weekly challenge, Slay the Spire Daily Climb). | A fresh seed each run (`Game.cs:126-127`). The seed fixes the city, pushes and drafts only (`Rng.cs:3-4`); the fight uses unseeded dice, and three bench runs on one seed gave three results (`audit-determinism.md` section 2). | large | The determinism work in `audit-determinism.md` section 4.2. Until then call a board "same conditions", not "same run". | P0 | L |
| L3 | The board opens on the player's own row with neighbours, percentile and the gap to the next band; season, all-time and friends tabs; a reset countdown (Facebook guidance, BTD6, Clash Royale, Nakama). | not found. | large | One screen, one press from the title and the end screen. Rows 48 px on a phone. | P0 | M |
| L4 | Scores are provisional until checked, and each entry shows its state; removed runs give a calm reason and a contact (speedrun.com, BTD6 flagging, Chess.com, Epic rules). | not found. Replay checking is not possible today (`audit-determinism.md` verdict); the ledger supports plausibility bounds only. | large | States on every row: Verifying, Verified, Under review, Removed (owner sees why). One line under the board saying what is checked. Claim only what the server does. | P0 | M |
| L5 | A run that cannot count says so before it starts (custom settings in Slay the Spire and Brotato are labelled). | Tune knobs exist under the `Horde.` prefix (commit `12bdb02`); debug keys are off in the web build (`RtsController.cs:422-426`). No ranked guard. | large | Ranked refuses to start, with the reason, when any knob is off default. | P0 | S |
| L6 | Seasons on a fixed clock, new runs locked out shortly before the close, an all-time best that never resets, a one-screen recap (BTD6, Clash Royale, Apple Game Center). | not found. | large | Calendar seasons with the countdown on the RANKED button. | P1 | M |
| L7 | A reachable goal for everyone: percentile bands or named leagues, and a small cohort to win (BTD6 bands and boards of 100; Clash Royale leagues). | not found. | large | Bands from the season board; the end screen shows the score needed for the next band. | P1 | M |
| L8 | Tie-breaks are published on the board (BTD6, Slay the Spire 2). | not found. | large | Wave, then score, then game time; printed under the board. | P1 | S |
| L9 | Season rewards are cosmetic and arrive by themselves (Clash Royale badges). | not found. | small | A badge beside the name. No lose-it-if-unclaimed rule. | P2 | S |

Two things the audits found that a ranked board depends on and that are not interface work: every run must end and the bound must be known (`audit-difficulty.md`), and the exploits in `audit-code-rules.md` section B (free undo, renewable building walls, instant repair, sealed doors) must be closed before a score means anything.

---

## 3. Work items, ranked

P0 first, then P1. Each names the code to touch and how to check it. "Phone" means the web build on a real phone, or the Editor with `Ui.TestDpr = 2`, `Ui.TestTouch = true` and the insets from `Docs/PLAYTEST.md`.

### P0

1. **Guard the three stray-key traps** (A7, A8, E6). S.
   - `RtsController.Keys` (`RtsController.cs:383`): after the Esc and P block, return while `Intro.Running`. In the draft branch (`:397-401`) ask the HUD first.
   - `Hud.Menus.cs`: a `public bool DraftReady` from `draftAt` and `DraftGuard`; set `draftAt` in `ShowDraft` whenever the offers change, not only when the screen opens (`:342`). `ShowEnd` stamps a time and `UpdateMenus` ignores Enter for 0.5 s after it (`:452`).
   - Check, desktop: hold Space through the film and see wave 1 still on its timer; press 1 the instant a draft opens and see no card taken; earn two drafts at once and double-press 1; mash Enter as the post falls. Phone: double-tap a card with two drafts owed.

2. **Pause when the player is away** (A4, A13). S.
   - `Game.cs`: `OnApplicationFocus(false)` and `OnApplicationPause(true)` call `TogglePause()` when Playing, not Held, no AC-130.
   - `Tools/web/page/index.html`: a `visibilitychange` and `fullscreenchange` listener that calls into the game (`SendMessage`), and `Assets/Plugins/WebGL/Horde.jslib` if a query is needed. Mute in `Sfx` while hidden.
   - Check, web build: switch tabs mid-wave for 30 s and come back to the pause menu with the same hostile count. Phone: lock the screen mid-wave, unlock, and the run is paused with sound back after one tap.

3. **Constant simulation step** (A2). M.
   - `Game.Update` (`Game.cs:1639-1649`): an accumulator that runs `Step(1/60f)` while time is owed, capped per frame. `Gunship.cs:94` and `Spectre.cs:267` take the same step. See `audit-code-rules.md` A1 and C6.
   - Check: the bench on one seed at 1x and 3x gives clear times and kills within bench noise. In the Editor at `Application.targetFrameRate` 30 and 144, count an Assault trooper's shots over 10 s. Phone: a 3x wave should fall no slower than at 1x.

4. **Freeze and command** (A3, A6). M.
   - `Game.cs`: a `frozen` flag beside `state`; `Pace()` (`:526`) sets time scale 0 and `Update` skips `Step`; `rig.inputEnabled` stays on. `TogglePause` keeps opening the menu on Esc; P and the top-bar button freeze.
   - `RtsController.Update` (`:349`) keeps reading orders while frozen. `Hud.cs`: a PAUSED band in `stack`, with MENU and RESUME on a phone. `Spectre.cs`: P pauses the station.
   - Ranked: frozen blocks orders, as `Docs/GAME_DESIGN.md` 3.17 says, and the rule card states it.
   - Check, desktop: freeze mid-wave, draw a wall, queue two men, order a squad, unfreeze, and all three happen. Phone: freeze, place a Depot with BUILD, resume. In the AC-130, P stops the station clock.

5. **Wall-down alarms and a jump key** (T7, J5). S.
   - `Game.DamageStructure` (`Game.cs:982-1016`): when a wall, nest or mortar dies, `Raise(pos, "WALL DOWN")` or "GUN LOST", at most one per side every few seconds; record it for item 7. A line for `Sfx.Say`.
   - `RtsController.Keys`: Enter moves the view to the newest alarm. `Minimap.cs`: flash it.
   - Check: let a push chew a sandbag line while the view is elsewhere; a red pin, a sound and a minimap flash appear, and Enter or a tap on the pin goes there. Twenty pieces lost in a row give one alarm, not twenty.

6. **The next-wave card** (D2, D3). M.
   - `Game.Director.cs`: fix each wave's special mix when it is planned (`PlanWave`, shares at `:301-335`) from the seeded per-wave dice, and keep it as a `Forecast` (total, per push, per kind).
   - `Hud.cs` `Refresh` (`:904-907`): the wave line opens the card on hover or tap. `Hud.Marks.cs` `PinAt` (`:134`): the pin shows its count before the push starts. `Hud.Menus.cs` `ShowDraft`: a NEXT WAVE strip under the cards. `TellNext` (`Game.Director.cs:201-209`): lines for armoured, bloaters and screamers.
   - Check: read the card in a break, then count what arrives (the wave log already prints the mix). Phone: the strip fits under three cards at 812 x 375 and the pin text does not overlap its neighbour.

7. **An end screen that explains the run** (E1, E2, E3, A5). M.
   - `Game.cs`: `bestBefore` set in `End` before `Meta.Award` (`:422`); a small record of the last breach (side, wave, time, what broke it) and of damage to the post by kind over its last ten seconds, filled in `DamageStructure`.
   - `Hud.Menus.cs` `BuildEnd` and `ShowEnd` (`:392-433`): a cause sentence, NEW BEST or "best: wave N", one wave number. `Risky` (`:76-87`) for START AGAIN and QUIT TO TITLE calls `End` first and its confirm reads "End this run? +N commendations".
   - Check: lose to a west breach and read "West wall broken in wave N by brutes; post fell M s later". Beat the best and see NEW BEST; do worse and see the best. Quit at wave 5 and see the summary and the award. Phone: buttons clear of the home bar.

8. **Score** (E4). M.
   - A new `Score.cs` that totals named lines from `Ledger.rows`, the wave reached and the end state, as `Docs/GAME_DESIGN.md` 3.17 sets out; shown on the end screen line by line.
   - Check: the lines add up to the total on ten bench runs; run the bench's strongest policies and look for a term that can be farmed.

9. **Ranked switch, rule card and guard** (L1, L5, K8). M.
   - `Game.cs`: `ranked`; `Meta.cs`: `Off` used by `Apply`, `Award` and `FreeRerolls`; web limits forced on every platform. `Hud.Menus.cs` `BuildTitle`: a RANKED item whose page is the rule card.
   - Check: with perks bought, a ranked run starts with base supply and no free reroll; with a tune knob set, RANKED says why it will not start.

10. **Board, states and determinism** (L2, L3, L4). L, and it waits on the server.
    - The screens: a board page in `Hud.Menus.cs` opened from the title and the end screen; "Score submitted: verifying" on the end screen.
    - The engine work is listed in `audit-determinism.md` section 4.2 and the server in `research-backend.md`.
    - Check: with a stub server, the board opens on the player's row with five above and below on desktop and phone, and a removed run shows its reason to its owner only.

### P1

11. **Settings pack** (F1, F2, F3, F6, F7, J2, J9). M.
    - `Ui.cs`: a slider control beside `Choice`. `Hud.Menus.cs` `SettingsPage` (`:223-242`): Master, Effects, Announcer, Screams; Frame rate; Blood and bodies; Shake; Motion. `PlayerPrefs.Save()` in every setter.
    - `Sfx.cs`: gains become settings (`:11`, `:287`, `:318`). `CameraRig.Shake` (`:132-138`): clamped trauma times the setting. `Hud.cs` `Pulse` (`:762`) and `BannerRoutine` (`:787`): no flash when Motion is REDUCED. `Game.cs:109`: the cap. `index.html`: pass `prefers-reduced-motion` once.
    - Check: each slider is heard or seen at once; close the tab straight after a change and it holds; with Shake at 0 an airstrike does not move the view. Phone: the page scrolls and every control is 44 units high.

12. **Numbers for troops and infected** (C8). M.
    - `Hud.cs` card facts (`:292`) and `CardInfo` (`Hud.Phone.cs:168`): health, damage, reach, rate from `UnitSpec` and the run's multipliers. `UpdateInfo` (`Hud.cs:547`): a panel for picked troops. `RtsController.Click` (`:923`) and `Tap`: a press on an infected opens its card.
    - Check: the numbers on the Rifleman card match `UnitSpec.cs` times the run's cards; tap a brute on a phone and read its health for this wave.

13. **Draft cards with real numbers** (C1). M.
    - `Upgrades.cs` `Stats` and `Preview` (`:105-164`) return a value pair and a direction; `Hud.Menus.cs` `ShowDraft` (`:355-357`) colours them and adds who is reached (`Game.Fields` already knows).
    - Check: Match Ammunition reads "Rifle damage 12 > 15  ·  6 riflemen"; Glass Cannons shows a green line and a red one.

14. **Attack-move, and idle for a mouse** (T4, T5, T2). M.
    - `Unit.cs`: a march that halts to fight (`:622` area). `RtsController.cs`: A + click; on touch the default tap, with a MOVE ONLY chip in the order row (`Hud.cs:446-467`). `SelectIdle` on a key; IDLE and group chips shown for a mouse (`Hud.Phone.cs:26-60`, drop `touch-only`).
    - Check: send riflemen through a street of sleepers with each order and compare losses. Phone: a retreat with MOVE ONLY does not stop to shoot.

15. **Hover help and a complete key list** (K4, H7, A1). S.
    - `Ui.cs` `Btn`: `hold` also fires on mouse hover after 0.4 s. `Hud.Menus.cs:14-19`: the missing keys.
    - Check: hover every top-bar button and order button on desktop and read a line with its key.

16. **Phone hit areas to 44 and 48** (G1). M.
    - `Assets/Resources/UI/Hud.uss` compact rules (`:554-652`); update `Docs/MOBILE_UX.md` 2.3.
    - Check on a real phone, in CSS px: pause, speed, CALL NOW, order row and strip at 48 or more; nothing under 44; the layout still fits 724 x 354 units.

17. **Undo, remove and repair that cannot surprise** (B1, B7, B8, B9). S.
    - `Game.Build.cs` `Undo` (`:106-118`): a time limit and "Nothing to undo". `Hud.cs:580-582` and `RtsController.cs:420`: Remove asks again for a run; Repair and Improve all or nothing. `RtsController.cs:1214`: a reason for "Blocked".
    - Check: place a nest, fight a wave, press Z: refused with words. Remove a ten-piece wall: one extra press. Phone: the same through the card.

18. **Tips that cannot be missed, and a message log** (H3, H4, D7). S.
    - `Hud.Next.cs` `Tip` and `UpdateNext` (`:43-52`, `:221-227`); `Hud.cs` `Toast` (`:795`) keeps the last 30; a MESSAGES page in `BuildPause`.
    - Check: trigger a tip under a banner and still see it for its full ten seconds afterwards; open pause and read the last toasts.

19. **Colour-safe cues** (F9, B1). S.
    - `Minimap.cs:64-97` shapes; `RtsController.Site.cs` bad-cell mesh (`:196-197`); health bar notch in `Hud.uss`.
    - Check with a deuteranopia filter over screenshots: infected and troops can be told apart on the minimap, and a refused cell from a legal one.

20. **Key rebinding** (F4). M.
    - A `Keys.cs` table read by `RtsController.Keys`, `CameraRig.Update` and the key labels in `Hud.cs`; a CONTROLS page.
    - Check: rebind pause to F1, restart the browser, and it holds; binding one key twice warns.

21. **First minutes** (H1, H5). M.
    - `Hud.Menus.cs:285`: open on PLAY. `Hud.Next.cs`: pulse the named control. `Game.Director.cs` push plan for wave 2, checked on the bench against `Docs/BALANCE_HARD.md`.
    - Check with someone who has not played: time from page load to first order, and whether wave 3's second side surprises them.

22. **Kills by troop kind** (E5). M.
    - Credit in `ZombieHorde.Kill` through `Unit.Fight` and the structure guns; arrays on `Game`; a table in `ShowEnd` and `RunText` (`Hud.Menus.cs:135`).
    - Check: the rows sum to the kill total on a bench run.

23. **Words and labels pass** (K7, F13). S. The lists in `audit-code-ux.md` F9, F10 and F12. Check each line on desktop and phone.

24. **Seasons, bands and tie-breaks on the board** (L6, L7, L8). M. After item 10.

25. **Save at each wave and resume** (G11). L. A snapshot of `Game` state at `EndWave`; RESUME on the title. Check: close the tab in a break, reopen, and continue from that break. Unranked until the server can check a resumed run.

26. **Download size** (H2). L. Measure first on the deployed site with a throttled phone profile; then audio and texture formats, engine stripping, and late loading. Target from the portals: under 50 MB at first, under 20 MB as the goal.

---

## 4. What not to copy

- **Paid recovery and bought power.** BTD6's continues and Insta Monkeys, Clash Royale's chest timers, Rush Royale's "claim it or lose it" rewards. A ranked skill game cannot sell a place, and a browser visitor has paid nothing and owes nothing. Season rewards stay cosmetic and arrive by themselves.
- **Rewind and retry-wave in ranked.** Defense Grid's Backspace and BTD6's Retry Last Round are good for learning. In ranked, the only undo is before the wave starts, and the rule card says so.
- **Draft tools unlocked with permanent upgrades.** Vampire Survivors sells reroll, skip and banish through its PowerUps. Here that is bought power on the board. If they are added, everyone gets the same count in ranked.
- **Assist sliders and custom difficulty on the board.** Brotato's and Riftbreaker's sliders belong to unranked play, with the run labelled.
- **Pause-and-command in ranked.** It is the right default for casual play. In ranked it is free thinking time; either block orders while paused or score on simulation time, and say which.
- **Per-hit damage numbers.** With thousands of bodies they hide the fight. BTD6 has none. A kill counter and a per-kind table do the job.
- **Hold-only inputs and double-tap-to-commit.** Kingdom Rush's double tap to send a wave and any hold-to-confirm fail on a phone and for players who cannot hold. Use a button and a second press.
- **Hiding the wave's direction as difficulty.** Riftbreaker's survival mode did, and players called it unfair. If a twist hides something, name it and pay for it.
- **Scores built on peaks.** They Are Billions counted peak population and players farmed it. Score what stands at the end.
- **A win-and-loss ladder.** Clash Royale's steps and trophy gates fit a duel. This is a score attack: a season best never drops, so bands from the board are enough.
- **One attempt only.** They Are Billions allows a single try a week. In a browser a discarded tab would burn it. Allow a small, stated number.
- **A sign-in, name or wallet before the first run.** Every source says play first. Ask at the first posted score.
- **Forced tutorial steps and unskippable ceremonies.** Clash Royale's one forced step is called its weak point; Vampire Survivors lets a seen chest be skipped. Every prompt here is dismissed by doing the thing or by HIDE.
- **A full-screen colour-blind filter.** GAG calls it the last resort. Shapes and words first.
- **No speed control** (Mindustry by design, Riftbreaker, classic Kingdom Rush). Players complain in each case. Keep 1x, 2x, 3x.
- **Promises about cheat detection, or public shaming.** Say what is checked and that failed runs are removed. Do not claim a replay check until one runs.
- **Pointer lock, and Esc as the only pause key.** Neither suits an RTS in a browser.
- **Another game's look.** `Docs/MENU_UI.md` sets the rule: the game's own city, type, palette and words only. This benchmark copies behaviour, not art or layout.

---

## 5. Sources

As given by the researchers. "Snippet" means the page was seen only as a search summary. "Own knowledge" items in their notes are not listed as sources.

**Bloons TD 6**
- https://www.bloonswiki.com/Bloons_TD_6
- https://www.bloonswiki.com/Fast_Forward
- https://www.bloonswiki.com/Hotkey
- https://www.bloonswiki.com/Race_Event
- https://www.bloonswiki.com/Boss_Bloon_Event
- https://www.bloonswiki.com/Continue
- https://www.bloonswiki.com/Targeting_option
- https://www.bloonswiki.com/First_Time_Tutorial!
- https://www.bloonswiki.com/Quest_(BTD6)
- https://www.bloonswiki.com/Hacker_flag
- https://www.bloonswiki.com/Update_history:Bloons_TD_6/Version_47.0
- https://www.bloonswiki.com/Update_history:Bloons_TD_6/Version_49.0
- https://bloons.fandom.com/wiki/Auto_Start
- https://bloons.fandom.com/wiki/Hacking
- https://www.touchtapplay.com/btd6-how-to-know-if-you-are-flagged-for-cheating/
- https://www.familygamingdatabase.com/accessibility/Bloons+TD+6
- https://steamcommunity.com/app/960090/discussions/0/3873717500283067402
- Snippets: https://primagames.com/tips/what-is-btd6-nudge-mode-answered ; https://www.bloonswiki.com/Range ; https://www.bloonswiki.com/Line_of_sight ; https://www.bloonswiki.com/Money ; https://www.bloonswiki.com/Better_Sell_Deals ; https://www.bloonswiki.com/User:Overclockbtd/Auto-Start ; https://www.bloonswiki.com/User:Polavux/Hacker_flag ; https://www.nexusmods.com/bloonstd6/mods/705 ; https://breezewiki.discard.no/bloons/wiki/Review_Map

**Kingdom Rush (classic, 5: Alliance, Battles)**
- https://www.levelwinner.com/kingdom-rush-5-alliance-beginners-guide/
- https://www.gamedeveloper.com/design/kingdom-rush---the-wonderful-campaign-level-design
- https://wikily.gg/kingdom-rush/game-modes
- https://reviewed.com/content/kingdom-rush-review
- https://www.macworld.com/article/219523/review-kingdom-rush-for-ios-brings-fantasy-and-fun-to-tower-defense-gaming.html
- https://support.ironhidegames.com/support/solutions/articles/4000208360-where-is-the-encyclopedia-in-kingdom-rush-alliance-
- https://support.ironhidegames.com/support/solutions/articles/4000223622-ranking-in-kingdom-rush-battles-trophies-medals-leaderboards-guide

**Defense Grid**
- https://store.steampowered.com/news/5769/
- The rewind and the level colours were seen as snippets only.

**Plants vs. Zombies**
- https://gamedeveloper.com/design/gdc-2012-10-tutorial-tips-from-i-plants-vs-zombies-i-creator-george-fan

**They Are Billions**
- https://store.steampowered.com/app/644930/They_Are_Billions/
- https://www.gamepressure.com/they-are-billions/general-tips/zca7ac
- https://www.gamepressure.com/they-are-billions/interface/zaa7aa
- https://defkey.com/they-are-billions-shortcuts
- https://steamcommunity.com/app/644930/discussions/0/2549465882928450664
- https://steamcommunity.com/app/644930/discussions/0/1692659769955514914
- https://numantiangames.com/News/2018-03-01-development-update-the-incoming-wonders/
- https://devtrackers.gg/theyarebillions/p/495c4605-swarm-direction
- https://forums.factorio.com/viewtopic.php?p=343927
- Snippets: https://www.pcgamer.com/they-are-billions-guide-5-essential-tips ; https://www.pcgamer.com/they-are-billions-adds-community-challenges-with-leaderboards

**Diplomacy is Not an Option**
- https://store.steampowered.com/app/1272320/Diplomacy_is_Not_an_Option/
- https://magicgameworld.com/?p=106384
- https://steamcommunity.com/app/1272320/discussions/0/5299051083526409358/
- Snippets: https://steamcommunity.com/games/1272320/announcements/detail/4449089138403050382 ; https://steamdb.info/patchnotes/23900598/ ; https://steamdb.info/patchnotes/25478044/ ; https://www.pcgamer.com/diplomacy-is-not-an-option-preview

**Age of Darkness: Final Stand**
- https://gamepretty.com/age-of-darkness-final-stand-basic-guide/
- https://kosgames.com/age-of-darkness-final-stand-beginners-guide-15197/
- https://pcgamer.com/how-to-survive-in-age-of-darkness-final-stand
- Snippets: https://progameguides.com/age-of-darkness-final-stand/what-are-blessings-how-to-get-them-in-age-of-darkness-final-stand/ ; https://jovixie.pages.dev/posts/every-blessing-ranked-worst-to-best-in-age-of-darkness-final-stand

**The Riftbreaker**
- https://www.exorstudios.com/blog/rb-community-changes
- https://www.exorstudios.com/blog/20-update-consoles
- https://www.exorstudios.com/blog/custom-difficulty-settings
- https://store.steampowered.com/news/posts/?feed=steam_community_announcements&appids=780310&enddate=1642168629
- https://steamcommunity.com/app/780310/discussions/0/3115920913337579551/
- https://steamcommunity.com/app/780310/discussions/0/3115920924805104466/
- https://mp1st.com/news/the-riftbreaker-update-1-000-017-breaks-out-for-world-expansion-update-this-july-18

**Mindustry**
- https://github.com/Anuken/Mindustry/releases/tag/v136
- https://github.com/Anuken/Mindustry/releases/tag/v140
- https://github.com/Anuken/Mindustry/releases/tag/v146
- https://raw.githubusercontent.com/Anuken/Mindustry/master/core/assets/bundles/bundle.properties
- https://apps.apple.com/us/app/mindustry/id1385258906
- https://steamcommunity.com/app/1127400/discussions/0/2259062250957901429/
- https://steamcommunity.com/app/1127400/discussions/0/4631484492942497959
- Snippet: https://planet.freegamedev.net/2022/03/10/v7-progress-report/

**StarCraft II**
- https://news.blizzard.com/en-us/article/6640645/game-guide-simplified-controls
- https://news.blizzard.com/en-us/article/4552955/game-guide-special-control
- https://us.forums.blizzard.com/en/sc2/t/add-more-verbose-information-to-end-of-match-score-screen/31773

**Vampire Survivors**
- https://vampire.survivors.wiki/w/Level_up
- https://vampire.survivors.wiki/w/Banish
- https://vampire.survivors.wiki/w/Results
- https://vampire.survivors.wiki/w/Treasure_Chest
- https://vampire.survivors.wiki/w/Options
- https://vampire.survivors.wiki/w/Stage
- https://www.thexboxhub.com/the-treasure-chest-trick-behind-vampire-survivors/
- https://gamerch.com/vampiresurvivors/359999
- https://www.familygamingdatabase.com/accessibility/Vampire+Survivors
- https://www.pocketgamer.com/vampire-survivors/review/
- Snippet: https://store.epicgames.com/achievements/vampire-survivors-f699a1

**Brotato**
- https://brotato.wiki.spellsandguns.com/Upgrades
- https://brotato.wiki.spellsandguns.com/Shop
- https://brotato.wiki.spellsandguns.com/Weapons
- https://brotato.wiki.spellsandguns.com/Stats
- https://brotato.wiki.spellsandguns.com/Dangers
- https://brotato.wiki.spellsandguns.com/Patch_0.6.1.6
- https://store.steampowered.com/app/1942280/Brotato/
- https://www.player.one/brotato-update-0607-adds-new-quality-life-features-and-balancing-changes-151758
- https://www.pocketgamer.com/brotato/app-army-assemble/

**20 Minutes Till Dawn**
- https://20minutestilldawn.wiki.gg/wiki/Upgrades
- Snippets: https://screenrant.com/20-minutes-till-dawn-synergies-upgrade-combos-guide/ ; https://20-minutes-till-dawn.fandom.com/wiki/Synergies

**Slay the Spire**
- https://slaythespire.wiki.gg/wiki/Score
- https://slaythespire.wiki.gg/wiki/Daily_Climb
- https://www.pcgamesn.com/slay-the-spire/slay-the-spire-daily-challenge
- https://kotaku.com/slay-the-spires-daily-challenges-keep-getting-better-1823780588
- Snippets: https://steamcommunity.com/app/646570/discussions/0/1694914736014793667 ; https://sts2.untapped.gg/en/articles/patch-v01030

**Clash Royale and Supercell**
- https://www.therookies.co/blog/game-design-ux-best-practices-detailed-breakdown-of-clash-royale/
- https://supercell.com/en/games/clashroyale/blog/release-notes/june-update-2025/
- https://supercell.com/en/games/clashroyale/blog/release-notes/june-update-2026/
- https://supercell.com/en/safe-and-fair-play/
- https://timesaver.gg/blog/how-to-unlock-ranked-clash-royale-september-2026
- Snippets: https://support.clashroyale.com/hc/en-us/articles/49484907381019-Ranked ; https://www.noff.gg/clash-royale/leaderboards ; https://realsport101.com/article/clash-royale-champions-update-patch-notes-october-27th

**Rush Royale**
- https://support.my.games/rr/ingame_issues/3847

**Apple Human Interface Guidelines**
- https://developer.apple.com/design/human-interface-guidelines/accessibility
- https://developer.apple.com/design/human-interface-guidelines/designing-for-games
- https://developer.apple.com/design/human-interface-guidelines/layout
- https://developer.apple.com/design/human-interface-guidelines/gestures
- https://developer.apple.com/design/human-interface-guidelines/settings
- https://developer.apple.com/design/human-interface-guidelines/loading
- https://developer.apple.com/design/human-interface-guidelines/onboarding
- https://developer.apple.com/design/human-interface-guidelines/playing-haptics
- https://developer.apple.com/design/human-interface-guidelines/game-center
- Snippet: https://developer.apple.com/design/tips/

**Android and Google**
- https://support.google.com/accessibility/android/answer/7101858
- https://developer.android.com/develop/ui/views/layout/edge-to-edge
- https://developer.android.com/topic/performance/vitals/slow-session

**W3C, web.dev and MDN**
- https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum.html
- https://www.w3.org/WAI/WCAG22/Understanding/dragging-movements.html
- https://web.dev/articles/accessible-tap-targets
- https://developer.mozilla.org/en-US/docs/Web/CSS/env
- https://developer.mozilla.org/en-US/docs/Web/API/Navigator/vibrate
- https://developer.mozilla.org/en-US/docs/Web/API/Page_Visibility_API
- https://developer.mozilla.org/en-US/docs/Web/CSS/@media/prefers-reduced-motion
- https://developer.mozilla.org/en-US/docs/Web/Media/Guides/Autoplay

**Unity Web**
- https://docs.unity.com/en-us/engine/current/manual/platform-specific/webgl/intro/browsercompatibility
- https://docs.unity.com/en-us/engine/current/manual/platform-specific/webgl/intro/technical-overview
- https://docs.unity.com/en-us/engine/current/manual/platform-specific/webgl/develop/input
- https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/webgl/develop/audio
- Snippet: https://docs.unity3d.com/Manual/webgl-canvas-size.html

**Xbox Accessibility Guidelines**
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-101-text-display.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-102-contrast.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-103-additional-cues.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-107-input.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-109-objective-clarity.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-112-ui-navigation.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-114-ui-context.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-115-error-messages.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-116-time-limits.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-117-visual-distractions-motion.md
- https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-118-photosensitivity.md

**Game Accessibility Guidelines**
- https://gameaccessibilityguidelines.com/basic/
- https://gameaccessibilityguidelines.com/intermediate/
- https://gameaccessibilityguidelines.com/advanced/
- https://gameaccessibilityguidelines.com/include-an-option-to-adjust-the-game-speed/
- https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-fixed-colour-alone/
- https://gameaccessibilityguidelines.com/ensure-that-all-settings-are-savedremembered/
- https://gameaccessibilityguidelines.com/ensure-interactive-elements-virtual-controls-are-large-and-well-spaced-particularly-on-small-or-touch-screens/
- https://gameaccessibilityguidelines.com/include-interactive-tutorials/

**Settings, grip and thumb reach**
- https://gamedeveloper.com/design/create-better-game-settings-options-handy-checklist-
- https://www.uxmatters.com/mt/archives/2013/02/how-do-users-really-hold-mobile-devices.php

**Browser portals**
- https://poki.com/blog/building-web-browser-games-2026
- https://poki.com/blog/what-makes-high-quality-browser-game
- https://poki.com/blog/how-we-made-cannon-clash-load-fast-and-boosted-conversion
- https://docs.crazygames.com/requirements/gameplay/
- https://docs.crazygames.com/requirements/quality/
- https://docs.crazygames.com/requirements/technical/

**Game feel and juice**
- https://gamedeveloper.com/design/vlambeer-co-founder-shares-advice-on-building-better-action-games
- https://gamedeveloper.com/design/video-is-your-game-juicy-enough-
- https://gdcvault.com/play/1016487/Juice-It-or-Lose
- https://gamedeveloper.com/design/video-indies-resist-the-urge-to-juice-it-or-lose-it-
- https://www.wikipedia.org/wiki/Game_feel
- https://kidscancode.org/godot_recipes/3.x/2d/screen_shake/
- https://gdcvault.com/play/1023146/Math-for-Game-Programmers-Juicing
- Snippet: https://dkliao.itch.io/the-art-of-screenshake-recreation

**Leaderboards, verification and anti-cheat messaging**
- https://developers.facebook.com/documentation/games/retain/leaderboards
- https://heroiclabs.com/docs/nakama/concepts/leaderboards/best-practices/
- https://yukaichou.com/advanced-gamification/how-to-design-effective-leaderboards-boosting-motivation-and-engagement/
- https://dev.to/gowtham_r_2002/dont-trust-the-score-building-server-authoritative-validation-for-a-prize-based-mobile-game-246i
- https://gigazine.net/gsc_news/en/20211110-open-hexagon-against-cheet
- https://support.chess.com/en/articles/8588324-what-happens-when-someone-is-caught-cheating
- https://www.chess.com/blog/FairPlay/breaking-down-100-000-closures-a-month
- https://www.pcgamer.com/trackmania-dev-analyses-15-years-worth-of-records-to-root-out-the-cheaters
- Snippets: https://www.speedrun.com/support/learn/submitting-a-speedrun ; https://www.fortnite.com/competitive/rules-guidelines/rules-library/fortnite-competitive-master-rules ; https://www.epicgames.com/help/fortnite-battle-royale-c-202300000001636/competitive-c-202300000001722/will-the-leaderboard-ranking-be-adjusted-due-to-disqualified-players-a202300000011003 ; https://kaggle.com/c/the-allen-ai-science-challenge/leaderboard/private

---

## 6. Not checked

- Nothing was run. Each "does now" cell is a reading of the code path, not an observed behaviour. Items 1 and 2 of section 3 are worth a one-minute reproduction before they are fixed.
- Hit areas and text sizes are from `Hud.uss` and `Ui.cs`, not measured on a screen.
- The download size is from `Builds/Web/Build` on disk, dated 8 December, two commits before this tree; the deployed site was not fetched.
- Contrast ratios, flash rates and what a browser does to a hidden tab were not measured.
- The benchmark games were not played for this document; their behaviour is as the researchers reported it, with the limits noted in section 5.
- `Docs/GAME_DESIGN.md` 3.17 is cited through the audits' reading of it.
