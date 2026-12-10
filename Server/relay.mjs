// relay.mjs - the co-op relay (Docs/COOP.md section 3): rooms, the turn clock, hash comparison.
// Every browser runs the same simulation; the relay owns the clock, puts the players' orders in one
// sequence and says which tick they run at. It never simulates and knows nothing about ranked:
// no addresses, no tickets, no board, no secrets from the environment.
// Wire format and limits: RELAY.md.

import http from 'node:http';
import net from 'node:net';
import { createHash, randomBytes, randomInt, timingSafeEqual } from 'node:crypto';
import { pathToFileURL } from 'node:url';
import { upgrade, refuse, MAX_PAYLOAD } from './ws.mjs';

const LETTERS = 'ABCDEFGHJKLMNPQRSTUVWXYZ';          // room codes: no I, no O
const CODE = /^[A-HJ-NP-Z]{4}$/;
const CMD = /^[0-9,-]{1,200}$/;                       // "op,arg,arg": digits, minus and commas only
const HASH = /^[\x21-\x7e]{1,32}$/;
const BUILD = /^[\x20-\x7e]{1,64}$/;
const LOCAL = /^https?:\/\/(localhost|127\.0\.0\.1|\[::1\]|[a-z0-9-]+\.localhost)(:\d{1,5})?$/;

const DEFAULTS = {
  path: '/relay',
  turnMs: 100, ticksPerTurn: 3, delay: 2,  // a turn is 3 ticks; an order runs 2 turns after it arrives
  maxPlayers: 4,
  maxRooms: 200,
  maxConns: 1000,
  maxPerAddr: 8,                 // connections per network address
  maxPayload: MAX_PAYLOAD,       // 16 KB a message
  maxBuffered: 8 * 1024 * 1024,  // unsent bytes before a connection that does not read is dropped
  idleMs: 30_000,                // silent this long: ping; silent this long again: closed
  rejoinMs: 60_000,              // a dropped player's seat is kept this long
  emptyMs: 60_000,               // a room with nobody connected lives this long
  matchMaxMs: 3 * 60 * 60_000,   // a match is cut after 3 hours
  cmdsPerSec: 40,                // per player; the rest is dropped and counted
  pauseBurst: 2, pausesPerMin: 2, // per player: two pauses at once, then one more every 30 s; lifting is never limited
  msgsPerSec: 100, msgBurst: 200, // per connection, all frames; over it the connection is closed
  maxStrikes: 3,                 // bad messages before the connection is closed
  maxMisses: 20,                 // wrong codes or keys per address per minute
  hostsPerMin: 10,               // rooms one address may create per minute
  hashRows: 20,                  // ticks still waiting for a hash from somebody
  maxLogCmds: 200_000,           // commands one match may store (four players at about 4.6 a second for 3 hours)
  maxLogBytes: 8 * 1024 * 1024,  // and their text; past either the match ends
  logPart: 1000,                 // commands per 'log' message
  listMax: 50,
  trustProxy: undefined,         // true or a count of proxies in front; default: env HORDE_TRUST_PROXY, else none
  origins: undefined,            // array or comma list; default: env HORDE_ORIGINS, else any localhost
};

const now = () => performance.now();

// The Origin rule for the upgrade. A request without Origin is not a browser page and passes:
// a program can send any Origin it likes, so refusing those would stop nobody.
function originRule(list) {
  const allowed = (Array.isArray(list) ? list.map(String) : String(list ?? '').split(',')).map((s) => s.trim().toLowerCase().replace(/\/+$/, '')).filter(Boolean);
  return (origin) => {
    if (origin === undefined) return true;
    if (typeof origin !== 'string' || origin.length > 200) return false;
    const o = origin.toLowerCase();
    return allowed.length ? allowed.includes(o) : LOCAL.test(o);
  };
}

// The address limits count on: IPv4 whole, IPv6 by its /64.
function netAddr(req, hops) {
  let ip = req.socket.remoteAddress || '';
  if (hops > 0) {
    const xs = String(req.headers['x-forwarded-for'] || '').split(',').map((s) => s.trim());
    const x = xs[xs.length - hops];
    if (x && net.isIP(x)) ip = x;
  }
  if (ip.startsWith('::ffff:') && net.isIPv4(ip.slice(7))) ip = ip.slice(7);
  if (!net.isIPv6(ip)) return ip;
  const [a, b = null] = ip.split('%')[0].split('::');
  const head = a ? a.split(':') : [], tail = b ? b.split(':') : [];
  const full = b === null ? head : [...head, ...Array(Math.max(0, 8 - head.length - tail.length)).fill('0'), ...tail];
  return full.slice(0, 4).map((x) => (parseInt(x, 16) || 0).toString(16)).join(':') + '::/64';
}

// 1 to 16 characters; control and invisible formatting characters are stripped.
function cleanName(v) {
  if (typeof v !== 'string' || v.length > 128) return null;
  const s = v.toWellFormed().replace(/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}�]/gu, '').replace(/\s+/g, ' ').trim();
  const n = [...s].length;
  return n >= 1 && n <= 16 ? s : null;
}
const cleanBuild = (v) => (typeof v === 'string' && BUILD.test(v) ? v : null);
function cleanCode(v) {
  if (typeof v !== 'string' || v.length !== 4) return null;
  const s = v.toUpperCase();
  return CODE.test(s) ? s : null;
}
// Constant-time string compare (both sides hashed to the same length first).
function same(a, b) {
  const h = (s) => createHash('sha256').update(s).digest();
  return timingSafeEqual(h(a), h(b));
}

export function createRelay(options = {}) {
  const o = { ...DEFAULTS };
  for (const k of Object.keys(DEFAULTS)) if (options[k] !== undefined) o[k] = options[k];
  const env = options.env ?? process.env;
  // true or 1: one proxy in front. A larger number: that many, counted from the right of the header.
  const tp = o.trustProxy ?? env.HORDE_TRUST_PROXY ?? 0;
  const hops = tp === true ? 1 : Math.max(0, Number.parseInt(tp, 10) || 0);
  const okOrigin = originRule(o.origins ?? env.HORDE_ORIGINS);

  const rooms = new Map();     // code -> room
  const conns = new Set();
  const perAddr = new Map();   // address -> live connections
  const misses = new Map();    // address -> { n, at }: wrong codes and keys in the last minute
  const hosted = new Map();    // address -> { n, at }: rooms created in the last minute
  let closed = false;

  const sweeper = setInterval(sweep, Math.max(10, Math.floor(o.idleMs / 4)));
  sweeper.unref();

  // ---- sending ----
  const tell = (c, obj) => { if (c) c.ws.send(JSON.stringify(obj)); };
  function all(room, obj) {
    const text = JSON.stringify(obj);
    for (const p of room.players) if (p.c) p.c.ws.send(text);
  }
  const fail = (c, code, text) => tell(c, { t: 'error', code, text });
  // A malformed message. Three of them close the connection.
  function bad(c, text) {
    fail(c, 'bad', text);
    if (++c.strikes >= o.maxStrikes) c.ws.close(1008, 'too many bad messages');
  }
  // Counts per address inside a one-minute window. True while under the limit.
  function count(map, addr, limit) {
    const t = now();
    let r = map.get(addr);
    if (!r || t - r.at > 60_000) map.set(addr, r = { n: 0, at: t });
    return ++r.n <= limit;
  }
  // A wrong room code or rejoin key. Enough of them from one address and the connection is closed,
  // so invite-only rooms cannot be found by trying codes.
  function miss(c, code, text) {
    if (count(misses, c.addr, o.maxMisses)) return fail(c, code, text);
    fail(c, 'limit', 'too many wrong codes, wait a minute');
    c.ws.close(1008, 'too many wrong codes');
  }

  const view = (room) => room.players.map((p) => ({ id: p.id, name: p.name, ready: p.ready || p.id === room.host, here: p.here }));
  const playersMsg = (room) => ({ t: 'players', players: view(room), host: room.host });
  const roomMsg = (room, p) => ({ t: 'room', code: room.code, you: p.id, host: room.host, players: view(room), open: room.open, max: o.maxPlayers, key: p.key });
  const turnText = (n, cmds) => (cmds ? `{"t":"turn","n":${n},"cmds":${JSON.stringify(cmds)}}` : `{"t":"turn","n":${n}}`);

  // ---- connections ----
  function handleUpgrade(req, socket, head) {
    socket.on('error', () => {});
    if (closed) return refuse(socket, 503, 'relay is closing');
    if (!okOrigin(req.headers.origin)) return refuse(socket, 403, 'origin not allowed');
    const addr = netAddr(req, hops);
    if (conns.size >= o.maxConns) return refuse(socket, 503, 'relay is full');
    if ((perAddr.get(addr) || 0) >= o.maxPerAddr) return refuse(socket, 429, 'too many connections');
    const ws = upgrade(req, socket, head, { maxPayload: o.maxPayload, maxBuffered: o.maxBuffered });
    if (!ws) return;
    const c = { ws, addr, room: null, p: null, strikes: 0, seen: now(), pinged: null, tokens: o.msgBurst, tokAt: now() };
    conns.add(c);
    perAddr.set(addr, (perAddr.get(addr) || 0) + 1);
    ws.on('frame', () => {
      c.seen = now(); c.pinged = null;
      if (!take(c, o.msgsPerSec, o.msgBurst)) ws.close(1008, 'flood');
    });
    ws.on('message', (text) => onMessage(c, text));
    ws.on('close', () => {
      conns.delete(c);
      const n = (perAddr.get(addr) || 1) - 1;
      if (n > 0) perAddr.set(addr, n); else perAddr.delete(addr);
      if (c.room) drop(c, false);
    });
  }

  // Token bucket on x.tokens / x.tokAt.
  function take(x, perSec, burst) {
    const t = now();
    x.tokens = Math.min(burst, x.tokens + (t - x.tokAt) * perSec / 1000);
    x.tokAt = t;
    if (x.tokens < 1) return false;
    x.tokens -= 1;
    return true;
  }

  // Ping the silent, close the ones that stayed silent, forget old counters.
  function sweep() {
    const t = now();
    for (const c of conns) {
      if (c.pinged !== null) { if (t - c.pinged >= o.idleMs) c.ws.close(4001, 'idle'); }
      else if (t - c.seen >= o.idleMs) { c.pinged = t; c.ws.ping(); }
    }
    for (const map of [misses, hosted]) for (const [a, r] of map) if (t - r.at > 60_000) map.delete(a);
  }

  function onMessage(c, text) {
    if (c.ws.closing) return;      // closed for flooding by the frame that carried this message
    let m;
    try { m = JSON.parse(text); } catch { return bad(c, 'not JSON'); }
    if (m === null || typeof m !== 'object' || Array.isArray(m) || typeof m.t !== 'string') return bad(c, 'no message type');
    const fn = handlers.get(m.t);
    if (!fn) return bad(c, 'unknown message type');
    fn(c, m);
  }

  // ---- rooms ----
  function newCode() {
    for (;;) {
      let code = '';
      for (let i = 0; i < 4; i++) code += LETTERS[randomInt(LETTERS.length)];
      if (!rooms.has(code)) return code;
    }
  }

  // Put a connection on the lowest free seat of a room.
  function seat(room, c, name) {
    let id = 0;
    while (room.players.some((p) => p.id === id)) id++;
    const p = { id, name, ready: false, here: true, key: randomBytes(16).toString('base64url'), c,
      goneTimer: null, tokens: o.cmdsPerSec, tokAt: now(), dropped: 0, next: 0, pumping: false,
      pause: { tokens: o.pauseBurst, tokAt: now() } };
    room.players.push(p);
    c.room = room; c.p = p;
    clearTimeout(room.emptyTimer);
    return p;
  }

  // The host must be somebody who can still come back; otherwise the next connected player takes over.
  function passHost(room) {
    const h = room.players.find((p) => p.id === room.host);
    if (h && (h.c || h.key)) return false;
    const next = room.players.find((p) => p.c);
    if (!next) return false;
    room.host = next.id;
    return true;
  }

  // A connection leaves its room: by a 'leave' message (forGood) or because the socket closed.
  function drop(c, forGood) {
    const room = c.room, p = c.p;
    c.room = null; c.p = null;
    p.c = null; p.here = false;
    if (room.state === 'lobby') {
      room.players.splice(room.players.indexOf(p), 1);
    } else if (forGood) {
      p.key = null;
    } else {
      // In a match the seat is kept for a while and 'rejoin' takes it back.
      p.goneTimer = setTimeout(() => {
        p.goneTimer = null; p.key = null;
        if (passHost(room)) all(room, playersMsg(room));
      }, o.rejoinMs);
    }
    passHost(room);
    all(room, playersMsg(room));
    if (room.m && !room.m.ended) recheck(room);   // rows that only waited for this player
    if (!room.players.some((q) => q.c)) {
      clearTimeout(room.emptyTimer);
      room.emptyTimer = setTimeout(() => removeRoom(room), o.emptyMs);
    }
  }

  function removeRoom(room) {
    stopClock(room);
    clearTimeout(room.emptyTimer);
    for (const p of room.players) {
      clearTimeout(p.goneTimer);
      if (p.c) { p.c.room = null; p.c.p = null; p.c = null; }
    }
    rooms.delete(room.code);
  }

  // ---- the match clock ----
  function startMatch(room) {
    const t = now();
    const m = room.m = {
      seed: randomBytes(4).readUInt32BE(0),
      t0: t,               // turn n is due at t0 + n * turnMs
      turn: 0,             // turns sent so far; the relay's "current turn" is turn - 1
      log: new Map(),      // turn -> [[playerId, c], ...]; only turns that carry commands
      cmds: 0, bytes: 0,   // size of the log
      paused: false, pausedAt: 0,
      timer: null, capTimer: null,
      hashes: new Map(),   // tick -> Map(playerId -> hash), until everybody has reported
      hashDone: -1,        // the last tick compared
      ended: null,         // 'desync' | 'time' | 'log' once the clock has stopped for good
    };
    room.state = 'match';
    for (const p of room.players) { p.next = 0; p.pumping = false; p.dropped = 0; p.tokens = o.cmdsPerSec; p.tokAt = t; }
    all(room, { t: 'start', seed: m.seed, players: view(room), host: room.host, turnMs: o.turnMs, ticksPerTurn: o.ticksPerTurn, delay: o.delay });
    m.capTimer = setTimeout(() => endMatch(room, 'time'), o.matchMaxMs);
    clock(room);           // sends turn 0 at once
  }

  // Send every turn that is due, then sleep until the next deadline. Deadlines are counted from t0,
  // so a late timer does not push the later turns back.
  function clock(room) {
    const m = room.m;
    if (!m || m.ended || m.paused) return;
    const t = now();
    let burst = 0;
    while (t >= m.t0 + m.turn * o.turnMs) {
      if (++burst > 10) { m.t0 = t + o.turnMs - m.turn * o.turnMs; break; }   // after a long stall the clock slips
      sendTurn(room);
    }
    m.timer = setTimeout(() => clock(room), Math.max(1, Math.ceil(m.t0 + m.turn * o.turnMs - now())));
  }

  function sendTurn(room) {
    const m = room.m, n = m.turn++;
    const text = turnText(n, m.log.get(n));
    for (const p of room.players) {
      if (p.c && !p.pumping && p.next === n) { p.c.ws.send(text); p.next = n + 1; }
    }
  }

  // Send a player the stored turns it does not have yet, in pieces, without flooding its socket.
  function pump(room, p) {
    const m = room.m, c = p.c;
    if (!m || !c) return;
    let sent = 0;
    while (p.next < m.turn && sent < 500 && c.ws.buffered < 256 * 1024) {
      c.ws.send(turnText(p.next, m.log.get(p.next)));
      p.next++; sent++;
    }
    p.pumping = p.next < m.turn;
    if (!p.pumping) return;
    const again = () => { if (p.c === c && room.m === m) pump(room, p); };
    if (c.ws.buffered >= 256 * 1024) c.ws.onDrain(again); else setImmediate(again);
  }

  function stopClock(room) {
    if (!room.m) return;
    clearTimeout(room.m.timer);
    clearTimeout(room.m.capTimer);
  }

  function endMatch(room, reason) {
    const m = room.m;
    if (!m || m.ended) return;
    m.ended = reason;
    room.state = 'ended';
    stopClock(room);
    all(room, { t: 'end', reason, turns: m.turn });
  }

  // ---- state hashes ----
  // A row is compared once every connected player has reported that tick.
  function checkRow(room, tick, row) {
    const m = room.m;
    const here = room.players.filter((p) => p.c);
    if (!here.length || !here.every((p) => row.has(p.id))) return;
    for (const k of [...m.hashes.keys()]) if (k <= tick) m.hashes.delete(k);
    m.hashDone = Math.max(m.hashDone, tick);
    const first = row.get(here[0].id);
    if (here.every((p) => row.get(p.id) === first)) return;
    const hashes = {};
    for (const p of here) hashes[p.id] = row.get(p.id);
    all(room, { t: 'desync', tick, hashes });
    endMatch(room, 'desync');
  }

  function recheck(room) {
    for (const [tick, row] of [...room.m.hashes]) {
      if (room.m.ended) return;
      if (room.m.hashes.has(tick)) checkRow(room, tick, row);
    }
  }

  // ---- messages ----
  const handlers = new Map(Object.entries({
    host(c, m) {
      if (c.room) return fail(c, 'state', 'already in a room');
      const name = cleanName(m.name), build = cleanBuild(m.build);
      if (!name || !build || (m.open !== undefined && typeof m.open !== 'boolean')) return bad(c, 'host needs a name (1 to 16 characters), a build and open');
      if (rooms.size >= o.maxRooms || !count(hosted, c.addr, o.hostsPerMin)) return fail(c, 'limit', 'no room free right now, try again in a minute');
      const room = { code: newCode(), build, open: m.open === true, host: 0, players: [], state: 'lobby', m: null, emptyTimer: null, logAt: -Infinity };
      rooms.set(room.code, room);
      tell(c, roomMsg(room, seat(room, c, name)));
    },

    join(c, m) {
      if (c.room) return fail(c, 'state', 'already in a room');
      const code = cleanCode(m.code), name = cleanName(m.name), build = cleanBuild(m.build);
      if (!code || !name || !build) return bad(c, 'join needs a code, a name (1 to 16 characters) and a build');
      const room = rooms.get(code);
      if (!room) return miss(c, 'no-room', 'no room with that code');
      if (room.state !== 'lobby') return fail(c, 'started', 'that match has already started');
      if (room.players.length >= o.maxPlayers) return fail(c, 'full', 'that room is full');
      if (room.build !== build) return fail(c, 'build', 'that room runs another version of the game; reload the page');
      const p = seat(room, c, name);
      if (room.players.length === 1) room.host = p.id;   // the room stood empty: the newcomer hosts
      tell(c, roomMsg(room, p));
      all(room, playersMsg(room));
    },

    // Take back a seat after a dropped connection, and get the turns from 'from' (default: the start).
    rejoin(c, m) {
      if (c.room) return fail(c, 'state', 'already in a room');
      const code = cleanCode(m.code);
      if (!code || !Number.isInteger(m.id) || m.id < 0 || m.id >= o.maxPlayers ||
          typeof m.key !== 'string' || m.key.length < 1 || m.key.length > 64 ||
          (m.from !== undefined && !(Number.isInteger(m.from) && m.from >= 0))) return bad(c, 'rejoin needs code, id and key');
      const room = rooms.get(code);
      const p = room && room.state !== 'lobby' ? room.players.find((q) => q.id === m.id) : null;
      if (!p || !p.key || !same(p.key, m.key)) return miss(c, 'no-room', 'no seat to come back to');
      if (p.c) { const old = p.c; old.room = null; old.p = null; old.ws.close(4000, 'replaced'); }   // a stale socket
      clearTimeout(p.goneTimer); p.goneTimer = null;
      clearTimeout(room.emptyTimer);
      p.c = c; p.here = true; c.room = room; c.p = p;
      const g = room.m;
      p.next = Math.min(m.from ?? 0, g.turn);
      p.pumping = false;
      tell(c, { t: 'resume', fromTurn: p.next, turn: g.turn, code: room.code, you: p.id, host: room.host, players: view(room),
        open: room.open, seed: g.seed, turnMs: o.turnMs, ticksPerTurn: o.ticksPerTurn, delay: o.delay, paused: g.paused, ended: g.ended });
      pump(room, p);
      all(room, playersMsg(room));
    },

    list(c) {
      const out = [];
      for (const r of rooms.values()) {
        if (!r.open || r.state !== 'lobby' || !r.players.length) continue;
        const h = r.players.find((p) => p.id === r.host) || r.players[0];
        out.push({ code: r.code, name: h.name, players: r.players.length, max: o.maxPlayers });
        if (out.length >= o.listMax) break;
      }
      tell(c, { t: 'rooms', rooms: out });
    },

    ready(c, m) {
      if (!c.room || c.room.state !== 'lobby') return fail(c, 'state', 'not in a lobby');
      if (typeof m.on !== 'boolean') return bad(c, 'ready needs on');
      c.p.ready = m.on;
      all(c.room, playersMsg(c.room));
    },

    start(c) {
      const room = c.room;
      if (!room || room.state !== 'lobby') return fail(c, 'state', 'not in a lobby');
      if (c.p.id !== room.host) return fail(c, 'state', 'only the host starts the match');
      if (!room.players.every((p) => p.ready || p.id === room.host)) return fail(c, 'not-ready', 'not everyone is ready');
      startMatch(room);
    },

    cmd(c, m) {
      const room = c.room, g = room && room.m;
      if (typeof m.c !== 'string' || !CMD.test(m.c)) return bad(c, 'bad command');
      if (!g || room.state !== 'match') return;          // a moment too early or too late: ignored
      const p = c.p;
      if (!take(p, o.cmdsPerSec, o.cmdsPerSec)) { p.dropped++; return; }
      // The log is what a late player catches up from, so it cannot lose commands: when it is full the match ends.
      if (g.cmds >= o.maxLogCmds || g.bytes + m.c.length > o.maxLogBytes) return endMatch(room, 'log');
      const n = g.turn - 1 + o.delay;                     // received during turn k: runs in turn k + delay
      let list = g.log.get(n);
      if (!list) g.log.set(n, list = []);
      list.push([p.id, m.c]);
      g.cmds++;
      g.bytes += m.c.length;
    },

    hash(c, m) {
      const room = c.room, g = room && room.m;
      if (!Number.isInteger(m.tick) || m.tick < 0 || typeof m.h !== 'string' || !HASH.test(m.h)) return bad(c, 'bad hash');
      if (!g || room.state !== 'match') return;
      if (m.tick <= g.hashDone || m.tick > g.turn * o.ticksPerTurn) return;   // already compared, or not released yet
      let row = g.hashes.get(m.tick);
      if (!row) {
        g.hashes.set(m.tick, row = new Map());
        if (g.hashes.size > o.hashRows) g.hashes.delete(g.hashes.keys().next().value);   // forget the oldest
      }
      if (!row.has(c.p.id)) row.set(c.p.id, m.h);
      checkRow(room, m.tick, row);
    },

    // Pause belongs to the relay: it stops and restarts the turn clock for everybody. Anyone may
    // pause and anyone may lift it (Docs/COOP.md). So that one player cannot hold the match by
    // pausing again each time it is lifted, each player's pauses are counted; lifting never is.
    pause(c, m) {
      const room = c.room, g = room && room.m;
      if (typeof m.on !== 'boolean') return bad(c, 'pause needs on');
      if (!g || room.state !== 'match') return fail(c, 'state', 'no match running');
      if (m.on === g.paused) return;
      if (m.on && !take(c.p.pause, o.pausesPerMin / 60, o.pauseBurst)) return fail(c, 'limit', 'paused too often, wait a moment');
      g.paused = m.on;
      if (m.on) { g.pausedAt = now(); clearTimeout(g.timer); }
      else g.t0 += now() - g.pausedAt;                   // the clock goes on where it stopped
      all(room, { t: 'paused', on: m.on, by: c.p.id });
      if (!m.on) clock(room);
    },

    ping(c, m) {
      if (typeof m.at !== 'number' || !Number.isFinite(m.at)) return bad(c, 'ping needs at');
      tell(c, { t: 'pong', at: m.at });
    },

    leave(c) {
      if (!c.room) return fail(c, 'state', 'not in a room');
      drop(c, true);
      tell(c, { t: 'left' });
    },

    // Back to the lobby with everyone still connected. The host may also call it on a running match
    // (the relay cannot see that the base fell; the game ends in the browsers).
    rematch(c) {
      const room = c.room;
      if (!room || room.state === 'lobby') return fail(c, 'state', 'no match to leave');
      if (c.p.id !== room.host) return fail(c, 'state', 'only the host calls a rematch');
      stopClock(room);
      room.m = null;
      room.state = 'lobby';
      for (const p of room.players) clearTimeout(p.goneTimer);
      room.players = room.players.filter((p) => p.c);
      for (const p of room.players) { p.ready = false; p.pumping = false; }
      for (const p of room.players) tell(p.c, roomMsg(room, p));
    },

    // The command log of the match, for the host, for debugging a desync.
    getlog(c) {
      const room = c.room, g = room && room.m;
      if (!g) return fail(c, 'state', 'no match');
      if (c.p.id !== room.host) return fail(c, 'state', 'only the host gets the log');
      if (now() - room.logAt < 2000) return fail(c, 'limit', 'asked too often');
      room.logAt = now();
      const cmds = [];
      for (const [n, list] of g.log) if (n < g.turn) for (const [id, s] of list) cmds.push([n, id, s]);
      const dropped = {};
      for (const p of room.players) dropped[p.id] = p.dropped;
      const parts = Math.max(1, Math.ceil(cmds.length / o.logPart));
      for (let i = 0; i < parts; i++) {
        tell(c, { t: 'log', part: i, parts, seed: g.seed, turns: g.turn, ended: g.ended, dropped,
          players: view(room), cmds: cmds.slice(i * o.logPart, (i + 1) * o.logPart) });
      }
    },
  }));

  function close() {
    if (closed) return;
    closed = true;
    clearInterval(sweeper);
    for (const room of [...rooms.values()]) removeRoom(room);
    for (const c of [...conns]) { c.ws.close(1001, 'relay closing'); c.ws.destroy(); }
  }

  const stats = () => ({ rooms: rooms.size, connections: conns.size });
  return { handleUpgrade, close, stats, options: o };
}

// Handle upgrade requests for /relay on an existing node:http server.
export function attach(httpServer, opts = {}) {
  const relay = createRelay(opts);
  const path = relay.options.path;
  httpServer.on('upgrade', (req, socket, head) => {
    if (String(req.url).split('?')[0] === path) return relay.handleUpgrade(req, socket, head);
    // Not ours. If nobody else listens for upgrades, answer instead of leaving the socket hanging.
    if (httpServer.listenerCount('upgrade') === 1) { socket.on('error', () => {}); refuse(socket, 404, 'not found'); }
  });
  return relay;
}

// The relay alone: a tiny HTTP server with /health and the WebSocket on /relay.
export function start(port = 0, opts = {}) {
  const server = http.createServer((req, res) => {
    const ok = req.method === 'GET' && req.url === '/health';
    const body = ok ? JSON.stringify({ ok: true, ...relay.stats() }) : 'HORDE.EXE co-op relay: WebSocket on /relay\n';
    res.writeHead(ok ? 200 : 404, { 'Content-Type': ok ? 'application/json' : 'text/plain; charset=utf-8', 'Content-Length': Buffer.byteLength(body), 'Cache-Control': 'no-store' });
    res.end(body);
  });
  const relay = attach(server, opts);
  const host = opts.host ?? process.env.HORDE_RELAY_HOST ?? '127.0.0.1';
  const close = () => new Promise((done) => { relay.close(); server.close(() => done()); server.closeAllConnections(); });
  return new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, host, () => resolve({ server, relay, port: server.address().port, host, close }));
  });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const port = Number.parseInt(process.env.HORDE_RELAY_PORT ?? process.env.PORT ?? '8790', 10);
  const s = await start(port);
  console.log(`HORDE.EXE relay on ws://${s.host}:${s.port}/relay`);
}
