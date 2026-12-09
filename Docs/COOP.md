# HORDE.EXE - Co-op and the quick loop

Status: design, 2026-12-09. The owner asked for a co-op mode "where players can play together" and named Yet Another Zombie Defense HD as the game that "nails this quick loop". Research and sources: `Docs/audits/COOP_RESEARCH.md`. Co-op is its own game mode: a player hosts a match and friends join, as in the reference game. **It never counts for ranked. Ranked is solo and rigid; co-op is for playing together.** It is built on the same deterministic simulation and command layer as ranked (`Docs/RANKED.md` section 7), so it comes after those.

## 1. What the quick loop is, and where HORDE.EXE stands

Yet Another Zombie Defense HD drops the player into night 1 with a pistol and no setup. Kill the wave, spend the night's cash in the shop, repeat until dead. Enemy numbers, health and speed grow every night and the player's power is capped, so every run ends. Reviews praise exactly that: quick, readable, "one more go".

| The loop's rule | HORDE.EXE today | Change |
|---|---|---|
| Seconds from PLAY to the first shot | A film on the first run, then 45 s before wave 1 | The film only on the very first visit and skippable at once; the first wave's countdown short (15 s) with CALL WAVE lit; the starting riflemen already on the line |
| No dead time between fights | 30 s breaks, the draft holds the fight still | Keep 30 s as the ceiling; READY (the existing CALL WAVE) ends the break at once and pays for the seconds skipped; in co-op the break ends when every player is ready |
| A run fits a sitting | Bots fall in wave 4 to 8, 6 to 18 minutes (`BALANCE_HARD.md`); a strong player's ceiling is not yet bounded (`audits/RUNS_MUST_END.md`) | The wave clock and the steeper late growth (Track A) bound it. Target: a strong run ends inside 30 to 40 minutes |
| Dead to playing again in seconds | End screen, then PLAY AGAIN reloads the scene | PLAY AGAIN starts the next run directly, no title in between; in co-op REMATCH keeps the room |
| The end says what you achieved | Wave and numbers, no cause, no best | Fix round 1: cause of loss, NEW BEST, one wave number |

These go into the fix rounds; none of them waits for co-op.

## 2. Co-op: what the players get

- **2 players first, built for up to 4.** Every browser simulates the whole fight (2,600 bodies), so the slowest device sets the pace. Phones can join; whether a mid-range phone keeps up is measured before it is promised.
- **One base, one army, one supply.** Both players command the same troops and spend from the same pool, like shared control in an RTS. It needs no new rules for who owns what, it lets one player build while the other fights, and it is what the sim already is. A small tag shows who gave an order; a ping (hold on the map) points the other player at a place.
- **Draft cards alternate.** Player 1 picks after odd waves, player 2 after even ones; the other sees the three cards and the pick. The pick has a clock (20 s) so one player cannot hold the game.
- **Host a match.** CO-OP on the title has HOST and JOIN. HOST creates a room and shows a 4-letter code and a link; the host sees who has joined and presses START. JOIN takes a code (or the link opens it directly). The host can mark the room open, which lists it under JOIN for anyone; the default is invite only.
- **Pause is shared** and anyone can lift it. A player who drops is shown as disconnected; the other can keep playing alone (the run continues, marked as such) or wait.
- **No ranked, no prize board.** A co-op run asks for no address, takes no ticket and is never submitted. The end screen shows the team's result and each browser keeps its own co-op best. Casual rules apply (permanent perks are off in co-op so both players simulate the same game).

## 3. How it works

```
Browser A  --orders-->            <--orders--  Browser B
              \                    /
               Relay (one small Node process, WebSocket)
               - owns the clock: a turn every 100 ms (3 ticks)
               - stamps each order with player and the tick it will run at (2 turns ahead)
               - sends every turn, even an empty one, to all players
              /                    \
Browser A runs tick N only when it has turn N      Browser B the same
Every 30 ticks each browser sends a state hash; the relay compares them
```

- **Server-ordered commands, not peer to peer.** Each browser sends its orders to the relay; the relay puts them in one order and gives them a tick; every browser applies the same orders at the same ticks. Nobody waits on the slowest connection for every turn: a slow client falls behind by itself and catches up by running several ticks a frame.
- **Input delay about 200 to 300 ms.** Orders run two turns after the relay receives them. For RTS orders (move, build, train) players do not notice that; the order's sound and marker play at once so it feels immediate.
- **Desync is detected, not hidden.** State hashes every second. On a mismatch the run stops with a plain message and both logs are kept for debugging. The determinism test in the bench exists to make this never happen.
- **No joining mid-run** in version 1. The room locks at start.
- **Transport: WebSocket** from the page (a few lines in `Horde.jslib`). WebRTC was considered and dropped: Unity's package does not support WebGL and about one connection in five would need a paid relay anyway.
- **Why not Vercel for the relay.** Its functions can hold a WebSocket now, but the free plan cuts connections at 300 s and two players can land on different instances. A relay needs one long-lived process.

## 4. What it costs and what needs a yes

Local build and test need nothing: the relay runs on this machine and two browser windows play each other.

To put co-op online the relay needs a host. Options today:

| Host | Cost | Catch |
|---|---|---|
| Fly.io, one 256 MB machine | about $2 a month | New account and a card |
| Render | free, or $7 a month always-on | The free one takes about a minute to wake |
| Cloudflare Durable Objects | free to about 28 room-hours a day, then $5 a month | Cloudflare-specific code |

**Needed from the owner, when the local build works: which host, and the account for it.**

## 5. Build order

1. The deterministic simulation and the command layer (shared with ranked).
2. Player ids on commands; the per-player order tag and ping.
3. The relay (Node, `ws`), rooms and codes, turn clock, hash comparison, the command log.
4. Game: lobby screen (create, join by code or link, ready), the lockstep driver (run a tick only when its turn has arrived, catch up, stall mark), shared pause, alternate draft picks with a clock, disconnect handling, REMATCH.
5. Test on this machine: two headless browsers through the local relay, a full run, hashes equal at every check; then with one browser throttled and with 200 ms of added delay.
6. Online, after the owner picks a host.

## 6. Risks

1. Determinism across two different browsers and devices is argued from the WebAssembly specification and not yet tested. Co-op is stricter than ranked here: ranked replays in one known browser, co-op needs any two to agree.
2. Catch-up speed in a browser at 2,600 bodies is not measured. If a phone cannot run faster than real time it cannot recover from a stall and would have to be dropped from the room.
3. The first load is about 70 MB between the invite link and the lobby. The lobby should open on a light page while the game loads behind it.
4. Shared supply with strangers is the main complaint about the reference game. Rooms are invite only unless the host opens them.
