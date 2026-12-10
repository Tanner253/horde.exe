# HORDE.EXE - Ranked mode, leaderboard and anticheat

Status: **approved by the owner on 2026-12-09 ("build everything"), with two changes already folded in: identity is a typed Solana address with nothing to sign, and no legal section.** The build and local end-to-end test go ahead. Hosted accounts (section 10, items 4 to 6) are still asked for one by one when the local flow works. Ranked is solo only. Co-op play, asked for the same day, is a separate mode that never counts for ranked; it is designed in `Docs/COOP.md` and reuses the deterministic simulation and the command layer described here.

Background reading, all in `Docs/audits/`:
- `DETERMINISM.md`: how repeatable the simulation is today (it is not), with the evidence.
- `RUNS_MUST_END.md`: whether every run ends, with the formulas.
- `RANKED_BACKEND_RESEARCH.md`: hosting prices and the data model, with sources. (Its wallet sign-in part is not used: the owner chose a typed address.)

## 1. What the owner asked for

A global leaderboard where the best player of a season is paid in Solana by the owner, by hand. Only the top scorers matter: a run that does not beat the bottom of the board is dropped. Cheating has to be stopped as far as it can be, and the game has to be hard enough that every run ends.

## 2. The short version

1. **The browser is hostile.** Anyone can edit memory, change the WebAssembly file, call game functions from the console, or script the inputs. So nothing the browser *says* about a run is trusted. The browser only sends what the player *did* (their orders, each stamped with a simulation tick), and the server works out the result itself by replaying those orders in a clean copy of the game.
2. **That needs the game to replay exactly, and today it does not.** Three identical bench runs give three different results (`DETERMINISM.md` section 2). Making the simulation repeatable is the biggest piece of work in this plan. It is game work, and it also fixes two things players feel today: fast machines shoot faster than slow ones, and 3x speed weakens fast guns.
3. **A run enters the board only after a full replay.** A fixed top N per season (proposed: 100). A submitted run is replayed only if its claimed score beats the current Nth score; otherwise it is dropped and only abuse counters are kept. Every run on the board has therefore been replayed.
4. **Automatic checks decide who is on the board. The owner decides who is paid.** Replay proves the orders produce the score. It cannot prove a person, and not a program, gave the orders. So the payout step has a manual review of the top entries and a live confirmation run by the winner, written into the rules.
5. **No code touches money.** The system stores the Solana address each player typed in and produces an export of the verified top players. The owner sends the prize by hand. No private key, seed phrase or token transfer exists anywhere in the code.

## 3. What can and cannot be stopped

| Cheat | Stopped by | How well |
|---|---|---|
| Sending a made-up score | The server never accepts a score. It replays the orders and computes the score itself. | Fully |
| Editing memory (more supply, stronger men, an unkillable post) | The replay on the server runs a clean game. The edited client's orders do not produce the claimed result there, so the run is rejected at the first state check that differs. | Fully |
| A modified WebAssembly or JavaScript bundle | Same. The server replays on its own clean copy of the exact build the ticket names. | Fully |
| Calling game functions from the browser console (`game.SendMessage(...)`, the `?probe` helper) | Same, and the ranked build ships without the probe, the autopilot and the debug keys. | Fully for effect; the hooks are also removed |
| Replaying someone else's run, or the same run twice | One ticket, one run. The ticket carries its own seed and belongs to one browser session. A replay hash can only be used once. | Fully |
| Slowing the game down to think, or pausing to plan | The server times the run with its own clock, from the ticket to each wave report to the submission, and compares with the simulated time. A ranked run has a pause allowance (section 5). | Well. Thinking time inside the allowance is legal. |
| Many addresses from one person | Addresses are free, so this cannot be prevented. It is made pointless: only one prize, limits per device and network and not only per address, and the payout review looks for shared devices among the top entries. | Partly; enough because extra addresses do not multiply winnings |
| A bot that plays through the real game, or a search over inputs done offline ("tool-assisted") | Not detectable by replay: any legal sequence of orders verifies. Mitigated by a fresh seed per attempt, a ticket expiry, limits on attempts, order-rate statistics, publishing top replays, and the live confirmation run before payout. | **Not fully. This is the honest limit of any replay system.** |
| A hired player, or a run played by someone else | Not detectable. The owner's review before payout is the only check. | Rules only |

The speed bump: the ranked build is minified and has its debug hooks stripped. That stops casual poking from the console. It is not a defence and nothing depends on it.

## 4. Identity

- **An address at the menu, nothing to sign.** RANKED on the title asks for a Solana address: the player types or pastes it once and the browser remembers it. No wallet connection, no signature, no extension, so it works the same on a phone. The page and the server both check that it is a well-formed address (base58, 32 bytes) so a typo is caught before a run is played for nothing. Casual play needs no address.
- **What an address is here.** It is where the prize would be sent and the name on the board. Nothing proves the player owns it, and nothing needs to: a run submitted under somebody else's address can only win that person the prize. For the same reason the server never limits or blocks by address alone (anyone could type a rival's address to use up their attempts): tickets, limits and bans attach to the browser session, the device hash and the network.
- **What is stored.** The address string, and an anonymous session cookie the server issues on the first ranked visit. Never a private key or seed phrase; the game never asks for one and has no field for one.
- **Device fingerprint.** When a ticket is asked for, the page computes a hash from the canvas, the graphics card string, the audio stack, the screen and the time zone. The server stores only a keyed hash of it, next to a hash of the network prefix. It is what the attempt limits count on and what links entries for the payout review. It is computed in the browser, so a cheat can fake it and identical phones collide: it limits and flags, and is never a reason to ban by itself.

## 5. Ranked rules

These change only ranked runs. Casual play keeps its perks, film and settings.

| Rule | Proposal | Why |
|---|---|---|
| Seed | A fresh server seed for every ticket | A shared daily seed lets players rehearse the city and lets one solved order list be passed around |
| Platform limits | Web limits everywhere (2,600 alive), fixed 30 ticks a second | Same game on a phone and a desktop |
| Perks and film | Off. No permanent perks, no free rerolls, no opening film | Everyone starts equal; the film changes the start state |
| Speed | 1x, 2x, 3x allowed | With a fixed tick, speed no longer changes the fight |
| Pause | Allowed, with a total allowance per run (proposed: 10 minutes, counting the draft and tech screens). No orders while paused | Unlimited pause is unlimited planning time. The server enforces it with its own clock |
| Leaving the tab | The run pauses and the allowance runs down | No stall by hiding the tab |
| Resume after a reload | Not in ranked. A reload ends the run; the score so far can still be submitted | A resume cannot be replay-verified |
| Tickets | One active ticket per browser session; a ticket expires (proposed: 3 hours); proposed 10 tickets a day per device and a wider limit per network | Bounds brute force and farming |
| Score | Points for what the player does, not only for how long they last: see 5.1. Ties: the earlier verified submission ranks higher | A player who uses every mechanic well must place above one who does the bare minimum and survives |
| Season | Proposed: one month. A board of 100. The board freezes at the season's end; payout follows the review | |
| Prize | One prize, one person. The winner plays one confirmation run on a fresh seed at an agreed time, screen-shared, before payment | The one check a bot or a bought run cannot pass |

Every number in this table is the owner's to change.

### 5.1 Score

The owner's rule: rank by score, where combos and actions in the game give points, so a highly skilled player who works every mechanic places above someone who does the bare minimum and survives a long time.

The score is counted inside the simulation, tick by tick, so the server's replay recomputes it exactly and a client cannot claim points it did not earn. It is shown live in every mode (a counter and the multiplier in the top bar, points popping where they are earned, a breakdown on the end screen); only ranked submits it.

| Source | Points | Notes |
|---|---|---|
| Kill | plain 1, runner 2, armoured 3, spitter 5, bloater 5, screamer 8, brute 25; times the multiplier | The bulk of a score. A wave's bodies are fixed, so this cannot be farmed |
| Wave cleared | 300 x wave | Surviving still counts, but it is not the whole score |
| **Multiplier (x1 to x5)** | Rises with skilled play, falls with losses; applies to kill points | The heart of it. See below |
| Multikill | 10 or more with one blast, strike or burst: 5 x the count | Grenades, mortars, barrels, airstrikes, the AC-130, demolition |
| Clean wave | No men lost: 150 x wave | |
| Sealed wave | No wall, gun or building lost: 150 x wave | |
| Untouched | The Command Post took no damage: 100 x wave | |
| Fast clear | Up to 200 x wave, scaled by how far under the wave's par time it was cleared | Rewards killing power over stalling |
| Early call | 10 for each second of the break skipped, times the wave | Risk taken on purpose |
| Arsenal | 100 x wave for each kind of weapon beyond the third that made 25 or more kills in the wave (2% of the wave's bodies once that is more) | Riflemen alone score less than a mixed force with guns, mortars, calls and roofs in use |
| Field work | Crate that came down and was fetched in the same wave 150; survivors brought in 100 a man; a building searched 100; a brute killed before it touched a wall, a door or a soldier 75. Field work fills the meter only during a wave | The risky jobs outside the wall |

**The multiplier.** It starts at x1 and has a meter. The meter fills from the skilled events above (multikills, brutes stopped short, an early call, field work, a clean or sealed wave) and from kills themselves at a slow rate. It drains slowly with time during a wave and sharply on a loss: a man lost, a wall breached, a building lost; damage to the Command Post drops it a whole step. So x5 is held only by a player who is killing fast with every tool and losing nothing, and a passive defence that bleeds men sits at x1 or x2 on the same kills.

Why it cannot be farmed: every source is tied to a wave's fixed bodies or to a once-a-wave event; nothing pays for time passing; the wave clock (below) ends a stalled wave; and the replay recounts every point.

The numbers are a first proposal. They are tuned on the bench so that, on the same seed, the skilled bot's score for a wave is two to three times the bare-minimum bot's, and a strong run that falls two waves earlier than a passive one still outscores it.

**Every run must end.** Today it does in the limit, but the wave by which perfect play must lose is not proven, and two holes make late waves easier, not harder (`RUNS_MUST_END.md`): sleeping infected take up wave slots, and nothing makes a long wave cost anything. Three changes close this without touching waves 1 to 8, and a bench proof follows them (Track A, in `BALANCE_HARD.md`): sleepers stop counting against the wave, a wave clock sounds the next horn whether or not the wave is cleared, and the late-game health step grows faster each wave.

## 6. How a ranked run flows

```
Title: RANKED  ->  type or paste a Solana address (once)
PLAY RANKED    ->  server issues a ticket for { address, session, device hash }   (/api/ranked/ticket)
                   { ticket id, seed, build id, rules version, issued at, expiry }, signed by the server
The game starts from the ticket's seed with the ranked rules.
Every order the player gives is recorded with its tick number.
At the end of each wave the page reports { ticket, wave, tick, state hash }   (/api/ranked/wave)
                   The server stores its own clock time for each report.
The post falls ->  the page submits { ticket, order log, state hashes, claimed score }   (/api/ranked/submit)
Server, at once:   ticket valid, owned, not expired, not used; build still supported;
                   wave reports complete and in order; server-clock time fits the pause and speed rules;
                   log size and order rate within limits.
                   Claimed score below the board's cutoff -> dropped, counters only.
                   Otherwise -> queued for replay, shown as "pending".
Verifier:          loads the exact build, replays the orders with no graphics, compares the state hash
                   every 5 seconds of game time. First mismatch -> rejected. Clean -> the server's own
                   score goes on the board as "verified".
```

The claimed score is only used to decide whether a replay is worth doing. A lie costs the liar a ticket and a rate-limit strike, and costs the server one replay that stops at the first mismatch.

## 7. The game-side work (the large part)

From `DETERMINISM.md` section 4.2. Each step keeps the game playable and is checked by a replay test in the bench.

| # | Change | Also fixes for every player |
|---|---|---|
| 1 | A fixed simulation tick (30 a second) with an accumulator; speed means more ticks per frame; cooldowns carry their remainder | Fast machines and 1x no longer shoot faster than phones and 3x |
| 2 | Everything that changes the result runs inside the tick: called gunship, AC-130, airstrike, demolition, helicopter crash, the draft delay | The same |
| 3 | All simulation dice on their own seeded generator, drawn only inside the tick. Effects and sound get a separate one | The bench stops being noisy, so balance questions need fewer runs |
| 4 | The camera and the animation no longer feed the simulation (stuck bodies, muzzle positions, the AC-130's aim) | |
| 5 | One canonical start: `StartRun` resets all simulation state; ranked forces web limits, no perks, no film | |
| 6 | A command layer: every order becomes a small record (tick, kind, ids, cells) applied at the start of the next tick. The recorder is that queue. Units get stable ids | |
| 7 | A state hash every 150 ticks | |
| 8 | A replay mode in the web build (takes a log, runs with cameras off, returns the hashes and the score) and a driver for headless Chrome | |
| 9 | A determinism test in the bench: record a bot run, replay it twice, compare. Run before every deploy | One stray random call would silently break ranked; this catches it |

The replay runs **the same WebAssembly file the player ran**, in headless Chrome. WebAssembly arithmetic is specified exactly, and this build keeps its maths inside the wasm file, so the same file should give the same result in every browser on every processor. That is argued from the specification and still has to be tested across Chrome, Firefox and Safari. A native server build would be faster but uses different maths code and should be assumed not to match; it stays the tool for the balance bench.

Measured today on the native bench: a run is simulated at about 8 to 12 times real time on one core, so a 10-minute run takes about a minute to replay. The speed inside headless Chrome is not measured yet; it is the first thing to measure once step 8 exists.

Steps 1 to 5 are worth doing whether or not ranked ships, and are scheduled inside Track A. Steps 6 to 9 are ranked-only and wait for the yes.

## 8. The server

| Part | Choice | Cost |
|---|---|---|
| Page, build files, API | The existing Vercel project, with plain Node functions under `/api` | Free on Hobby. Vercel's Hobby plan is for non-commercial sites and they can pause a project over it; Pro is $20 a month if that ever matters |
| Database | Postgres on Neon (free tier: about 0.5 to 1 GB, sleeps when idle) | $0 in a pilot; about $5 to $20 a month at 1,000 ranked runs a day |
| Nonces and rate limits | The same Postgres at pilot size. A Redis (Upstash, free tier) only if volume needs it | $0 |
| Order logs | A column in Postgres. About 10 to 50 KB a run, and only board runs are kept | $0 |
| Verifier | One small program (Node driving headless Chrome) that takes pending runs from the database. In a pilot it runs on the owner's PC, started by hand or on a schedule. For an always-on board: one Fly.io machine that starts when work arrives and stops when idle | $0 on the owner's PC; about $1 to $12 a month on Fly.io at 100 replays a day |
| Admin | A private page behind a long random token: the verified top N with wallet addresses, device and network overlaps among them, a CSV export, ban and review buttons | $0 |

Because only runs that beat the board's cutoff are replayed, the verifier's load is small and does not grow with the number of players, only with how often the board changes.

**Total: $0 a month with the verifier on the owner's PC; about $1 to $12 a month with a hosted verifier; $20 more if Vercel Pro is ever needed.** First-visit downloads are the other cost to watch: each new player downloads about 71 MB, so the free plan's 100 GB is about 1,400 new players a month and Pro's 1 TB about 14,000.

Tables (short form; the research file has a longer list): `sessions`, `devices` (keyed hashes), `seasons`, `builds` (active, grace, retired), `tickets` (with the address), `wave_reports`, `runs` (pending, verified, rejected, flagged; the order log; the server's score; the address), `board` (top N per season), `flags`, `bans` (by device, network or address), `counters` (attempts per session, device, network prefix), `admin_log`.

Endpoints: `GET /api/season`, `POST /api/ranked/ticket`, `POST /api/ranked/wave`, `POST /api/ranked/submit`, `GET /api/leaderboard`, `GET /api/runs/{id}` (verified runs are public, replays included), `GET /api/admin/export`, `POST /api/admin/ban`, `POST /api/admin/review`, `POST /api/admin/season/freeze`. Every public one is rate limited by session, by device hash and by network prefix together.

**Builds.** A replay is only valid on the exact build it was played on. Each deploy gets a build id; the ticket pins it; the server keeps the files of the last builds; a build stays valid for 24 hours after it is replaced, then tickets on it are refused. Deploys during a season therefore do not break runs in progress.

## 9. The season catalog and paying winners

- **Seasons**: a name, start and end, rules version, board size, state (open, frozen, paid).
- **Ranked versus casual**: casual runs never reach the server. The title shows the season, the player's best verified run and rank, and the board.
- **The board**: rank, short wallet address, score, wave, date, a "verified" mark, and a link to the run's replay summary. A pending run shows as pending and is not ranked.
- **Run history**: kept for runs that reached the board (including ones later pushed off it) and for rejected or flagged runs, which are evidence. Runs below the cutoff leave only counters.
- **Payout, by hand**: at season end the owner freezes the board and opens the admin export: the top N with full wallet addresses, each run's replay result, and the overlap report (shared device or network hashes among finalists, wallet age). The owner reviews the top entries, arranges the winner's confirmation runand sends the prize from their own wallet. The owner then marks the season paid, with the transaction signature as a note. The system never holds or sends funds.

## 10. What needs the owner's yes

| # | Decision | Recommendation |
|---|---|---|
| 1 | This design: a typed Solana address, a ticket per run, order log, replay in a clean build, a top-100 board, manual payout | Yes |
| 2 | The ranked rules in section 5 (per-ticket seeds, 10 minutes of pause, no resume, the score formula, one-month seasons, the confirmation run) | Yes, or change the numbers |
| 3 | npm packages for the server and the page, all free and open source: `pg` or `@neondatabase/serverless`, `@electric-sql/pglite` (a local Postgres for tests), `puppeteer-core` (drives the Chrome already installed) | Yes. Needed to build and test locally |
| 4 | A Neon account (free tier) for the hosted database | Yes, when the local flow works. Not needed to build and test locally |
| 5 | Vercel Pro, $20 a month | Optional. Only if Vercel objects to a prize game on the free plan, or downloads pass 100 GB a month |
| 6 | Where the verifier runs: the owner's PC (free, by hand or scheduled) or Fly.io (about $1 to $12 a month, needs an account and a card) | The owner's PC for the pilot |
| 7 | The device fingerprint | Yes, as a secondary signal only |

With a yes on 1 to 3, the whole flow (address entry, ticket, submission, replay verification, board, admin export) is built and tested end to end on this machine, followed by a red-team pass that tries to cheat it and a written list of what it caught and what it cannot. Items 4 to 6 are only needed to put it online.

## 11. Build order after the yes

1. Game: steps 1 to 5 of section 7 (already under way in Track A), then 6 to 9, with the replay test in the bench.
2. Measure replay speed and cross-browser identity (Chrome, Firefox; Safari when a device is at hand).
3. Server: schema, auth, ticket, wave report, submit, verifier, board, admin export. Local Postgres.
4. Game and page: RANKED on the title, the address field, the board, the end screen's submit and status.
5. Red team: a workflow of agents that try memory edits, a modified build, forged logs, replayed logs, clock tricks, ticket abuse and multi-address farming against the local stack. Written results in this file.
6. Put it online (needs items 4 to 6 above).
