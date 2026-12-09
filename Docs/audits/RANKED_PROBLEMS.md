# HORDE.EXE - ranked problem list for the next fix rounds

Date 2026-12-09. Tree: `ui-touch-rework` at `12bdb02` plus one uncommitted change to `Assets/Scripts/Ui.cs` (graphics steps for phones only; it touches none of the findings, but line numbers in `Ui.cs` below are the working tree's).

Sources merged: `audit-play-desktop.md` (PD), `audit-play-phone.md` (PP), `audit-code-ux.md` (CU), `audit-code-rules.md` (CR). 84 findings in, 50 work items out after merging duplicates.

## How this was checked

- Read only. Nothing in the repo was edited, built or run; the Unity Editor was not opened. Every "confirmed" below means I opened the cited lines myself and the code does what the finding says. It does not mean I reproduced it in play.
- Screenshots opened: `audit-play-phone/shots/drag-7.jpg`, `audit-play-desktop/shots/121-768-card.jpg`, `audit-play-desktop/shots/09-intro-22s.jpg`. The other screenshots the players cite were not opened; where a finding rests only on them it is marked "seen by player, code not checked" or "unverified".
- Status words: **confirmed** (code read, matches), **confirmed in part** (some of it holds, see text), **refuted** (code contradicts it), **unverified** (not checked, or cannot be settled by reading).
- Severity is 1 to 5 for a player in ranked play: 5 = costs a run or a permanent choice without the player's doing, 1 = polish. Effort: S = under about an hour, M = half a day, L = more.
- Paths are under `Assets/Scripts` unless they start elsewhere.

## Refuted or corrected claims

1. **"Building Demolish is one click" (PD, inside the wall-delete finding): refuted.** Your own buildings ask twice: `Hud.Works.cs:288-294` (`confirmSell`, 3 s window). Only wall and gun runs go on the first press (`Hud.cs:582`, `RtsController.cs:420`).
2. **"Heavy Barrels was dealt with nothing to act on" (PP): refuted.** The card reads "Nest and base gun damage +25%" (`Upgrades.cs:65`) and the Command Post's gun uses it: `Game.cs:1521` `horde.Damage(t, 17f * up.guns)`. The real fault is that the player is never told the post has a gun (item 4.5).
3. **"Overwatch offered twice" as a dead card (PP): refuted.** Roofs can always be taken, and a card not taken may come up again (`Upgrades.cs:73`, `Draw` at `:168-195`).
4. **"Air War with no Comms Tower" (PP): confirmed.** `Upgrades.cs:84` has no `need`, unlike its neighbours at `:62-63`. With no tower it only raises prices.
5. **Phone draft, the mechanism (PP): corrected, the effect stands.** PP says a press that began on the ground before the draft existed took the card. The code cannot do that: a `Btn` clicks only if the press began on it (`Ui.cs:400` `if (held != e.pointerId) return;`). `drag-7.jpg` shows the middle card in its pressed state, so the finger went down on the card: the draft had already opened (timer, `Game.cs:1644`) between the player's last look and the touch, and the release came later than the 0.5 s guard, which is tested at release only (`Hud.Menus.cs:318`). A drag that ends on the card it began on also counts as a click. Same result for the player; the fix changes slightly (item 1.1).
6. **"Add a health bar per kind on the roster chips" (PD): already there.** `Hud.cs:941-943`, and visible under the chips in `121-768-card.jpg`. What is missing on desktop is the picked-troops bar: `Hud.cs:451` gives it class `phone-only` (`Hud.uss:524` hides it when wide). CU's "the picked-troops panel shows a count and a health bar" is true on a phone only.
7. **"No line to cite for the drawer folding" (PP): corrected.** The fold exists at `Hud.cs:396` (`open = -1; ShowDeck();` in `Press`). The tech-tree path `Hud.Tech.cs` `TechPress` calls `ctrl.Place(t)` without it, so the finding stands (item 4.4).

---

## Round 1 - a choice or a run lost without the player's doing (all S or M)

### 1.1 The draft takes a card nobody chose (sev 5, S) - confirmed
Sources: PD 1, PP 1, CU F2.
- Keys: `RtsController.cs:397-401` calls `game.TakeOffer(i)` on 1/2/3 the frame the draft is up, no guard. The same digits train troops and take deck cards (`:428-439`). The draft opens by itself 1.8 s after it is owed (`Game.cs:569`, `:1644`), mid-wave too for a searched cache (`Game.Director.cs:456`).
- Touch and mouse: the 0.5 s guard is tested at release only (`Hud.Menus.cs:305`, `:318`); a press that lands on a card as the draft appears and lifts later takes it (see correction 5).
- Several drafts owed: `ShowDraft` sets `draftAt` only when the screen was hidden (`Hud.Menus.cs:342`), so the next set of three has no guard at all.
- Nothing stops the draft opening while an order is being drawn or a building placed (`Game.cs:1644` has no test of `ctrl.mode` or a finger down).
Fix: (a) `Hud`: add `public bool DraftReady => Time.unscaledTime - draftAt >= 0.8f`, set `draftAt` whenever `game.offers` changes (in `AfterDraft` and `ShowDraft`), and test it in the card click and in `RtsController.Keys` before `TakeOffer`; in `Keys` also require every digit key to have been up once since `draftAt`. (b) On the offer cards record the press time in a `PointerDownEvent` and ignore a release whose press began before `draftAt + guard` or moved more than about 12 units. (c) `Game.Update` (`Game.cs:1644`): hold `draftWait` at a small positive value while `ctrl.mode != OrderMode.None`, a touch is down, or the left or right mouse button is held.
Files: `RtsController.cs` `Keys`; `Hud.Menus.cs` `BuildDraft`, `ShowDraft`, `AfterDraft`; `Game.cs` `Update`.
Verify: Play mode, wave 1: hold 1 down as the last hostile dies; no card is taken and no toast "name: text" appears. Use `Probe.Draft()` twice in a row and double-press 1: only one card goes. On a touch build, start a LINE UP drag as the wave ends: the draft waits until the finger lifts.

### 1.2 Holding Space to skip the film calls wave 1 (sev 5 on desktop first run, S) - confirmed by reading, not reproduced
Source: CU F1.
- The film's prompt is "HOLD SPACE TO SKIP" (`Intro.cs:233`, read at `:260`). `RtsController.Update` runs `Keys(k)` at `:347`, before the `Intro.Running` test at `:349`. `Keys` reaches `if (k.spaceKey.wasPressedThisFrame) game.CallNextWave();` (`:412`). The run is already `Playing` and `waveTimer` is 45 + film length + 6 (`Intro.cs:79`), so `CallNextWave` (`Game.cs:1850-1858`) pays 60 supply and sets the timer to 0.01: wave 1 starts at once and the 45 s to prepare is gone.
- Every other game key is live in the film as well (digits train, L speed, Tab, Z, F, R/B/V).
Fix: in `RtsController.Keys`, after the Esc/P block, `if (Intro.Running) return;`.
Files: `RtsController.cs` `Keys`.
Verify: clear PlayerPrefs (or Settings, Opening film: EVERY RUN), PLAY, hold Space. After the film the header reads "Wave 1 in about 45 s", supply is the start value, no "+60".

### 1.3 A diagonal line of sandbags does not stop the horde (sev 4, S) - confirmed by reading, not reproduced
Source: CR.
- A wall drag at 45 degrees lays pure diagonal cells (`RtsController.cs:1223-1241`, `sx` and `sy` both non-zero) and the ghost stretches each piece to 2.8 m so it looks joined (`:1207-1209`).
- The flow lets a body step diagonally between two of your pieces: `MapGrid.cs:103` and `:136` block the step only when a side cell `== Wall` (city walls, value 1); your pieces are `Built` (2). `ComputeFlow` (`:81`) and `FindPath` (`:309`) use `!= Open`, so the two disagree.
- Movement tests only the cell arrived in (`ZombieHorde.cs:1017-1019`, `Passable` at `:701`).
Fix: `MapGrid.cs:103` and `:136`: `!= Open` in place of `== Wall`. `ZombieHorde.cs:1017`: when the step changes both cell x and cell y, require one of the two side cells to be passable. Optionally make `Run()` add the stair-step cell on diagonals so the wall is solid in the grid as drawn.
Files: `MapGrid.cs` `FlowNext`, `FlowNextSpread`; `ZombieHorde.cs` `Tick`; `RtsController.cs` `Run`.
Verify: Play mode: draw a 45-degree sandbag line across a street with riflemen four cells behind, call the wave, watch from above. Before: bodies slip through the corners without biting. After: they stop and chew or climb. Then run the bench once (seeds 1-8) to see the skilled line still dies in the same waves.

### 1.4 The end screen does not say why the run ended, and disagrees with the title (sev 4, M) - confirmed
Sources: PD 4, PP 6, CU F3, CU "labels disagree" (first part), CU "end screen accepts input at once"; PLAYTEST 15.
- `Hud.Menus.cs:418-433` `ShowEnd`: title, five numbers, card names with no label, ledger, "BANKED" = unspent supply, seed. `stat[0] = wave - 1` (`:422`) while the title's best and the award use the wave reached (`Meta.cs:57-59`, `Hud.Menus.cs:249`). `Game.End` (`Game.cs:411-424`) records nothing about what broke. No `bestBefore` anywhere (searched).
- No guard time: PLAY AGAIN acts on the first click or Enter after the post falls (`Hud.Menus.cs:413`, `UpdateMenus` `:452`), and `Light(endMenu)` is never called.
Fix: in `Game.End`, before `Meta.Award`, keep `bestBefore = Meta.BestWave` and build a cause line from what is there: the side with most awake infected within about 30 m of the post, what fell this wave (`botWorksLost - botWorksAt`, `botSitesLost - botSitesAt`, already written to `runLog` at `Game.cs:420`), and unspent supply. In `ShowEnd`: cause line under the title; "REACHED WAVE N (best M)" with NEW BEST when `wave > bestBefore`; label the cards "UPGRADES TAKEN"; rename BANKED to UNSPENT; "+N commendations: spend them on UPGRADES"; a dark plate behind the block (`Hud.uss` `.end`, `.compact .end`); ignore clicks and Enter for 0.8 s and call `Light(endMenu)`.
Files: `Game.cs` `End`; `Hud.Menus.cs` `BuildEnd`, `ShowEnd`, `UpdateMenus`; `Resources/UI/Hud.uss`.
Verify: lose in wave 3 with supply unspent. The screen names the wave, a side, what was lost and the unspent sum; the number matches "Best so far" on the title afterwards; mashing the mouse as the post falls does not restart.

### 1.5 Walls, guns and squads are lost with no alert (sev 4, S to M) - confirmed
Sources: PD 3, CU "walls, nests and mortars are broken with no alert".
- `Game.DamageStructure` alarms only for buildings (`Game.cs:985-990`) and the post (`:996-1003`). A wall, nest or mortar dying only runs `Remember` (`:1016`). `Raise(` has nine callers (searched); none for a fortification or for troops. `OnUnitDied` (`Game.cs:1094-1098`) counts and nothing else.
- Desktop: the picked-troops card has no health bar (`Hud.cs:451` `phone-only`).
Fix: in `DamageStructure`, when a piece with `works == null` dies during a wave: `Raise(s.pos, "WALL BREACHED")` (or "GUN LOST"), one toast and `sfx.alert` at most every 10 s. In `OnUnitDied`: a rate-limited `Raise(pos, "TROOPS UNDER ATTACK")` on the first death in a place, and a toast "Squad lost" when the last man of a control group or of the selection dies. Draw `game.alarms` on the minimap (`Minimap.Redraw`). Drop `phone-only` from the selection bar.
Files: `Game.cs` `DamageStructure`, `OnUnitDied`; `Game.Build.cs` `Raise`; `Minimap.cs` `Redraw`; `Hud.cs:451`.
Verify: wave 2, leave a sandbag line unmanned: a pin and a toast appear when the first piece goes, once. Send four riflemen into a push: a pin where they die. On desktop a picked squad shows a bar that falls.

### 1.6 The coach line: OK turns into HIDE under the pointer, and tips expire unseen (sev 4, S) - confirmed
Sources: PD 2, CU "one-time tips can expire unseen".
- One button, two meanings: `Hud.Next.cs:33-38`. While a tip shows it dismisses it; when the tip's 10 s end (`:54`, real time) the label flips to HIDE (`:254`) and the same click writes `nextline = 0` with only a toast.
- `Tip()` writes `tip_<key> = 1` when queued (`:47-49`), drops it if three wait (`:51`), and the 10 s run while the line is hidden under a banner, the draft, the tree or a phone card (`:240`).
Fix: ignore presses on `nextHide` for 0.6 s after its label changes; make HIDE ask once (label "SURE?" for 3 s, as `Risky` does at `Hud.Menus.cs:76-87`). In `UpdateNext` push `tipUntil` on by the frame time while `show` is false; write the PlayerPrefs key when the tip is first drawn; drop the cap of three.
Files: `Hud.Next.cs` `BuildNext`, `Tip`, `UpdateNext`.
Verify: fresh PlayerPrefs; wait for a tip, click OK at 10 s: the coach line stays and Settings still shows Goals and tips ON. Open the tech tree while a tip is up for 15 s, close it: the tip is still there.

### 1.7 How to Play: empty in the pause menu, and cannot be scrolled by touch (sev 4, S) - confirmed
Sources: PD 6, PP 3, PP 4.
- Empty page: `Hud.cs:52-53` builds the title then the pause menu. `BuildTitle`'s `OpenPage` calls `Refill` (`Hud.Menus.cs:246-268`), which fills the one key box and sets `keysDone`; `BuildPause` adds a second box (`HowTo`, `:160-170`) and `Refill` returns early at `:250` ever after.
- No scroll: `Slide` is `PickingMode.Ignore` (`Ui.cs:461`), so are its `inner` (`:454`), text (`:274`) and boxes (`:260`). Its handlers (`:462-476`, TrickleDown) only run when a pickable child is under the pointer. A page of text has none. By the same reading the mouse wheel does nothing over plain text either (`:476`); not played.
Fix: `Hud.Menus.cs`: fill the box in `HowTo()` (move the loop at `:253-266` into `FillKeys(box)`), or set `keysDone = false` at the end of `BuildPause`. `Ui.cs:461`: `pickingMode = PickingMode.Position` on `Slide` (check the deck drawer and the tech tree still pass taps to their cards: `Slide` does not stop propagation unless it turns into a drag).
Files: `Hud.Menus.cs` `HowTo`, `Refill`; `Ui.cs` `Slide`.
Verify: pause, HOW TO PLAY: three columns show. On a touch build drag on the text of How to Play, Upgrades and an empty part of the tech tree: each scrolls. Wheel over the text on desktop scrolls.

### 1.8 Airstrike on a phone: CONFIRM appears where TURN was and spends the strike (sev 4, S) - confirmed
Sources: PP 5, PD "airstrike aim".
- The strip's buttons are created TURN, UNDO, CONFIRM, DONE (`Hud.cs:164-167`) and shown or hidden each refresh (`:1034-1041`), so the row reflows the moment an aim is set. The prompt stays "Touch where the bombs should fall." (`RtsController.cs:316`). No price on the strip. Nothing says whether it hurts your own (it does unless Danger Close is taken, `Upgrades.cs:77`).
- The aim mode is not cancelled when the call relocks: `RtsController*.cs` has no `CallNeeds` test (searched); the click then says "Needs a Comms Tower".
Fix: `Hud.cs:1036-1038`: keep CONFIRM in the row for the whole of a call's aim mode, class `off` until aimed, label "CONFIRM  <price>"; once aimed the prompt reads "Drag to move, TURN to swing, CONFIRM to call. Hurts your own men in the line." In `RtsController.Update`, `Cancel()` when `mode` is a call and `game.CallNeeds(mode, false) != null`. Optional: tint the band red when a unit of yours is inside.
Files: `Hud.cs` mode strip in `Refresh`/`UpdateInfo` (about `:1025-1041`); `RtsController.cs` `Prompt`, `Update`.
Verify: touch build with a Comms Tower: open AIRSTRIKE, tap the ground, tap TURN: the line turns, supply unchanged, CONFIRM shows the price. Sell the tower while aiming: the strip closes.

### 1.9 The game runs on when the tab is hidden, the window loses focus or the phone is turned (sev 3, S) - confirmed by search; browser behaviour not tested
Sources: PP 7, CU "no pause when the window or tab loses focus".
- No `OnApplicationFocus`, `OnApplicationPause`, `visibilitychange`, `orientation` handler in `Assets/Scripts` (searched). `Tools/web/page/index.html:21` shows the "turn your phone" card by CSS only; `:38` guards `beforeunload` only. `runInBackground: 1` (`ProjectSettings/ProjectSettings.asset:89`). PP saw the countdown fall from 42 s to 35 s behind the portrait card.
Fix: `Game`: `OnApplicationFocus(false)` and `OnApplicationPause(true)` call a new `PauseIfPlaying()` (`state == Playing && !Held && spectre == null` then `TogglePause()`; in the AC-130 pause as item 1.10 allows). In the page: on `visibilitychange` (hidden) and on the portrait media query matching, `SendMessage` to the same method.
Files: `Game.cs` near `TogglePause`; `Tools/web/page/index.html`.
Verify: web build: start a run, switch tab for 10 s, come back: the pause menu is up and the countdown has not moved. Phone emulation: rotate to portrait and back: paused.

### 1.10 AC-130: no pause, and Esc throws away a paid session (sev 3, S) - confirmed
Sources: PD "AC-130: Esc ends a 500-supply session", CU "AC-130 cannot be paused".
- `RtsController.cs:344` returns before `Keys()` while `game.spectre != null`, so Esc and P never reach `TogglePause`; the gunner screen has only HOT/COLD and LEAVE (`Hud.Menus.cs:483-485`). `Spectre.cs:316` Esc calls `End()` at once. `Spectre.cs:266-268` already handles a paused state nothing can reach.
Fix: in `Spectre.LateUpdate` read P before the `run` test and call `game.TogglePause()`; add a pause button to `sp-tools` in `Hud.BuildSight`. Esc and LEAVE ask once (second press within 3 s). Add one line to the gunner HUD when `hqAlarm > 0`: "COMMAND POST UNDER ATTACK".
Files: `Spectre.cs` `LateUpdate`, `Work`; `Hud.Menus.cs` `BuildSight`.
Verify: call the AC-130, press P: the pause menu shows and resumes. Press Esc once: a prompt, not an exit.

---

## Round 2 - fairness, the first three waves, and controls that bite (S and M)

### 2.1 Rate of fire depends on frame rate and game speed (sev 4 for ranked, M) - confirmed by reading; numbers not measured
Sources: CR "rate of fire", CR "sleeper waking, gunship and AC-130 clocks".
- `Game.cs:1646-1648`: the comment says fixed sub-steps, the code uses `dt = Min(deltaTime / steps, 0.05)`. Guns fire at most once a step and throw away the overshoot: the post's gun sets `s.cooldown = 0.11f` flat (`Game.cs:1519`); CR lists the same shape at `Unit.cs:700, 727-728, 432`, `Game.cs:1743`, `Gunship.cs:94, 212`, `Spectre.cs:267, 438` (those not re-read by me). CR's arithmetic: Assault 13.3 shots/s at 144 fps, 10.0 at 20 fps or at 3x. `Docs/BALANCE_HARD.md:11` already notes it. The sleeper wake test is every 12 steps (`ZombieHorde.cs:840`).
- Why it ranks here: a phone at 30 fps, or anyone playing at 3x, shoots up to a quarter slower than a 144 Hz desktop. That is a ranked-fairness fault and an unexplained loss.
Fix: `Game.Update`: accumulate `Time.deltaTime` and call `Step` with a constant dt (1/30 or 1/60), capped per frame; tick `Gunship` and `Spectre` from `Step` with the same dt. Smaller alternative: carry the overshoot (`cd += interval` inside `while (cd <= 0)`).
Files: `Game.cs` `Update`, `TickBases`, `TickNests`; `Unit.cs` `Fight`, `TickAir`; `Gunship.cs`; `Spectre.cs`; `ZombieHorde.cs:840`.
Verify: bench, same seed, at `Application.targetFrameRate` 30 and 144 and at 1x and 3x: shots fired per unit-second in the wave line agree within 2%. Re-measure the hard round afterwards (BALANCE_HARD section 4), since everything gets a little stronger at low frame rates.

### 2.2 A newcomer's Barracks dies in wave 2 and the run in wave 3 or 4 with the bank unspent (sev 5 as felt, M; numbers are the owner's) - confirmed for the code parts
Sources: PP 2, PD 5, CU "onboarding never asks for a wall or a gun"; PLAYTEST 13, 14.
- The phone ghost starts 16 m behind the post, away from the pushes marked now (`RtsController.Site.cs:89-94`, `Game.Base.cs:619-630`), so a Barracks placed before wave 1 (north) sits where wave 2 (east) walks. Both players lost at wave 3 or 4 with 1,000 to 2,000 supply unspent. The NEXT line has twelve steps (`Hud.Next.cs:61`), none for a wall, a gun or spending a fat bank.
- The owner has said long runs are fine and difficulty goes up, not down; this item does not change wave numbers.
Fix (no balance change): `BehindPost()`: choose the side away from this wave's and the next wave's gates (the director plans the next wave in `EndWave`; expose the next gates) and nearer (10 m). `Hud.Next.cs`: add a step after "rifle": "Draw Sandbags across the red mark" (done on `game.didFortify`), and a standing line when supply is above about 600 in a break: "N supply unspent: train M more / wall the EAST mark". Wave banner (`Game.Director.cs:232`): add "3x wave 2" when the count jumps.
Files: `RtsController.Site.cs` `BehindPost`; `Game.Base.cs` `TowardPushes`; `Hud.Next.cs` `NextKey`, `NextStep`; `Game.Director.cs` `BeginWave`.
Verify: fresh profile on a touch build, follow only the NEXT line: the Barracks survives wave 2, and the bank at the wave 3 banner is under about 300. Owner decision needed on wave 3 and 4 counts (BALANCE_HARD).

### 2.3 Removing a run of walls: one press, no confirm, no undo (sev 3, S) - confirmed (the building half is refuted, see above)
Sources: PD "Delete removes a whole wall line", CU "removing a run of walls".
- `Hud.cs:582` Remove and `RtsController.cs:420` Delete call `game.Salvage(run)` at once, 60% back scaled by health (`Game.Build.cs:306-311`). `Game.Undo` covers the last placement only and says nothing when empty (`Game.Build.cs:106-118`).
Fix: for `run.Count > 1` use the two-press pattern from `Hud.Works.cs:288-294` ("Press again: remove N"); route Delete through the same state; toast "Nothing to undo" when `lastBuilt` is empty.
Files: `Hud.cs` `UpdateInfo`; `RtsController.cs:420`; `Game.Build.cs` `Undo`.
Verify: pick a nine-piece line, press Delete once: label changes, wall stays. Twice: removed. Z with nothing placed: a toast.

### 2.4 The placing prompt strip blocks placing under it (sev 3, S) - confirmed
Source: PD.
- `mode-box` is a `Plate` (`Hud.cs:162`), pickable by default; `RtsController.UpdateMouse` passes `hasGround && !overUi` to `Aim` (`RtsController.cs:467-473`), so the ghost freezes and clicks are refused under the strip, which sits at `bottom: 266px` in the middle (`Hud.uss:187`, `Hud.cs:1042`) over the base.
Fix: set the plate's `pickingMode` to `Ignore` (its buttons stay pickable), or move the strip under the wave header on desktop.
Files: `Hud.cs:161-167`.
Verify: desktop 1366x768: pick Depot, move the mouse under the prompt text: the ghost follows and a click places.

### 2.5 World marks eat touches and send troops without saying so (sev 3, M) - confirmed
Source: PP 8.
- Marks and pins are `Btn`s (`Hud.Marks.cs:24`, `:35`); a `Btn` captures the pointer on press (`Ui.cs:388`), so a pan starting on one does nothing. `ClickMark` (`:49-59`) sends the picked infantry into the house.
Fix: in `Btn`, optional `passDrag`: once the pointer moves more than about 12 units, release capture, drop the press and let `RtsController` adopt the finger (it marks fingers that began on UI at `RtsController.cs:598`). While troops are picked print the action on the mark ("tap to send").
Files: `Ui.cs` `Btn`; `Hud.Marks.cs` `BuildMarks`, `UpdateMarks`; `RtsController.cs` touch fingers.
Verify: touch build: drag starting on a SUPPLY mark pans the view; a tap with troops picked still sends them and the mark said so.

### 2.6 Quit to title and Start again earn nothing and do not say so (sev 3, S) - confirmed
Source: CU.
- `Risky` only swaps the label to SURE? (`Hud.Menus.cs:76-87`, used `:382-383`). `Meta.Award` is called only from `Game.End` (`Game.cs:422`).
Fix: call `Meta.Award(game)` in both actions before `FadeThen` (kinder), or label the second press "SURE? NO COMMENDATIONS". For ranked, decide whether an abandoned run posts a score.
Files: `Hud.Menus.cs:382-383`.
Verify: reach wave 3, QUIT TO TITLE twice: UPGRADES shows the purse grown by 6 or more, best wave updated.

### 2.7 Draft pool: Air War with nothing to use it, and the pool running dry (sev 3, S) - confirmed in part
Sources: PP 12, CR "draft pool runs dry".
- `Upgrades.cs:84` Air War has no `need`; `:83, :85` are run-wide and fine. Heavy Barrels and Overwatch: refuted above.
- `Draw` returns fewer or no cards when everything is at max (`Upgrades.cs:168-195`); `TakeOffer` then leaves `offersOwed` above zero (`Game.cs:555-556`) and the banner still says "Choose an upgrade" (`Game.Director.cs:250`). Reached only on very long runs.
Fix: `need = g => g.CallNeeds(OrderMode.Airstrike, true) == null` on Air War. When `DrawOffers` returns nothing: clear the owed offer, pay a fixed sum, change the banner.
Files: `Upgrades.cs:84`; `Game.cs` `OweOffer`, `TakeOffer`; `Game.Director.cs` `EndWave`.
Verify: ten drafts with no Comms Tower (`Probe.Draft()`): Air War is offered only when the pool is short.

### 2.8 Refusals that give no reason (sev 2, S) - confirmed
Source: CU.
- `CallSpectre` and `CallGunship` return false silently while rearming (`Game.cs:635`, `:752`); `RtsController.Call` only beeps (`:334-335`). Wall placing says only "Blocked" (`RtsController.cs:1213`). Improve and Repair on a run spend on part while showing the whole price (`Game.Build.cs:313-351`).
Fix: toast "Gunship ready in N s" / "AC-130 ready in N s"; make the wall tip name the blocker; make run Improve all-or-nothing like `Restore`.
Files: `Game.cs` `CallGunship`, `CallSpectre`; `RtsController.cs` `AimBuild`; `Game.Build.cs` `Upgrade`, `Repair`.
Verify: call the gunship twice in a row: the second press says when it is ready.

### 2.9 The first run starts with 134 kills and extra supply from the film (sev 2, S; matters for a score) - confirmed
Source: PD.
- `09-intro-22s.jpg` shows KILLS 134 and supply 427 before wave 1. The film spawns 160 bodies and kills them with `DamageRadius` (`Intro.cs:74-78`, `:291`, `:308`); nothing in `Intro.cs` resets `horde.kills`, the ledger or the supply (searched for kills, supply, ledger).
Fix: at the end of the film (`Intro.Finish`, about `:455`) set `game.horde.kills = 0`, return supply to its start value and reopen the ledger; or kill the film's bodies through a path that pays and counts nothing.
Files: `Intro.cs` `Finish`; `Game.cs` ledger open.
Verify: first run with the film: KILLS 0 and the start supply when control is handed over.

### 2.10 "REPELLED" with hostiles still at the post; 3x speed carried into a wave (sev 2, S) - confirmed
Sources: PD "wave declared REPELLED", PP "3x speed stays on", CR section E note.
- `Game.Director.cs:298` ends the wave when awake <= max(10, total / 14); the banner says "WAVE N REPELLED" (`:250`). No `SetSpeed` in `BeginWave` (`Game.cs` has four callers, none at wave start).
Fix: banner sub-line "N stragglers still inside the cordon" when `horde.awake > 10`. At `BeginWave`, tint the speed button red while above 1x, or drop to 1x with a toast (owner's choice; fast-forward players may want it left).
Files: `Game.Director.cs` `EndWave`, `BeginWave`; `Hud.cs` speed button.
Verify: end wave 2 with a crowd on the post: the banner counts them.

---

## Round 3 - rules a ranked board cannot have (all S; from code reading, none reproduced)

### 3.1 Walls and guns can be placed anywhere: on infected, on men, on doors, across the map (sev 3) - confirmed
`Game.Build.cs:64-69` `CanPlace` tests map margin, `Open`, `slow`, `structAt` only. Buildings test reach, crowd and wall-in (`Game.Base.cs:257-311`). Bodies under a new piece are moved out (`ZombieHorde.cs:749-759`).
Fix: in `CanPlace` add `InReach` (wider for walls if wanted), refuse `grid.crowd[c] > 0`, cells holding a unit, and `grid.doorOf[c] >= 0`.
Verify: try a sandbag on a crowd and on the far edge of the map: red ghost, "Infected in the way" / "Too far".

### 3.2 Undo refunds the last placement in full, for ever (sev 3) - confirmed
`Game.Build.cs:106-118`; `lastBuilt` is cleared only by the next placement or by Undo (`:77`, `:87`, `:116`). A nest placed last and unhurt fights the wave and is undone for 220 and 2 force.
Fix: stamp `elapsed` when `lastBuilt` is filled; refuse after 10 s of game time; clear in `BeginWave`.
Verify: place a nest, wait for the wave, press Z: "Too late to undo".

### 3.3 A building going up is a free renewable wall (sev 3) - confirmed
`CancelRefund` 100% within 5 s else 75%, `SellRefund` 50%, neither looks at health (`Game.Base.cs:955-966`); `CancelSite`/`SellSite` have no under-attack test (`:969-991`).
Fix: scale both by `hp / maxHp`; no free cancel once `works.hitT > 0`.
Verify: let a site be bitten to half, cancel: about half back.

### 3.4 A building or wall over a garrison door makes the roof safe from melee (sev 3) - confirmed
No `doorOf` or `doorCell` test in `Game.Base.cs` or `Game.Build.cs` (grep: no hits). Doors are beaten only from the door cell (CR: `ZombieHorde.cs:881-894`, not re-read). Doors mend 18/s even while beaten (`Game.cs:1538`).
Fix: `CellProblem` and `CanPlace` refuse door cells and the cell in front; stop door mending for a few seconds after a hit.
Verify: try a Depot over a city door: refused with a reason.

### 3.5 Selling Depots keeps the men they allowed (sev 2) - confirmed
`ForceCap` (`Game.Base.cs:205`) is read only when ordering (`:886-888`); `SellSite` has no test. Skeleton Crew (`Upgrades.cs:85`) is free when already full.
Fix: refuse to sell a Depot when `ForceUsed > ForceCap - 8`, with a reason; show the force counter red with "over limit".
Verify: fill the force, sell a Depot: refused.

### 3.6 Repair is instant, the post heals to full for at most 300, REBUILD ALL does not say what it does (sev 3; price is the owner's) - confirmed
Sources: CR "repair is instant", PD "REBUILD AND REPAIR ALL is opaque".
`RepairPrice` (`Game.Build.cs:296-302`): post and walls pay `gone x Worth x 0.5`, so 4,000 health costs 300. `Repair` and `Restore` set `hp = maxHp` with no wave test (`:313-329`, `:370-389`). `Remember` stores single-cell pieces only (`:391-395`), so lost buildings are not rebuilt; the button's hold text does not say so (`Hud.cs:259`) and a mouse gets no hover text at all (item 4.6). `Docs/BASE_BUILDING.md:30` intends repair during waves, so only price and instant effect are in question.
Fix: price the post like buildings (1 per 8 health); refuse or slow repair on a piece hit in the last 1.5 s; hover/hold text with the split and "buildings are not rebuilt".
Verify: post at 10% under attack: Repair is refused or takes seconds, and costs about 450.

### 3.7 A barrel set off by a bite corrupts the horde arrays for that step (sev 2) - confirmed
Bite inside the tick loop (`ZombieHorde.cs:938`, loop from `:743`) -> `Game.DamageStructure` -> `Explode` (`Game.cs:1017`, `Game.Build.cs:407-410`) -> `DamageRadius` -> `Kill` -> `Remove` (`ZombieHorde.cs:393-405`, `:459`, swap with last) while the outer loop still holds `i`, then `:1034-1036` write the old body's position into the slot. Bloaters avoid it through `pops` (`:1085-1091`).
Fix: queue barrel blasts and run them after the loop beside the pops.
Verify: line of barrels under a wave with an assert on `count` unchanged inside the loop, or watch for bodies teleporting when a barrel goes.

### 3.8 The same seed is not the same wave (sev 2 for ranked) - confirmed
`SpawnZombie` uses `UnityEngine.Random` (`Game.Director.cs:301-312`), which other code draws from every frame. See also `audit-determinism.md` in the same folder (not part of this merge).
Fix: a `System.Random` per (seed, wave, push) for kind, pace and size.
Verify: bench, one seed twice: the `planLog` and the wave make-up match.

### 3.9 A wave that cannot finish spawning never ends (sev 2) - unverified (no stall found by CR or me)
`Game.Director.cs:289-298`: the 120 s safety applies only once `toSpawn == 0`.
Fix: if `toSpawn > 0` and no spawn succeeded for 30 s, zero what is left; guard `cand.Count == 0` in `PlanWave`.
Verify: force `SpawnZombie` to return false in the Editor: the wave ends after 30 s.

### 3.10 Demolition charge: 9,999 damage for about 85 supply, full refund on disarm (sev 2; owner) - confirmed
`Game.Lots.cs:312-331`, price `:34-39`, `Disarm` `:109-120`.
Fix: no kill purse for charge kills or a damage cap so brutes live; 50% back after 3 s.
Verify: bench line that uses charges: income per wave from charges falls.

---

## Round 4 - reading the screen (S unless marked)

### 4.1 Pins, marks, toasts and banners print over each other and over panels (sev 3, M) - seen by both players; clamp code confirmed, overlaps not re-measured
Sources: PD "map pins and push markers collide", PP 9. `Hud.Marks.cs` `Field()` (`:66-74`) clamps to a rectangle that ignores the toast column, the open card and the coach box; `121-768-card.jpg` shows the NORTH pin tucked under the NEXT box.
Fix: subtract the toast column and any open card from `Field()`; push overlapping marks apart along the edge; dark backing on pin text; draw the mark layer under opaque panels.
Verify: phone size with a drawer open and a toast up: no two labels share pixels.

### 4.2 Locked cards read as unit names; text clipped; twelfth build card cut (sev 3) - confirmed for the label, clipping seen by player only
Source: PP 10. `Hud.cs:1011` puts the lock's short word (the building's tag) where the price goes; `09-intro-22s.jpg` shows "ASSAULT / Fast, close in / BARRACKS".
Fix: "NEEDS BARRACKS" in the dim colour; "16 s" alone while it builds; edge fade or chevron when the drawer overflows.
Verify: fresh run, RECRUIT drawer: every locked card says NEEDS.

### 4.3 Building card: fifth train card cut, card covers the building, two sets of key numbers (sev 3, M) - keys confirmed, layout seen by player; PLAYTEST 16-18
Sources: PD "building card clips", CU "deck cards and train buttons show the same key numbers". Digits go to the open card first (`Hud.cs:410`, `Hud.Works.cs:155-160`) while the deck still shows 1-0 (`Hud.cs:372`).
Fix: toggle a root class when `trainRow` is shown and hide `.card-key` under it; fit five train cards; anchor the card clear of the picked building.
Verify: 1920x1080 and 1366x768, Barracks card open on the SUPPORT tab: five train cards visible, deck numbers dimmed, key 2 trains and the deck shows why.

### 4.4 Tech tree: disabled footer dead-end; drawer left open when placing from the tree; view does not come back (sev 3) - confirmed
Sources: PP 13, PP "placement: drawer stays open". Footer is disabled when a need is missing (`Hud.Tech.cs:399-403`); `TechPress` only toasts (`:434`). `TechPress` calls `ctrl.Place(t)` (`:444`) without the fold at `Hud.cs:396`. PLAYTEST 20 (view return) not re-checked.
Fix: footer acts on the first missing step ("BUILD BARRACKS 150"); fold the drawer in `TechPress`; filled background on the selected node; slide the view back after BUILD on a phone.
Verify: phone: tap locked AIRSTRIKE with no Barracks: the footer offers BUILD BARRACKS and placing starts with the drawer shut.

### 4.5 Rewards and effects nobody is told: survivors, roof search, the post's heal and gun (sev 3) - confirmed
Sources: PD "survivors event", PP "survivors reward, roof search", CR "post's heal and gun"; PLAYTEST 19. Survivors toast names no reward (`Game.Director.cs:490`; reward text only on success `:522`). The post heals within 18 m at 7/s and shoots to 30 m (`Game.cs:1507-1526`); its card says "Trains Riflemen. Force +20." (`Game.Base.cs:28-29`).
Fix: "Survivors: 3 to 5 men or 60 supply each. 100 s." on the toast and "+MEN" on the mark; post line "Heals men within 18 m; its gun covers 30 m" and the 18 m ring when picked; city building card: "Men on the roof shoot further and search it for supply".
Verify: wave 1 clear: the survivors toast names the reward; pick the post: the ring and the line show.

### 4.6 A mouse gets almost no tooltips; CALL WAVE +N and REBUILD ALL are unexplained (sev 3) - confirmed
Sources: CU "mouse players get almost no tooltips", PD polish, PP "unexplained readouts". `Btn` starts its hold timer only for non-mouse pointers (`Ui.cs:391`); hover is wired by hand in three places. Nothing on speed, STATS, pause, CALL WAVE (`Hud.cs:108`), order buttons.
Fix: in `Btn`, on `PointerEnter` with a mouse and `hold != null && hover == null`, schedule `hold(true)` after 0.4 s, `hold(false)` on leave or press. Add hold text to CALL WAVE ("+N supply for the seconds skipped"), speed, pause, STATS.
Verify: desktop: rest the mouse on REBUILD AND REPAIR ALL and on CALL WAVE: a sheet explains each.

### 4.7 Card text describes squads; no health, damage or reach numbers anywhere (sev 2) - confirmed
Sources: CU "deck tooltips still describe squads", CU "no health, damage or reach numbers". `UnitSpec.cs:21-25` ("Rifle Squad / Four riflemen") is the card's title and text (`Hud.cs:290`) while it trains one man. Facts line is price, time, force (`Hud.cs:292`).
Fix: one-man names and texts; a facts line "health N, reach N m, damage N/s" from `UnitSpec` times `game.up`.
Verify: hover RIFLEMAN: "Rifleman", one man, numbers.

### 4.8 The film's last captions sit behind the NEXT line (sev 3 on first run) - confirmed
Source: PD. `09-intro-22s.jpg`; `Intro.cs:444-447` moves the subtitle to the top centre at y -190 when the HUD returns, where the coach box is.
Fix: hide `coach` while `Intro.Talking`, or put the caption in the lower third.
Verify: first run, do not skip: both captions are readable.

### 4.9 Phone readouts and prompts: IDLE chip shifts the row, LINE UP has no prompt, REBUILD ALL pill vanishes at wave start, 30 s breaks (sev 2 to 3) - confirmed
Sources: PP "unexplained readouts", PP "LINE UP shows no prompt", PP 11. `Hud.Phone.cs:90` shows the IDLE chip only when idle > 0. LINE UP is a `tool`, not a `mode` (`RtsController.cs:248-253`), and the strip shows only for modes (`Hud.cs:1025`). The pill needs `open == 1 || !waveActive` (`Hud.cs:1007`). `BreakTime = 30f` (`Game.cs:66`).
Fix: keep the IDLE slot (dim at 0); show the strip prompt "Drag on the ground to draw the line" while the tool is armed; keep the pill in a wave on Compact; stop the break clock while siting on Touch, or a longer break on Compact (owner).
Verify: phone: arm LINE UP: the prompt shows; chips do not move when a man goes idle.

### 4.10 Labels that disagree with what they do; one-tap upgrade purchase (sev 2) - confirmed
Sources: CU "labels that disagree", PP "upgrades: one tap buys", PD polish. FORCE FULL from two below the limit (`Hud.cs:885`, `:1012`); Sound default 0.8 lights MEDIUM (`Sfx.cs:11`, `Hud.Menus.cs:226`); Full screen shows no state (`:240`); perk named Barracks (`Meta.cs:23`); NEXT step 1 says RECRUIT tab and opens the post's card (`Hud.Next.cs:112`); "by the park" always (`:174`); `Meta.Buy` on one tap (`Meta.cs:33-40`).
Fix: "FORCE NEARLY FULL" until `pop >= cap`; default Master 2/3; ON/OFF for full screen; rename the perk "Bunks"; step 1 calls `OpenDeck(0)`; drop "by the park"; two-press BUY.
Verify: read each label against its state.

---

## Round 5 - desktop depth, settings, access, and the ranked foundation

| # | Item | Sev | Effort | Status | Fix, files, verify |
|---|---|---|---|---|---|
| 5.1 | Desktop has no idle-troop finder; groups are undiscoverable; Shift+digit with nobody picked wipes the group (CU) | 3 | S | confirmed (`Hud.Phone.cs:26-60` touch-only, `Hud.uss:523`; `RtsController.cs:143` one caller; `:432-436`) | Show IDLE and group chips for a mouse, bind a key to `SelectIdle(true)`, ignore Shift+digit when `selected.Count == 0`. Verify: desktop, idle chip appears and picks idle men. |
| 5.2 | Key list incomplete; Ctrl combinations act in game; no rebinding (PD, CU) | 2 | S | confirmed (`Hud.Menus.cs:14-19` against `RtsController.cs:384-440`) | Add P, I, backquote, groups, Delete, middle-drag, right-click repeat to `MouseKeys`; return early from `Keys` when Ctrl is held. Rebinding later. Verify: every key in `Keys` is on the page. |
| 5.3 | Settings written without `PlayerPrefs.Save()` (CU) | 2 | S | confirmed that only `Meta.cs:38, :60` and `Intro.cs:67` save; loss in the web build unverified | Save in `Hud.Choice`'s handler, `Ui.SetGraphics/SetSize`, tip keys. Verify: web build, change Sound, reload the tab at once. |
| 5.4 | Settings lack camera speed, edge-scroll switch, separate volumes, flash and shake switches (CU) | 2 | M | settings list confirmed (`Hud.Menus.cs:223-242`); CameraRig lines not re-read | Add `Choice` rows backed by PlayerPrefs. |
| 5.5 | No colour-blind, reduced-motion or phone text-size options (CU) | 2 | M | unverified beyond the settings list | High-contrast palette swap, hatch on refused ghost cells, Flashes OFF. |
| 5.6 | Minimap takes no orders, red against green only, no alarm marks (CU) | 2 | M | confirmed (`Minimap.cs:24-27`, `:99-104`) | Right-click sends picked troops; troops in a colour that differs in lightness; plot `game.alarms` (shares code with 1.5). |
| 5.7 | Long toasts cut on a phone; no message log (CU) | 2 | S | unverified (CU's own estimate from character counts) | Shorten unlock toasts or allow three lines; "last messages" on THIS RUN. |
| 5.8 | Ranked rules from the design are not built: perks off, platform caps equal, a score; tech tree freezes the fight (CR) | 4 for ranked | M to L | confirmed absent (searched `ranked`, `Meta.Off`, `Score`: only a comment at `Game.cs:126`; caps at `Game.cs:57, :123-124`; `Meta.Apply` `Meta.cs:42-51`; tree hold `Game.cs:515, :526`) | `Game.ranked`; `Meta.Off`; force `web = true`; score in `EndWave` and `ShowEnd`; tree read-only during a wave in ranked. Needs the owner's rules first. |
| 5.9 | Path search floods the map when a goal is sealed; area damage scans the whole horde (CR) | 2 | M | unverified (not profiled by anyone) | Cap `FindPath` nodes; walk cell lists in `DamageRadius`/`DamageCone`. Profile first. |
| 5.10 | Leftovers and guards: money actions with no state test, forward-base takeover in Classic, unused win state, stale texts; pause leaves effects running; small polish lists (CR, CU, PD polish, PP small faults) | 1 | S each | state guards and `Pace` confirmed (`Game.cs:526`); the two players' polish lists not checked item by item | Take as time allows. One worth pulling forward: the release that ends hold-to-skip opens the Command Post card (PP t03; `09-intro-22s.jpg` shows the post card open after a click-skip on desktop too). |

---

## What no auditor examined (gaps)

1. **A real phone.** All touch play was headless Chrome at 812x375. Not seen: iOS Safari and Android Chrome, notch and home-bar insets, the browser's own gestures (back swipe, pull to refresh), audio unlock on first touch, real full screen, frame rate and heat at 2,600 bodies, memory limits on reload.
2. **Sound.** Both players ran headless. Nobody heard the voice lines, the 20% death scream, alert sounds, or checked that the mix tells the player a wall is going. Round 1.5 leans on sound cues that nobody has tested.
3. **Waves past 4.** Neither player got further without the probe, so twists (Brutes, Tide, Runners, Screamers), spitters, bloaters, the risen, brutes at walls, and the HUD at 2,000+ hostiles were not played. Readability at the point a ranked run is decided is untested.
4. **AC-130, gunship, helicopters, trucks and mortars on touch.** The phone player called only the airstrike. The gunner screen's touch controls (`Spectre.cs`, `Hud.Menus.cs` `BuildSight`) were not driven. On desktop three AC-130 shots scored no kills and the cause was not found.
5. **Roofs and the city.** Garrisoning, searching, survivors rescued successfully, supply-drop pickup, demolition charges and disarm, infected-inside ambush: read in code, not played by either player.
6. **Research and add-ons.** Armory research, Tech Annex, Double Bay, the Motor Pool add-on flow: not played on a phone, barely on desktop.
7. **Force limit and Depot flow** (the FORCE FULL pill, BUILD DEPOT button, refusing orders at the cap): not played.
8. **Loading and failure.** First-load time and size, the WebWarm stage, what the page shows when WebGL 2 is missing or memory runs out, and a reload mid-run (the run is simply lost; there is no checkpoint, `beforeunload` only warns).
9. **Persistence.** Whether best wave, commendations, perks and settings survive a reload, a private window, or cleared site data in the web build (5.3 is a guess until tested).
10. **Other window shapes.** Only 1920x1080, 1366x768, 812x375 and 390x844. Not seen: tablets, ultrawide, a small desktop window, browser zoom, Interface size SMALL and LARGE, Graphics levels.
11. **Other browsers.** Firefox and Safari on desktop: Alt opens the menu bar in Firefox on Windows (Alt+digit is the group recall), Ctrl+digit changes tab, F11 and Esc in full screen.
12. **The STATS panel and the THIS RUN page** as tools for understanding a loss: opened, not assessed.
13. **Street view (Tab) and cutaway (T)**: not played.
14. **Menu keyboard navigation** (W/S and arrows in menus, `Hud.Menus.cs:443-452`) and whether game keys leak into menus the way they leak into the film (1.2).
15. **The command post itself under a dense crowd.** `audit-difficulty.md` (same folder, outside this merge) could not settle whether infected climb onto the post and stop biting (`ZombieHorde.cs:928`). Worth one look in the Editor together with 1.3.
16. **Ranked plumbing**: no score, no submission, no anti-tamper, no replay. `audit-determinism.md` and `research-backend.md` in the same folder cover design; nothing exists to audit yet.
17. **Language and text length**: English only; no auditor looked at whether labels survive longer strings.
