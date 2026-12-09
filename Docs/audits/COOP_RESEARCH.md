# HORDE.EXE co-op research: the quick loop of Yet Another Zombie Defense HD, and how to build online co-op on the deterministic command layer

Date of research: 2026-12-09. Web reading only. Nothing was built, installed, downloaded, signed up for or changed in any repo.
Prices and limits were read from the vendors' own pages on that date unless marked "recalled" (from memory, not re-read) or "not verified".
Repo facts come from `Docs/RANKED.md`, `Docs/audits/DETERMINISM.md`, `Docs/GAME_DESIGN.md` and `ranked-quality/research-backend.md`.

Contents
- Part 1. Yet Another Zombie Defense (YAZD) and YAZD HD: facts, reception, what "nails the quick loop" means, lessons for HORDE.EXE
- Part 2. Online co-op for a deterministic Unity WebGL game: lockstep, transport, hosting prices, rooms, player count, shared control, boards
- Part 3. Recommended architecture, monthly cost, what needs a new account or payment
- Part 4. What I could not verify
- Sources

---

## Part 1. Yet Another Zombie Defense HD

### 1.1 What it is

| Fact | Source |
|---|---|
| Top-down twin-stick zombie shooter with tower-defence elements by Awesome Games Studio (Poland). Original: Xbox Live Indie Games 2010, Steam 28 Mar 2014, free today. HD remaster: Steam 25 Aug 2017, $3.99; later Xbox One (Jun 2018), Switch and PS4 (Apr 2019), iOS. | Steam app data for 270550 and 674750; Co-Optimus; Nintendo Life; Cubed3 (mentions the 2010 original) |
| One map: an empty lot with one street lamp in the middle. No story. Four characters that differ only in looks. | NamuWiki; TheXboxHub; Cubed3 |
| The goal is a score. The store text says outright that you will lose and the only question is how long you last. | Steam store text; Nintendo Life listing |
| Steam users: "Very Positive", about 2,500 reviews (HD), 7,666 recommendations on the free original. Critics: OpenCritic average 44, Metacritic 45 (console ports). | Steam app data; OpenCritic |

### 1.2 The core loop (Defense mode)

1. **The run starts in the fight.** A new game drops you into night 1 with a pistol with unlimited ammunition on the empty map. There is no build phase before the first shot (NamuWiki: every mode starts with the first wave at night).
2. **Night**: infected come from every side. Kill them all to end the night. Kills drop cash (bills worth 250, 500 or 700), ammunition boxes, mines and short power-ups (fast reload, speed, full heal, invincibility, magnet, invisibility). Cash still on the ground when the night ends is collected for you (NamuWiki).
3. **Day**: spend last night's cash in a shop, place things, start the next night. Then repeat until you die.
4. **Death ends the run**, the score goes to a board, and you start again at night 1.

Phase lengths: **no source I could open states how long a night or a day lasts, or whether the day is on a timer.** What the sources do give:
- Endless mode matches "rarely last beyond four minutes" (Cubed3). Its three achievements are for surviving 2:00, 3:30 and 5:00, earned by 13.8%, 7.7% and 5.5% of Steam owners.
- Deathmatch is a five-minute match (Cubed3).
- Defense: night 15 is reached "without much difficulty" and by then the defences have peaked (Cubed3). Achievement guides plan around nights 1 to 18. Two critics put the whole game's hold at about an hour. Steam playtimes on the visible reviews run 0.4 to 5.5 hours.
- So a Defense run is on the order of 15 to 40 minutes and an Endless run is 2 to 5 minutes. That is my inference from the above, not a measured figure.

### 1.3 What you buy and place

Prices from the community wiki (HD, page revision of Jan 2024):

| Kind | Items and base price |
|---|---|
| Barricades | Barricade 200; Propane-tank barricade 400 (explodes when destroyed); Armoured 1,000; Electro 1,500 (hurts attackers) |
| Turrets | Auto turret 4,500 (TheXboxHub's review says 6,000, so the price differs by version or platform); Advanced auto turret 12,000 |
| Traps | Landmine 300 (single use; also drops from boxes) |
| Weapons | Pistol (free, unlimited ammunition), Grenade 300, Chainsaw 375, SMG 600, Shotgun 1,700, Flamethrower 6,000, Assault rifle 7,000, Sniper 8,000, Rocket launcher 10,000, Freeze gun 12,000, Tesla coil 18,000, Blaster 22,000, Laser 26,000. Ammunition is bought per weapon (40 to 200 a pack). |

Rules:
- A turret is an empty mount. You buy the turret, then mount a weapon you own on it, and it **uses the same ammunition pool as the player** (wiki, NamuWiki, TheXboxHub). A turret with your current gun can leave you dry mid-night. This is the game's one real resource tension.
- Barricades and turrets can only be placed within about 9 cells of the street lamp, and once the night starts the player cannot walk through them, so the layout has to leave yourself a way out (NamuWiki).
- **Daily sale**: each day a few random items, or their ammunition, are 25% off (wiki). It is the only run-to-run variation in the shop.
- **Carry-over inside a run**: weapons, ammunition, turrets and standing barricades stay from night to night (implied by every guide: "nights 7 to 10, set up four turrets", "four advanced turrets handle the late waves"). I found no statement on repair, selling or refunds; treat as unknown.
- **Carry-over between runs** (HD): points earn levels and skill points that permanently raise stats such as health, move speed and reload (TheXboxHub, Cubed3). Cubed3 calls most of them filler.
- After about four or five nights the player can afford the expensive items; once four advanced turrets stand, there is nothing left to want (Cubed3).

### 1.4 How it escalates so every run ends

- Each night the infected get more numerous and gain health, damage and speed; special kinds join in (ghouls from about night 3 or 4, faster and tougher, then heavier types) (NamuWiki, wiki, a Steam review).
- The player's power is capped: no upgrades for turrets or barricades, a fixed build radius, a fixed weapon list. The enemy's is not. The crossover is built in.
- Score milestones show the shape of the curve. Share of Steam owners who reached each Defense score: 10,000 points 87%, 30,000 83%, 80,000 73%, 150,000 64%, 250,000 58%, 500,000 46%, 1,000,000 25%. Most players get well into a run; a quarter reach the far end.

### 1.5 Modes

| Mode | Rules | Source |
|---|---|---|
| Defense | Night fight, day shop, repeat. The main mode and the only one with building. | all |
| Endless ("endless night") | No day, no shop, no building. Weapons drop from kills; you carry one at a time. Survive on the clock. Runs last 2 to 5 minutes. | wiki, Cubed3, achievements |
| Deathmatch | Up to four players against each other among the infected, five minutes, SMG as the starting gun, health regenerates. | wiki, Cubed3, NamuWiki |
| Sandbox | Unlimited money to build, then an endless stream. Unlocked at night 14. | wiki only |

### 1.6 Co-op

| Question | Answer | Source |
|---|---|---|
| How many | Up to 4 (the 2014 original: up to 4 online only). HD: 4 local **or** 4 online; mixing local and online is not supported on Xbox. | Steam; Co-Optimus |
| Which modes | Defense and Endless co-op; Deathmatch is versus. | Co-Optimus |
| How you get in | Public rooms that anyone can find and join, or friends-only rooms. The host can ban players. Cubed3: people can join and leave easily. | NamuWiki; update log #2, #12; Cubed3 |
| Money | **The host chooses one of three settings**: one shared pool that everyone can spend; others must ask the host's permission to buy; or only the host buys. A patch later let everyone buy in public games. In local co-op one forum user found a single shared shop and inventory with the "cash sharing" option greyed out (no answer in the thread). | TheXboxHub; Bonus Stage (search summary); update log #2; Steam forum |
| Scaling | More players earn more money and face a harder horde. | Bonus Stage (search summary; page blocked my fetch) |
| When a player dies | The night goes on while anyone lives. Dead players come back: NamuWiki says at the street lamp when the survivors win the night; two Xbox achievement guides (search summaries only) say after a couple of seconds as long as someone is alive. The versions may differ. Either way **nobody is out for longer than the current night**, and there is no revive action to perform. The run ends when everyone is down. | NamuWiki; xboxachievements.com via search |
| Problems | Critics on console found few players online and some online bugs (ZTGD). The update log shows fixes for lobbies not found, friends-only joins failing, and players not respawning after a restart. In public games strangers spend the shared money badly (TheXboxHub). | OpenCritic summary; update log; TheXboxHub |

### 1.7 Leaderboards

Steam has ten boards for the HD game: **Best Score, Solo Best Score, Duo Best Score, Trio Best Score, Quartet Best Score**, and the same five for Endless. So co-op scores are split from solo and by team size.

The score is points (the achievements use the same number). The top of the overall board reads 2,147,383,647 twice, which is within a rounding error of the largest 32-bit integer, followed by 1.6, 1.4 and 1.1 billion. An honest good run is around a million. **The board is client-reported and visibly ruined by forged scores.** That is the failure the replay design in `RANKED.md` exists to prevent.

### 1.8 What reviews praise and criticise

Praise:
- Quick, cheap, pick-up-and-play; "fun in short bursts" (Cubed3); recommended as an inexpensive quick game (Impulsegamer); a simple loop that holds attention (GameSpew).
- Controls are learned in seconds. Getting friends into a game is easy.
- Defense mode adds some thinking to the shooting (Pure Nintendo).
- Steam users, who paid $0 to $4, rate it Very Positive.

Criticism:
- Shallow and repetitive: one map, no upgrades for defences, the strategy stops changing after the early nights, nothing to spend on late (Cubed3, TheXboxHub, several Steam reviews).
- Prices do not track usefulness (a 600 SMG beats a 26,000 laser).
- Shared money in public rooms; online population and bugs.
- Critics' scores are low (1/5 to 6/10).

Reading the two together: **the pacing is liked and the depth is not.** HORDE.EXE has the opposite profile today: depth, and a run that takes 100 to 160 minutes to wave 30 with a 60 s wait before wave 1 and 45 s breaks (`GAME_DESIGN.md:40, 60, 266`).

### 1.9 What "nails the quick loop" most plausibly means

1. **Seconds to the first shot.** Start a game and you are shooting. No setup screen, no build phase, no intro before night 1.
2. **A two-beat cycle with no dead time.** Fight, spend, fight. The shop only ever asks you to spend what the last fight gave you, so each stop is short and has an obvious best move.
3. **The run ends on its own and soon.** Minutes for Endless, a sitting for Defense. Losing costs little, so "one more" is cheap.
4. **Restart is the same few seconds as the start.**
5. **Co-op is the same loop with friends in it.** Join a room, play, nobody sits out, a board per team size.
6. **One number.** Score, and where it puts you.

### 1.10 Lessons for HORDE.EXE, each one checkable

The targets are my proposals. The "today" column is from the repo docs; where it says "measure", no figure exists.

| # | Lesson | Today | Proposed target and how to check |
|---|---|---|---|
| 1 | Time from pressing PLAY to the first shot fired | First wave at 60 s; an opening film plays by `PlayerPrefs` (`Intro.cs`) | 10 s or less in the quick format: troops start in contact or the first pack is already walking in. Check with the probe: timestamp of the PLAY click and of the first `Unit` shot. |
| 2 | Time from opening the link to the first shot | About 68 to 71 MB to download first (`research-backend.md`) | Measure p50 on desktop cable and on a phone on 4G, cold and warm cache. YAZD cannot teach this one; a browser game pays it on every first visit, and co-op invites land on exactly that path. |
| 3 | Break length | 45 s fixed (60 s before wave 1); `CallNextWave` exists | Quick format: 20 to 30 s, and the break ends at once when every player has pressed READY. Check: median real break length in play logs should sit well under the cap. |
| 4 | Each stop has one clear decision | Break holds draft, building, grade rush, ammunition, repairs, garrison moves | In the quick format show the draft first and alone; everything else stays reachable but does not block. Check: median time from wave end to draft pick under 8 s. |
| 5 | Run length | 100 to 160 min to wave 30 (`GAME_DESIGN.md:60`); `GAME_DESIGN.md:728` already says a shorter ranked format may be needed | A "Blitz" format of 15 to 25 minutes median (steeper curve, fewer waves), used for co-op first. Check with the bench: skilled policy dies inside 30 minutes on 30 of 32 seeds. |
| 6 | Instant restart | "Again" reloads the scene (`Game.Again`) | End screen to playing again in 5 s or less with one press, no title screen, no page reload. In co-op: REMATCH keeps the room and the players and deals a new seed. Check: stopwatch from the end screen press to the first simulated tick. |
| 7 | Cash collects itself at wave end | n/a (supply is paid on kill) | Already true. Keep it true for crates in co-op: nothing a player has to race a team-mate for. |
| 8 | Nobody sits out | No player avatar; the run ends when the Command Post falls | Keep it. Do not add per-player elimination. A player whose troops are all dead still commands from the shared pool (see 2.7). |
| 9 | Co-op money | n/a | Start with one shared pool in invite-only rooms. YAZD's own complaint is strangers spending shared money, and its fix was three host settings. With no public rooms the problem does not arise. Show a line for every purchase ("B built a nest, 300"). |
| 10 | Co-op scaling | n/a | YAZD gives more money and a harder horde per extra player. Decide with the bench whether two commanders on one army need a bigger horde, and put the multiplier in the room's start record so it is part of the replay. |
| 11 | Boards by team size | Board is solo, top 100 per season | Separate boards for solo, duo, trio and quartet, per format. YAZD does exactly this. Never mix. |
| 12 | The board must be verified | Planned (`RANKED.md`) | YAZD's top two scores equal the 32-bit maximum. Keep "no score is accepted, only replayed". |
| 13 | A small change in the shop each stop | Draft cards already vary | YAZD's 25%-off daily sale is the cheap version of this. HORDE's draft already does more; no action. |
| 14 | Do not copy the shallowness | n/a | YAZD's ceiling (four turrets and done by night 15) is what critics punished. The quick format should compress HORDE's decisions, not remove them. |

---

## Part 2. Online co-op for a deterministic Unity WebGL game

### 2.0 Where the project stands

- The sim is not deterministic yet. `DETERMINISM.md` estimates 3 to 4 engineer-weeks: fixed 30 Hz tick, every sim roll on seeded streams, the camera and the animated muzzle bone out of the sim, one command layer for about 35 entry points.
- **Co-op by lockstep needs exactly that work and nothing else from the sim.** The same command record that the ranked server replays is what a co-op room passes between players. Ranked needs "same build, same seed, same commands gives the same state" on a server; co-op needs it on two to four browsers at once.
- Co-op is stricter than ranked in one way: every client has **its own camera, screen size, quality tier, frame rate, PlayerPrefs perks and warm-up history**. Every leak listed in `DETERMINISM.md` sections 3.2, 3.3 and 3.6 becomes an instant desync between players. In particular: the "stuck body moves only when off camera" rule, the AC-130 aiming through a screen position, perks read from `PlayerPrefs`, the first-run web warm-up, and the opening film. Perks must be either off in co-op or sent in the room's start record.
- Co-op is also the first live test of "the same wasm gives the same floats in Chrome, Firefox and Safari, on x86 and ARM", which `DETERMINISM.md` 3.5 expects but has not tested.

### 2.1 Deterministic lockstep in a browser

The model (Gaffer on Games; Age of Empires' "1500 Archers"): every machine runs the whole simulation; only player inputs cross the network; bandwidth does not depend on how many bodies are simulated. The 2,600 infected cost nothing on the wire.

**Use a server-ordered command stream, not peer-to-peer lockstep.** In classic lockstep each peer waits for every other peer's input for each turn, so the slowest machine or worst connection stalls everyone (Age of Empires says so in as many words). With a small relay that owns the clock:

- The relay counts turns. Clients send a command when the player gives one, never on a schedule.
- The relay stamps each command with the player's id and an execution tick, appends it to the room's log, and every turn broadcasts one packet: turn number plus the commands for it (usually none).
- A client simulates a tick only when it holds the packet that covers it. Nobody waits for another player, only for the relay.
- A slow or stalled client falls behind alone and catches up by running several ticks per frame.
- The relay's log **is** the replay log. A co-op run can go straight to the same verifier as a ranked run, and the log comes from the server and not from a player's browser, which is a stronger position than solo ranked.

Concrete numbers to start from:

| Setting | Value | Why |
|---|---|---|
| Sim tick | 30 Hz, 33.3 ms (already agreed) | |
| Turn length | 3 ticks, 100 ms | Age of Empires used about 200 ms turns on 1997 modems. 100 ms gives 10 packets a second per client, a few hundred bytes a second. |
| Input delay | Execute at the start of the turn 2 turns after the relay receives the command: 200 to 300 ms plus one network leg | Age of Empires scheduled commands 2 turns ahead; its players did not notice up to about 250 ms and found 250 to 500 ms playable, provided the delay is steady. Give instant local feedback (order marker, unit voice) at the click, as it did. |
| Solo play | Delay 0 or 1 tick, same code path | So solo, ranked and co-op run one command layer |
| Client buffer | Hold 1 to 2 turns before playing; stall with a "waiting" mark when empty | WebSocket is TCP: one lost segment delays everything behind it by a round trip or two (Gaffer). A 100 to 200 ms buffer absorbs that. |
| Catch-up | At most 4 to 8 sim ticks per rendered frame | Avoids the spiral of death (Gaffer uses 4). |
| Command rate | Expect about 1 per 1.5 to 2 s per player, bursts of 3 to 4 a second | Measured in Age of Empires. Drop exact repeats of the same order at the same spot. |

Handling a slow or disconnected peer:
- **Hidden tab.** Browsers stop `requestAnimationFrame` in a background tab (recalled; standard behaviour), so a Unity WebGL client stops simulating while its socket stays open. With a server-ordered stream the others carry on. On return the client fast-forwards. How long that takes depends on how much faster than real time the sim can run in a browser, which is not measured yet (`RANKED.md` build order step 2).
- **Slow device.** Each client reports "ticks behind" with its hash message. If one client stays more than about 2 s behind, the relay can lengthen the turn (slow the room) down to a floor such as 0.8x; beyond that the player is told their device cannot keep up and is dropped. Age of Empires simply ran everyone at the slowest machine's pace; with phones in the room a floor is safer.
- **Short drop (under about 15 s).** The client reconnects with its last turn number; the relay resends the turns since. Keep the turn packets for the whole run; they are tiny.
- **Long drop.** Version 1: the player is out and their orders stop; under shared control (2.7) nothing else has to change. Version 2: rejoin by loading the seed and fast-forwarding through the log, at the next break. A snapshot rejoin needs full-state serialisation that does not exist (the break checkpoint does not save unit positions, `GAME_DESIGN.md:552`).
- **Everyone but one gone.** The run continues as that player's game and is filed under the team size it started with.

Desync detection:
- Every 30 ticks (1 s) each client hashes the canonical sim state (RNG stream states, supply, every body's and unit's raw position bits, health, timers; FNV-1a or xxHash, 64-bit) and sends `{tick, hash}`. The relay compares. Use the same hash the ranked "state check" uses so there is one definition.
- Age of Empires checksummed world, objects, pathfinding and targeting and stopped the game on any mismatch. Factorio disconnects the desynced client, has it download the server's state, and writes a desync report for the developers.
- Version 1: on mismatch stop the run, say "out of sync", and upload both clients' state dumps and the log. Every desync is a determinism bug to fix, and the dumps are how. Later: resync from the majority.
- Keep per-system sub-hashes behind a debug switch (Age of Empires 3 tagged sync checks by system) so a report says "horde positions differ at tick 4,512" and not only "differs".

Late join: **none in version 1.** Rooms fill in the lobby and lock at start. Factorio-style join in progress needs snapshot transfer and catch-up; Gaffer's article and the Age of Empires paper do not offer one either.

Pause and speed:
- Pause is a command, so it lands on the same tick for everyone; the relay then stops issuing turns. Give each player a small budget (for example 3 pauses, 60 s each) and let anyone unpause. Ranked co-op would count it against the room's allowance, as `RANKED.md` does for solo.
- Game speed: lock to 1x in co-op, or let the host set it before the start. Speed changes are commands too if allowed.
- The draft and tech screens set `timeScale` to 0 today (`Game.cs:526`). In co-op the sim cannot stop for one player's menu: the draft has to live inside the break timer (2.7).

Cheating in co-op is mostly self-defeating under lockstep: a client that edits its memory desyncs and the run stops. The relay must still stamp player ids itself, validate message size and rate, check the `Origin` header, and the sim must reject illegal commands identically on every client (an order to spend supply that is not there is a no-op everywhere).

### 2.2 Transport from a Unity WebGL build

| Option | How | Verdict |
|---|---|---|
| **WebSocket through a jslib bridge to a relay** | A browser `WebSocket` opened from a `.jslib` function, `binaryType = 'arraybuffer'`, incoming frames queued in JS and polled from C# once per frame (cheaper than `SendMessage` strings). The project already has `Assets/Plugins/WebGL/Horde.jslib` with 7 functions; this adds about 5 (open, send, poll, state, close). The open-source NativeWebSocket package does the same if a dependency is preferred. Unity Transport 2.x can also use WebSockets on WebGL as a client, but it is built for Netcode and brings more than a command relay needs. | **Recommended.** Works on every network that allows HTTPS, on phones, behind corporate proxies. TCP head-of-line blocking does not matter at a 200 to 300 ms command delay. |
| WebRTC data channels, peer to peer | Browser `RTCPeerConnection` through your own jslib (Unity's `com.unity.webrtc` package does not support WebGL), a signalling endpoint to swap offers and candidates, public STUN (for example `stun.cloudflare.com:3478`, `stun.l.google.com:19302`). | **Not recommended.** See below. |
| WebTransport | Datagrams over HTTP/3. | Not researched in depth; browser and host support not verified. Not needed. |

WebRTC without TURN: published figures are old and vendor-sourced but agree that **roughly 15 to 22% of connections need a TURN relay** (callstats.io data from 2015 and 2016: about 22%; vendors commonly cite 20%; an often-quoted 85% succeed with STUN alone). Symmetric NAT and mobile carrier NAT are the causes, so a phone audience is worse than average. For a room, every pair must connect: with 4 players in a full mesh that is 6 pairs, in a star through the host 3. At 20% per pair and treating pairs as independent (they are not, but it shows the scale), a 4-player star connects cleanly about half the time and a mesh about a quarter. So TURN is not optional, and with TURN you are running a relay anyway (Cloudflare's TURN is $0.05 per GB when used without their SFU). Peer to peer also brings host migration and no trusted log. A relay you control costs a few dollars a month and gives the ordered log for free.

### 2.3 Can Vercel hold WebSockets? Yes, since June 2026, but not for this

The old rule is out of date. **Vercel Functions gained WebSocket support in public beta on 22 June 2026**; the docs page (updated 10 Aug 2026) says it is available on all plans and requires Fluid compute (default for projects created since 23 Apr 2025). I could not confirm whether it has since left beta.

Why it still does not fit a lockstep room:
- A connection lives only as long as the function's maximum duration: **300 s on Hobby**, 800 s on Pro, 1,800 s on Pro as an extended beta. On Hobby every player would be cut off every 5 minutes.
- Each connection is pinned to one function instance, and **two players of the same room are not guaranteed to reach the same instance.** Vercel's own docs say to put rooms and pub/sub in an external store such as Redis. That is a second service and a second hop for every turn.
- Billing is active CPU plus provisioned memory time while connections are open.

It is fine for the lobby (create room, look up a code) and for the ranked API. The turn relay should be one long-lived process or one Durable Object per room.

Note from `research-backend.md`: the deploy root is `Builds/Web` and the build script copies only the top-level files of `Tools/web/page`, so even an `api/` folder needs a build-script change.

### 2.4 Hosting options and prices today

Load per room, for the estimates: 10 turn packets a second to each client, 20 to 60 bytes each, so about 2 to 4 KB/s out for a 4-player room, roughly 10 to 15 MB per room-hour including overhead. Inbound: commands, one hash a second per client, pings, so about 1.5 messages a second per player.

| Option | Free tier | Paid | Fit |
|---|---|---|---|
| **Tiny Node relay (`ws`) on Fly.io** | Pricing page: personal organisations get $5 of usage a month once a card is added (confirm at sign-up). | `shared-cpu-1x` 256 MB: **$2.19 a month** always on (Ashburn or Secaucus); 512 MB $3.69; 1 GB $6.70. Egress $0.02/GB in North America and Europe. Shared IPv4 free. | **Best fit.** One process holds hundreds of rooms in memory. 1,000 room-hours is about 15 GB out, $0.30. Card required. Single region: players far from it see more delay, which the 200 to 300 ms budget absorbs. |
| Same relay on Render | Free web service: 512 MB, **spins down after 15 minutes without traffic, about one minute to wake**, 750 instance-hours a month. WebSocket messages keep it awake and a new connection wakes it. 5 GB bandwidth on the Hobby workspace. | $7 a month (0.5 CPU, 512 MB) always on; bandwidth overage $0.15/GB. | Works. The free tier's one-minute wake can be hidden by pinging the relay as soon as the title page loads. $7 is the simple always-on price. |
| **Cloudflare Worker + one Durable Object per room** (PartyServer library optional) | Workers Free includes SQLite-backed Durable Objects: 100,000 requests a day and 13,000 GB-s of duration a day. When a limit is hit, further operations fail until 00:00 UTC. No card needed. | Workers Paid $5 a month: 1M requests and 400,000 GB-s included, then $0.15 per million requests and $12.50 per million GB-s. Incoming WebSocket messages bill at 20 to 1; outgoing are free. | Works, and runs near the players. A room with a 10 Hz turn timer never hibernates (timers prevent it), so it bills 128 MB for the whole run: 461 GB-s per room-hour. Free: about **28 room-hours a day**. Paid: about 870 room-hours included, then about $0.006 per room-hour. Cheaper than Fly at zero traffic, dearer at volume, and the code is Cloudflare-specific. |
| PartyKit | **The hosted PartyKit platform shut down on 23 Oct 2026** (deploys stopped 16 Oct), per its own docs. What remains is PartyServer: a library you deploy to your own Cloudflare account. | Cloudflare prices above | Not a separate option any more. |
| Pusher Channels | Sandbox: 200,000 messages a day, 100 concurrent connections. A publish to 50 subscribers counts 51. | $49 a month (1M a day, 500 connections), $99, $299 | Poor fit. Pub/sub has no clock and no ordering authority, so a client would have to be the clock: 10 packets a second times (1 + 3 deliveries) is 144,000 messages a room-hour. The sandbox covers about 80 minutes of one room a day. |
| Supabase Realtime | Free: 200 peak connections, 2 million messages. | Pro: 500 connections and 5 million messages included, then $2.50 per million messages and $10 per 1,000 peak connections | Poor fit for the same reason: about 14 room-hours on the free quota, about $0.36 a room-hour after. Fine for a lobby list or presence. |
| Ably | Now billed by monthly active users: free up to 500 MAU, no card. | Pro $29 a month for 1,000 MAU (annual; $35 monthly), $0.05 per extra MAU | Same architectural mismatch; message limits per plan are on a separate limits page I did not read. |
| Vercel Functions WebSockets | Hobby | Pro $20 | See 2.3. Lobby only. |

### 2.5 Rooms: codes and links, not matchmaking

- **Create room** returns a 4 or 5 letter code from an alphabet without look-alikes (no 0/O, 1/I/L). The invite link is the site URL with `?room=ABCD`; a room code is not personal data. On phones offer the system share sheet.
- A friend who opens the link downloads the game (the 70 MB wait is the real cost of an invite; show the room and who is in it during loading) and lands in the lobby.
- Lobby: names, a READY mark each, the format, the seed (hidden), host starts when all are ready. The room locks at start.
- The relay issues the seed and the start record (build id, format, player list, scaling, perks off). All clients must be on the same build; the relay refuses a mismatch and tells the player to reload.
- **No matchmaking in version 1.** It needs a population to be worth anything; YAZD's console reviews complain about empty online lobbies and it had lobby bugs for a year. A public room list can come later; with it come the shared-money problems YAZD had.
- Text chat is a moderation burden. Pings and a few canned calls cover co-op needs.

### 2.6 How many players

- The wire does not care: commands only.
- Every client simulates the full 2,600-body web cap at 30 Hz regardless of player count, so the limit is the weakest device in the room, and each added player raises the odds that one is a slow phone or a hidden tab.
- Design: 2 is where this genre's co-op mostly sits (StarCraft II co-op, Conan Unconquered, Age of Darkness: Final Stand, Orcs Must Die! 2). 4 is the party-game number (YAZD, Dungeon Defenders).
- **Recommendation: build the protocol for 4, ship and tune for 2 first, open 3 and 4 once desync reports are quiet.** Test matrix at 2 players is already desktop-desktop, desktop-phone, phone-phone across three browser engines.

### 2.7 What shared control looks like

| Game | Players | Who owns what | Notes |
|---|---|---|---|
| They Are Billions | 1 | n/a | No multiplayer. Its imitators made co-op their selling point. |
| Conan Unconquered | 2 | One shared stronghold; both build freely; research and walls shared; each has a hero. A pre-release preview reported separate money pools and own units. | PC Gamer called co-op the thing that set it apart. |
| Age of Darkness: Final Stand | 2 | Each player has their own hero, buildings, units and keep; resources are traded through a building. Co-op is survival only and is shortened (3 death nights, not 5). | Shipped with desync and crash problems that needed a dedicated patch. A warning about lockstep in a float-heavy RTS. |
| StarCraft II co-op missions | 2 | Each player picks a commander with their own army, economy and abilities; shared objectives; pings. (Recalled: when a partner leaves, their units and income pass to the one who stays.) | The reference for "two armies, one mission". Needs asymmetric content. |
| StarCraft II Archon mode; Age of Empires II shared-colour teams | 2 or more on one side | **One base, one army, one bank, everyone can order everything.** Players split the work themselves, typically one on economy and one on the army. | No ownership model and no new balance: it is the solo game with more hands. |
| Dungeon Defenders | 4 | Each hero places their own defences. Build mana is handed out evenly at the start of each build phase (Awakened); the build phase ends when everyone readies up and the host can force it. | The model for "ready up to end the break". |
| Orcs Must Die! 2 | 2 | Coin from trap and weapon kills is split evenly between the two; picked-up coin is not. Separate single-player and co-op leaderboards. | The model for a split economy. |
| Yet Another Zombie Defense HD | 4 | Host chooses: shared pool, ask permission, or host buys. Dead players return by the end of the night. Boards per team size. | See Part 1. |

For HORDE.EXE:

**Base and supply: one Command Post, one army, one supply pool, everyone may order everything (Archon style), in invite-only rooms.**
- It is the cheapest correct thing: the command record gains a player id and nothing else in the sim changes. No per-player economy, no ownership rules for garrisons and outposts, no split of the draft's effects.
- It needs no rebalance to work, only a decision on scaling, because it is the same game.
- It suits the game's shape: one player holds the line, the other runs outposts, scavenging and air support.
- The known cost is a partner spending the pool. With rooms by invite only, that is a conversation between friends. Soften it with a purchase feed and a ring in the owner's colour on units a player trained or last ordered.
- A split economy (each player their own supply and squads, kill income divided evenly as in Orcs Must Die! 2) is a later option if public rooms arrive. It needs ownership through the whole sim and a horde scaled per player.

**Selection and orders.** Show each partner's current selection as a thin ring in their colour and their move orders as their colour's marker. Two players ordering the same squad is resolved by tick order, last one wins; that is deterministic by construction.

**Pings.** One gesture: alt-click on desktop, long-press on touch, with a small wheel (attack here, defend here, help, on my way). Pings travel through the relay as non-sim messages: not hashed, not needed for replay.

**Draft cards.** The draft must not pause the room. Options: a vote with a timer; each player drafts their own card (doubles the power, needs rebalance); or alternate. **Recommendation: players take turns by wave.** The picker's cards open at the start of the break, partners see the offer and can ping a card, the pick is a command, and if the break ends first the top card is taken. Rerolls belong to the picker. No vote interface, no tie rules, and it reads the same on a phone.

**Breaks.** Timer as in solo, ending early when everyone has pressed READY (Dungeon Defenders). The existing call-next-wave button becomes the READY toggle.

**Losing a player.** Nothing to hand over under shared control. The room carries on; the run is filed under its starting team size.

### 2.8 Co-op leaderboards

- Keep them apart from solo and split by team size. YAZD has Solo, Duo, Trio and Quartet boards per mode; Orcs Must Die! 2 has separate single-player and co-op boards. More hands on one army is an advantage, so mixed boards would be unfair in one direction.
- Board key: season, format, team size. An entry is a team (the players' addresses, order-independent), a score, a wave, a date, the replay.
- Verification is the same replay, with the relay's log as input. The players never supply the log, so the "forged log" and "replayed log" cheats in `RANKED.md` section 3 do not exist for co-op runs.
- Prizes: a co-op prize raises questions solo does not (who is paid, two accounts of one person as a team, a strong player carrying a paid account). Suggest co-op boards are for standing only until the solo season has run once. The owner's call.

---

## Part 3. Recommended architecture and cost

```
Browser A ─┐                                   ┌─ room log ──> ranked verifier (same replay, later)
Browser B ─┼── wss ──> relay (Node + ws) ──────┤
Browser C ─┘      one process, rooms in memory └─ desync dumps (object storage or disk)
     │
     └── https ──> Vercel (static game, as today; later the ranked API)
```

1. **Game** (the same work ranked needs, plus a little):
   - Finish determinism and the command layer (`RANKED.md` section 7).
   - Add `playerId` to the command record. Solo is player 0.
   - A turn buffer in front of the sim: solo feeds it locally with zero delay; co-op feeds it from the relay.
   - State hash every 30 ticks, shared with ranked.
   - A WebSocket bridge in `Horde.jslib` with a binary message format.
   - Co-op rules: perks off or in the start record, no opening film, no `timeScale` pauses, draft inside the break, speed locked.
   - Interface: lobby, room code and link, partner selection rings, pings, purchase feed, READY, "waiting" and "out of sync" states, rematch.
2. **Relay**: one Node process using `ws` (MIT). Rooms in memory. Per room: players, start record, turn counter on a 100 ms timer, the command log, last hash per client. Endpoints: create room, join by code (WebSocket upgrade). About 300 lines. Runs on the owner's PC for local tests, which matches how `RANKED.md` wants everything proven locally first.
3. **Hosting**: the relay on Fly.io, `shared-cpu-1x` 256 MB, one region. The game stays on Vercel untouched. The page needs the relay's `wss://` host allowed if a content-security policy is ever added.
4. **Format**: a Blitz run of 15 to 25 minutes for co-op. Two players holding a tab open and focused for 100 to 160 minutes is not a co-op mode.
5. **Order of work**: determinism and command layer, then two browser tabs on one machine against a local relay (finds desyncs with zero network), then two machines, then a phone, then hosting. Add a bench mode that runs two headless sims from one log and compares hashes every tick; it finds the first diverging tick without a human.

Monthly cost at small scale (up to a few dozen rooms at once, about 1,000 room-hours a month):

| Item | Cost |
|---|---|
| Relay on Fly.io 256 MB, always on | $2.19, plus about $0.30 egress. Inside the $5 monthly allowance if that still applies to the account, so $0 to $3. |
| Alternative: Render | $0 with a one-minute cold wake, or $7 always on |
| Alternative: Cloudflare Durable Objects | $0 up to about 28 room-hours a day; $5 a month plus about $0.006 per room-hour beyond the included 870 |
| Vercel | Unchanged. Co-op adds no load there; the build download is the existing bandwidth concern (about 1,400 first visits per 100 GB). |
| Co-op boards and replay storage | Shares the ranked database (Neon free tier in the ranked plan) |
| **Total for co-op alone** | **About $0 to $7 a month** |

What would need a new account or payment (none of it was done):

| Thing | Needs |
|---|---|
| Fly.io | New account and a card on file |
| Render | An account. A Render connector is attached to this Claude environment, which suggests one may exist; I did not query it. Free tier or $7 a month. |
| Cloudflare | An account; Workers Free needs no card; $5 a month if the free daily limits are outgrown |
| npm packages | `ws` for the relay (free, MIT). `wrangler` and `partyserver` only on the Cloudflare route. NativeWebSocket only if a hand-written jslib bridge is not wanted. |
| Nothing new | Vercel (existing), a domain (the host's free subdomain works), STUN or TURN (not used) |

Risks, in order:
1. **Determinism is not done, and co-op is less forgiving than ranked.** Age of Darkness shipped co-op with desyncs and had to patch. Budget for a desync-hunting phase with per-system hashes.
2. **Catch-up speed is unknown.** If the browser sim cannot run several times faster than real time at 2,600 bodies, a hidden tab or a slow phone cannot recover and has to be dropped. Measure before promising phone co-op.
3. **Cross-engine float identity is untested** (`DETERMINISM.md` 3.5). A Safari-only mismatch would mean rooms restricted by browser engine.
4. **Run length.** Without a short format, co-op will be tried once.
5. **The 70 MB first load** sits between an invite and the lobby.

---

## Part 4. What I could not verify

- The length of YAZD's night and day phases, whether the day is timed, and whether items can be sold or repaired. No review, wiki page or guide I could open states them. Playing the free 2014 version for ten minutes would settle all three.
- YAZD's exact respawn rule in co-op: two sources disagree (back at the end of the night, or after a few seconds). The xboxachievements.com guide sits behind a bot check and Bonus Stage returned 403; I did not try to get around either, and used only what search summaries showed.
- YAZD's score formula.
- Steam user reviews in bulk: the review API redirected to the store front page. Ten reviews were read through the community page.
- Whether Vercel's WebSocket support is still in beta today. The 22 Jun 2026 changelog says public beta; the docs page no longer carries a beta label.
- Fly.io's "$5 of usage a month" free allowance: read from the pricing page through a summarising tool; confirm at sign-up.
- Ably's message, connection and channel limits per plan under its new MAU pricing.
- The WebRTC "needs TURN" share: figures are from 2015 to 2016 data and vendor statements; no current independent measurement found.
- StarCraft II co-op's handover when a partner leaves, Age of Empires II shared-colour teams, and background-tab throttling of `requestAnimationFrame`: stated from memory.
- WebTransport support and hosting: not researched.
- Nothing was run. The room-hour arithmetic for Durable Objects and the bandwidth estimates are calculations from published rates, not measurements.

---

## Sources

Yet Another Zombie Defense
- Steam app data, HD (674750): https://store.steampowered.com/api/appdetails?appids=674750&l=english ; store page https://store.steampowered.com/app/674750
- Steam app data, original (270550): https://store.steampowered.com/api/appdetails?appids=270550&l=english
- Steam leaderboards, HD: https://steamcommunity.com/stats/674750/leaderboards/
- Steam achievements with global percentages, HD: https://steamcommunity.com/stats/674750/achievements
- Steam update log thread: https://steamcommunity.com/app/674750/discussions/0/1473095331497707126/
- Steam forum, cash sharing in local co-op: https://steamcommunity.com/app/674750/discussions/0/571553580273830602/
- Steam guide, 100% achievements (original game): https://steamcommunity.com/sharedfiles/filedetails/?id=455298964
- Community wiki: https://yetanotherzombie.wiki.gg/wiki/Yet_Another_Zombie_Defense , modes https://yetanotherzombie.wiki.gg/wiki/Game_modes_(Defense) , items https://yetanotherzombie.wiki.gg/wiki/Items_(Defense) , enemies https://yetanotherzombie.wiki.gg/wiki/Enemies_(Defense)
- NamuWiki (English): https://en.namu.wiki/w/Yet%20Another%20Zombie%20Defense%20HD
- TheXboxHub review: https://www.thexboxhub.com/yet-another-zombie-defense-hd-review/
- Cubed3 review (4/10): https://www.cubed3.com/games/reviews/xbox-one/yet-another-zombie-defense-hd
- OpenCritic: https://opencritic.com/game/6243/yet-another-zombie-defense-hd
- Co-Optimus co-op facts: https://www.co-optimus.com/game/5217/xbox-one/yet-another-zombie-defense-hd.html
- Nintendo Life listing: https://www.nintendolife.com/eshop/yet_another_zombie_defense_hd
- Bonus Stage review (blocked; search summary only): https://www.bonusstage.co.uk/archives/137316
- Xbox achievement guide (blocked; search summary only): https://www.xboxachievements.com/game/yet-another-zombie-defense-hd/guide/

Lockstep
- "1500 Archers on a 28.8: Network Programming in Age of Empires and Beyond": https://www.gamedeveloper.com/programming/1500-archers-on-a-28-8-network-programming-in-age-of-empires-and-beyond
- Gaffer on Games, Deterministic Lockstep: https://gafferongames.com/post/deterministic_lockstep/
- Factorio wiki, Desynchronization: https://wiki.factorio.com/Desynchronization
- Thesis, Deterministic Lockstep in Networked Games (found, not read): https://hdms.bsz-bw.de/files/7106/Deterministic_Lockstep_in_Networked_Games.pdf

Transport
- Unity Transport WebSockets on WebGL: https://docs.unity3d.com/Packages/com.unity.transport@2.5/manual/websockets.html
- Unity WebRTC package requirements (WebGL unsupported): https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/requirements.html ; forum https://discussions.unity.com/t/webgl-platform-support/849917
- Unity WebGL to WebSocket through jslib, write-up: https://dev.to/magithar/how-unity-webgl-talks-to-a-websocket-server-the-hard-way-21fi
- WebRTC TURN share: https://medium.com/@fippo/what-kind-of-turn-server-is-being-used-d67dbfc2ff5d , https://webrtchacks.com/usage-stats/ , https://www.metered.ca/blog/what-is-a-turn-server/ , https://webrtchacks.com/symmetric-nat/
- Cloudflare TURN: https://developers.cloudflare.com/realtime/turn/

Hosting
- Vercel WebSockets docs: https://vercel.com/docs/functions/websockets ; changelog 22 Jun 2026: https://vercel.com/changelog/websocket-support-is-now-in-public-beta ; limits: https://vercel.com/docs/functions/limitations
- Ably's write-up of Vercel's WebSocket limits (a vendor's view): https://ably.com/vercel/websockets-on-vercel
- Cloudflare Durable Objects pricing: https://developers.cloudflare.com/durable-objects/platform/pricing/ ; WebSockets and hibernation: https://developers.cloudflare.com/durable-objects/best-practices/websockets/
- PartyKit docs (shutdown notice): https://docs.partykit.io/
- Fly.io pricing: https://docs.fly.io/about/pricing
- Render pricing: https://render.com/pricing ; free tier: https://render.com/docs/free
- Pusher Channels pricing: https://pusher.com/channels/pricing/
- Supabase Realtime pricing: https://supabase.com/docs/guides/realtime/pricing
- Ably pricing: https://ably.com/pricing , https://ably.com/docs/platform/pricing

Co-op design references
- Conan Unconquered: https://store.steampowered.com/app/989690 ; PC Gamer https://www.pcgamer.com/uk/fun-co-op-sets-conan-unconquered-apart-from-other-survival-rts-games
- Age of Darkness: Final Stand co-op: https://steamcommunity.com/app/1426450/discussions/0/600767061860293940 ; https://www.gamedeveloper.com/press-release/age-of-darkness-final-stand-emerges-from-early-access-with-full-release-multiplayer
- StarCraft II Archon mode: https://news.blizzard.com/en-us/article/19940901/teaming-up-exploring-archon-mode ; co-op missions https://news.blizzard.com/en-us/starcraft2/19930660
- Dungeon Defenders: https://en.wikipedia.org/wiki/Dungeon_Defenders ; Awakened store page https://store.steampowered.com/app/1101190/
- Orcs Must Die! 2: https://en.wikipedia.org/wiki/Orcs_Must_Die!_2 ; https://store.steampowered.com/app/201790/Orcs_Must_Die_2/
