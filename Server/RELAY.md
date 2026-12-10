# HORDE.EXE - the co-op relay

Design: `Docs/COOP.md` section 3. Every browser runs the same simulation at 30 ticks a second and sends its orders to the relay. The relay owns the clock, puts the orders in one sequence and says which tick they run at. It never simulates. It knows nothing about ranked: no addresses, no tickets, no board. It has no secrets and reads none.

Files: `relay.mjs` (rooms, clock, hashes), `ws.mjs` (a minimal RFC 6455 server: handshake, masked client text frames, fragments, ping/pong, close; no extensions, no binary), `test/relay.test.mjs`. Node 22, no packages.

## Run

```
node Server/relay.mjs                      # alone: ws://127.0.0.1:8790/relay, GET /health
node --test Server/test/relay.test.mjs     # the tests
```

Inside the main server it is mounted by `attach(httpServer, opts)` on the path `/relay`; `server.mjs` does that when this file is present. `attach` returns `{ close(), stats() }`. `start(port, opts)` returns a promise of `{ server, relay, port, host, close() }`.

| Environment | Meaning | Default |
|---|---|---|
| `HORDE_ORIGINS` | Comma list of page origins allowed to connect | any localhost (`http(s)://localhost`, `127.0.0.1`, `[::1]`, `*.localhost`, any port) |
| `HORDE_TRUST_PROXY` | `1`: one proxy in front, take the client address from `X-Forwarded-For`. A larger number: that many proxies, counted from the right of the header | off: the socket's address |
| `HORDE_RELAY_PORT` or `PORT` | Port when run alone | 8790 |
| `HORDE_RELAY_HOST` | Address to listen on when run alone | 127.0.0.1 |

**Behind a proxy `HORDE_TRUST_PROXY` must be set and checked.** Without it every player has the proxy's address and all of them together share one address's limits (8 connections, 10 rooms a minute). The relay takes the address from the right of the header, because the left end is whatever the client wrote. Look at what the chosen host really sends before going online.

A request with no `Origin` header is let through: browsers always send one, and a program can send any value it likes, so refusing those would stop nobody.

## Messages

JSON text frames, one message a frame, at most 16 KB.

### Client to relay

| Message | When | Answer |
|---|---|---|
| `{ t:'host', name, build, open }` | not in a room | `room` |
| `{ t:'join', code, name, build }` | not in a room | `room`, and `players` to everyone in it. Or `error` with `no-room`, `started`, `full`, `build` (checked in that order) |
| `{ t:'rejoin', code, id, key, from? }` | after a dropped connection in a match | `resume`, then every stored turn from `from` (default 0), then live turns. `players` to everyone. Or `error` `no-room` |
| `{ t:'list' }` | any time | `{ t:'rooms', rooms:[{ code, name, players, max }] }`: open rooms in the lobby, at most 50; `name` is the host's |
| `{ t:'ready', on }` | lobby | `players` to everyone |
| `{ t:'start' }` | lobby, host only | `start` to everyone, then turns. `error` `not-ready` unless every player is ready (the host counts as ready) |
| `{ t:'cmd', c }` | match | nothing; the command comes back to everyone in a turn |
| `{ t:'hash', tick, h }` | match | nothing, or `desync` to everyone |
| `{ t:'pause', on }` | match, anyone | `{ t:'paused', on, by }` to everyone |
| `{ t:'ping', at }` | any time | `{ t:'pong', at }` |
| `{ t:'leave' }` | in a room | `{ t:'left' }`; `players` to the rest. In a match the seat is given up for good |
| `{ t:'rematch' }` | match or after it, host only | `room` to everyone still connected; the room is a lobby again |
| `{ t:'getlog' }` | match or after it, host only, once in 2 s | one or more `log` |

Fields: `name` 1 to 16 characters after control and invisible formatting characters are stripped and spaces collapsed. `build` 1 to 64 printable ASCII characters; a joiner's must equal the room's. `open` a boolean (left out means invite only). `code` 4 letters, case ignored. `c` 1 to 200 characters, only digits, minus and commas. `tick` a whole number, `h` 1 to 32 printable ASCII characters without spaces. `at` a finite number. `id` 0 to 3, `key` as given in `room`, `from` a whole number.

### Relay to client

| Message | Meaning |
|---|---|
| `{ t:'room', code, you, host, players, open, max, key }` | You are in this room as player `you`. `key` is your secret for `rejoin`; keep it (sessionStorage) and show it to nobody. Also sent to everyone after `rematch` |
| `{ t:'players', players, host }` | The room's players changed. `players` is `[{ id, name, ready, here }]` in joining order |
| `{ t:'start', seed, players, host, turnMs:100, ticksPerTurn:3, delay:2 }` | The match starts. `seed` is a random uint32 |
| `{ t:'turn', n, cmds? }` | Turn `n`. `cmds` is `[[playerId, c], ...]` in the order the relay received them; left out when empty |
| `{ t:'paused', on, by }` | The clock stopped or runs again; `by` is the player who did it |
| `{ t:'desync', tick, hashes:{ id: h } }` | The hashes for `tick` differ. The clock has stopped. Followed by `end` |
| `{ t:'end', reason, turns }` | The relay stopped the clock for good: `desync`, `time` (3 hours) or `log` (command log full). No more turns come |
| `{ t:'resume', fromTurn, turn, code, you, host, players, open, seed, turnMs, ticksPerTurn, delay, paused, ended }` | Answer to `rejoin`. `turn` is how many turns exist now; turns `fromTurn` to `turn - 1` follow at once, then the live ones |
| `{ t:'log', part, parts, seed, turns, ended, dropped:{ id: n }, players, cmds:[[turn, playerId, c], ...] }` | The command log, 1000 commands a part. `dropped` counts each player's commands lost to the rate limit |
| `{ t:'rooms', ... }`, `{ t:'pong', at }`, `{ t:'left' }` | See above |
| `{ t:'error', code, text }` | See below |

Error codes: `bad` (not JSON, unknown type or a field out of range; **three of these close the connection**), `no-room`, `full`, `started`, `build`, and three that the brief did not list: `state` (the message does not fit now, or is host only), `not-ready` (start refused), `limit` (no room free, too many wrong codes, log asked too often, paused too often). Only `bad` counts toward the three.

Close codes: 1008 too many bad messages, too many wrong codes, or a flood; 1009 a message over 16 KB; 1002/1003/1007 a frame that breaks the protocol; 4000 the seat was taken over by a newer `rejoin`; 4001 silent too long; 1001 the relay is shutting down.

## The clock

- Turn `n` covers ticks `n*3` to `n*3+2`; its commands run at tick `n*3`. A client runs tick `T` only when it has turn `floor(T/3)`.
- Turn 0 is sent together with `start`; turn `n` is due `n * 100 ms` after it. The deadline is counted from the start time, so a late timer does not move the later turns. Measured here on Windows over 3 seconds: drift within 6 ms either way, a single turn up to 16 ms off the grid (the system timer's step).
- A command that arrives while the relay's current turn is `k` (turn `k` was the last one sent) goes into turn `k + 2`. Turns 0 and 1 are therefore always empty.
- After a stall of more than a second the relay sends at most 10 turns at once and lets the clock slip instead of sending a burst.
- Pause stops the clock where it is and it goes on from there. Commands that arrive during a pause are kept and run in the first turns after it; the game should not send orders while paused if it does not want that.
- Anyone may pause and anyone may lift it (`Docs/COOP.md`). Lifting is never limited. Pausing is: each player has two pauses at once and one more every 30 s; a pause over that is refused with `error` code `limit`, the clock keeps running and nobody else is told. So a player who pauses again each time the others lift it holds the match for two pauses, then at most once every 30 s. A pause that nobody lifts still lasts until somebody does, or until the 3-hour cut.
- A match is cut 3 hours after `start` on the wall clock (pauses included).

## Hashes

For each tick, once every connected player has reported, the values are compared. Equal: the row is forgotten. Different: `desync` to everyone and the clock stops. A player who is not connected is left out. When a player drops, the rows that only waited for that player are compared at once. At most 20 rows wait; the oldest is forgotten. Reports for a tick at or below the last one compared are ignored, so a player catching up after a rejoin does not disturb the others; that player is compared again from the first tick it reports that the others have not finished.

**Known and accepted (the owner's decision): any seated player can end the match.** The relay does not run the game, so it cannot tell which hash is the right one: one player who reports a different value, by a real desync or on purpose, stops the run for everybody. `desync` carries every player's value by seat, so the clients can show who differed. Rooms are joined by an invite code, co-op never counts for ranked (`Docs/COOP.md`), and the answer to a player who does this is not to invite them again. A majority rule would only help rooms of three or four, and was not asked for.

## Dropping and coming back

- Lobby: a player whose connection closes is removed. If it was the host, the player who joined next becomes host (`players` carries `host`). An empty room keeps its code for 60 s; whoever joins it then is the host.
- Match: the player is marked `here:false` and the match goes on. Within 60 s `rejoin` with the `key` takes the seat back, even from a page that was reloaded: `resume` carries the seed and the players, and the turns follow from the start. A client that kept its state sends `from` (the first turn it lacks) and gets only those. After 60 s the seat is gone; if it was the host's, the host role passes to the first connected player.
- Catch-up is sent in pieces of 500 turns and waits for the socket to drain, so a 3-hour log does not sit in memory twice. Other messages (`players`, `paused`) may arrive between catch-up turns.
- A room with nobody connected for 60 s is deleted.

## Limits

| Limit | Value |
|---|---|
| Message size | 16 KB, fragments together; larger closes with 1009 before the payload is read |
| Frames per connection | 100 a second, burst 200; over it closes with 1008 |
| Commands per player | 40 a second (token bucket); the rest dropped and counted |
| Pauses per player | 2 at once, then one more every 30 s; over it `error` with `limit`. Lifting a pause is not counted |
| Command log per match | 200,000 commands or 8 MB of text; then `end` with `log` |
| Players per room | 4 |
| Live rooms | 200 |
| Rooms created per address | 10 a minute |
| Connections per address | 8 (IPv6 counted by /64); 1000 in total |
| Wrong codes or keys per address | 20 a minute, then closed |
| Silence | 30 s: a WebSocket ping; 30 s more with nothing at all: closed with 4001. Browsers answer pings themselves, so an open tab stays. Checked every 7.5 s, so "30" is 30 to 37.5 |
| Unsent data per connection | 8 MB; a reader that slow is dropped. Every frame the relay writes is counted, the pongs it owes for pings too |

## For the game client

1. **Treat `cmds` as hostile.** The relay only checks that a command is digits, minus and commas. Another player's browser can send `"--,,99999999999999"`. Parse with `int.TryParse`, check the op and every argument, and ignore what does not fit, identically on every client (the result must be the same everywhere or the run desyncs).
2. **Treat names as text.** Control characters are stripped here, but `<` and `>` are not: escape names before they go into a rich-text label.
3. Player ids are seats 0 to 3 and can have gaps (the host leaves a lobby of three: seats 1 and 2 remain; the next to join gets seat 0). Do not assume the host is 0 or that ids are 0..n-1.
4. The relay cannot see that the base fell. The host's `rematch` is what ends a match for the relay; it is accepted during a running match too.
5. The clock starts with `start`. A client that needs seconds to load the scene starts behind and has to catch up; load the scene before the lobby, or ask for a "loaded" gate here.
6. Keep `code`, `you` and `key` to rejoin. On a close with 4000 do not reconnect: a newer tab took the seat.

## Different from the brief, on purpose

- `players`, `start` carry `host`; `room` carries `max` and `key`; `resume` carries the match settings; `rejoin` takes an optional `from`. All additions.
- Three more error codes (`state`, `not-ready`, `limit`), an `end` message and a `left` answer.
- `rematch` and `getlog` are also accepted while a match runs, for the reason in point 4.
- The idle rule runs on every connection, not only in the lobby.
- Extra limits the brief did not ask for: frames per connection, rooms created per address, wrong codes per address, total connections, the command log's size, pauses per player.

## Not done

- No client in the game yet (`Horde.jslib` and the lockstep driver are the game's part).
- Not run against a real browser, only against Node's WebSocket client and raw sockets.
- Not load tested: 200 rooms at once, or a catch-up near the 3-hour mark, have not been measured.
- State is in memory in one process. A restart ends every match.
