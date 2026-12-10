// Tests for the co-op relay. Each test starts its own relay on a random port and talks to it over
// real sockets: the global WebSocket client for the protocol, a raw TCP socket for frame-level cases.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import net from 'node:net';
import http from 'node:http';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { randomBytes } from 'node:crypto';
import { start, attach } from '../relay.mjs';
import { acceptKey } from '../ws.mjs';

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function until(fn, ms = 3000, what = 'a condition') {
  const end = performance.now() + ms;
  for (;;) {
    const v = fn();
    if (v) return v;
    if (performance.now() > end) throw new Error('timed out waiting for ' + what);
    await sleep(5);
  }
}

async function relay(t, opts) {
  const s = await start(0, opts);
  t.after(() => s.close());
  return s;
}

// A WebSocket client that sorts what arrives: turns into c.turns, everything else into c.inbox.
function client(s) {
  const ws = new WebSocket(`ws://127.0.0.1:${s.port}/relay`);
  const c = { ws, inbox: [], turns: [], turnAt: [] };
  c.closed = new Promise((res) => ws.addEventListener('close', (e) => res({ code: e.code, reason: e.reason })));
  ws.addEventListener('message', (e) => {
    const m = JSON.parse(e.data);
    if (m.t === 'turn') { c.turns.push(m); c.turnAt.push(performance.now()); } else c.inbox.push(m);
  });
  c.send = (o) => ws.send(typeof o === 'string' ? o : JSON.stringify(o));
  // The first message of a type not yet taken.
  c.take = (type, ms) => until(() => {
    const i = c.inbox.findIndex((m) => m.t === type);
    return i < 0 ? null : c.inbox.splice(i, 1)[0];
  }, ms, `'${type}'`);
  c.close = () => { ws.close(); return c.closed; };
  // Resolves with the number of the next turn at the moment it arrives.
  c.nextTurn = () => new Promise((res) => {
    const f = (e) => { const m = JSON.parse(e.data); if (m.t === 'turn') { ws.removeEventListener('message', f); res(m.n); } };
    ws.addEventListener('message', f);
  });
  return new Promise((res, rej) => {
    ws.addEventListener('open', () => res(c));
    ws.addEventListener('error', () => rej(new Error('could not connect')));
  });
}

async function host(s, extra = {}) {
  const c = await client(s);
  c.send({ t: 'host', name: 'Ann', build: 'b1', open: false, ...extra });
  c.room = await c.take('room');
  return c;
}

async function join(s, code, name = 'Bob', build = 'b1') {
  const c = await client(s);
  c.send({ t: 'join', code, name, build });
  c.room = await c.take('room');
  return c;
}

// n players in a started match. Returns the clients, host first; each has .started (the start message).
async function match(s, n = 2) {
  const a = await host(s);
  const cs = [a];
  for (let i = 1; i < n; i++) {
    const c = await join(s, a.room.code, 'P' + i);
    c.send({ t: 'ready', on: true });
    cs.push(c);
  }
  await until(() => a.inbox.some((m) => m.t === 'players' && m.players.length === n && m.players.every((p) => p.ready)) || n === 1, 3000, 'everyone ready');
  a.send({ t: 'start' });
  for (const c of cs) { c.started = await c.take('start'); c.inbox.length = 0; }
  return cs;
}

const cmdsOf = (turns) => turns.flatMap((t) => (t.cmds || []).map(([id, c]) => [t.n, id, c]));
const consecutive = (turns, from = 0) => turns.every((t, i) => t.n === from + i);

// A raw WebSocket client on a TCP socket, for handshake and frame tests. It never answers pings.
function raw(s, { path = '/relay', headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const sock = net.connect(s.port, '127.0.0.1');
    const key = randomBytes(16).toString('base64');
    const r = { sock, key, status: 0, head: '', frames: [], gone: false };
    let buf = Buffer.alloc(0), answered = false;
    sock.on('connect', () => sock.write(`GET ${path} HTTP/1.1\r\nHost: 127.0.0.1\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n` +
      `Sec-WebSocket-Key: ${key}\r\nSec-WebSocket-Version: 13\r\n` + Object.entries(headers).map(([k, v]) => `${k}: ${v}\r\n`).join('') + '\r\n'));
    sock.on('data', (d) => {
      buf = Buffer.concat([buf, d]);
      if (!answered) {
        const i = buf.indexOf('\r\n\r\n');
        if (i < 0) return;
        r.head = buf.subarray(0, i).toString();
        r.status = Number(r.head.split(' ')[1]);
        buf = buf.subarray(i + 4);
        answered = true;
        resolve(r);
      }
      while (r.status === 101 && buf.length >= 2) {      // server frames are not masked
        let len = buf[1] & 0x7f, off = 2;
        if (len === 126) { if (buf.length < 4) break; len = buf.readUInt16BE(2); off = 4; }
        else if (len === 127) { if (buf.length < 10) break; len = Number(buf.readBigUInt64BE(2)); off = 10; }
        if (buf.length < off + len) break;
        r.frames.push({ op: buf[0] & 0x0f, fin: (buf[0] & 0x80) !== 0, masked: (buf[1] & 0x80) !== 0, data: Buffer.from(buf.subarray(off, off + len)) });
        buf = buf.subarray(off + len);
      }
    });
    sock.on('error', reject);
    sock.on('close', () => { r.gone = true; });
    // Write one frame. 'announce' lies about the length; 'mask: false' breaks the rule on purpose.
    r.frame = (op, payload = '', { fin = true, mask = true, announce } = {}) => {
      const data = Buffer.from(payload);
      const len = announce ?? data.length;
      const head = len < 126 ? Buffer.from([0, len]) : Buffer.from([0, 126, len >> 8, len & 255]);
      head[0] = (fin ? 0x80 : 0) | op;
      if (!mask) return sock.write(Buffer.concat([head, data]));
      head[1] |= 0x80;
      const k = randomBytes(4);
      const body = Buffer.from(data);
      for (let i = 0; i < body.length; i++) body[i] ^= k[i & 3];
      sock.write(Buffer.concat([head, k, body]));
    };
    r.text = () => r.frames.filter((f) => f.op === 1).map((f) => JSON.parse(f.data.toString()));
    r.closeCode = () => { const f = r.frames.find((x) => x.op === 8); return f ? f.data.readUInt16BE(0) : null; };
  });
}

// ---------------------------------------------------------------- rooms

test('host and join', async (t) => {
  const s = await relay(t);
  const a = await host(s);
  assert.match(a.room.code, /^[A-HJ-NP-Z]{4}$/);
  assert.equal(a.room.you, 0);
  assert.equal(a.room.host, 0);
  assert.equal(a.room.open, false);
  assert.deepEqual(a.room.players, [{ id: 0, name: 'Ann', ready: true, here: true }]);
  assert.ok(typeof a.room.key === 'string' && a.room.key.length >= 16);

  const b = await join(s, a.room.code.toLowerCase());      // codes are not case sensitive
  assert.equal(b.room.you, 1);
  assert.equal(b.room.host, 0);
  assert.equal(b.room.code, a.room.code);
  assert.notEqual(b.room.key, a.room.key);
  const want = [{ id: 0, name: 'Ann', ready: true, here: true }, { id: 1, name: 'Bob', ready: false, here: true }];
  assert.deepEqual(b.room.players, want);
  assert.deepEqual((await a.take('players')).players, want);
  assert.deepEqual((await b.take('players')).players, want);

  const c = await client(s);
  c.send({ t: 'join', code: a.room.code === 'ZZZZ' ? 'YYYY' : 'ZZZZ', name: 'Cy', build: 'b1' });
  assert.equal((await c.take('error')).code, 'no-room');
  c.send({ t: 'ping', at: 12.5 });
  assert.deepEqual(await c.take('pong'), { t: 'pong', at: 12.5 });
});

test('names are cleaned and bounded', async (t) => {
  const s = await relay(t);
  const a = await host(s, { name: ' A\u0000n‮n\n ' });
  assert.equal(a.room.players[0].name, 'Ann');
  const b = await client(s);
  b.send({ t: 'join', code: a.room.code, name: 'x'.repeat(17), build: 'b1' });
  assert.equal((await b.take('error')).code, 'bad');
  b.send({ t: 'join', code: a.room.code, name: '\u0001\u0002', build: 'b1' });
  assert.equal((await b.take('error')).code, 'bad');
  b.send({ t: 'join', code: a.room.code, name: 'ÅsaÅsaÅsaÅsaÅsa!', build: 'b1' });   // 16 characters, more bytes
  assert.equal((await b.take('room')).players[1].name, 'ÅsaÅsaÅsaÅsaÅsa!');
});

test('list shows open rooms that are still in the lobby', async (t) => {
  const s = await relay(t);
  const open = await host(s, { open: true });
  const hidden = await host(s, { name: 'Hid' });
  const c = await client(s);
  c.send({ t: 'list' });
  assert.deepEqual((await c.take('rooms')).rooms, [{ code: open.room.code, name: 'Ann', players: 1, max: 4 }]);

  const b = await join(s, open.room.code);
  c.send({ t: 'list' });
  assert.deepEqual((await c.take('rooms')).rooms, [{ code: open.room.code, name: 'Ann', players: 2, max: 4 }]);

  b.send({ t: 'ready', on: true });
  await until(() => open.inbox.some((m) => m.t === 'players' && m.players[1]?.ready));
  open.send({ t: 'start' });
  await open.take('start');
  c.send({ t: 'list' });
  assert.deepEqual((await c.take('rooms')).rooms, []);
  assert.ok(hidden.room.code);
});

test('a wrong build is refused', async (t) => {
  const s = await relay(t);
  const a = await host(s);
  const b = await client(s);
  b.send({ t: 'join', code: a.room.code, name: 'Bob', build: 'b2' });
  const e = await b.take('error');
  assert.equal(e.code, 'build');
  assert.equal(typeof e.text, 'string');
  b.send({ t: 'join', code: a.room.code, name: 'Bob', build: 'b1' });
  assert.equal((await b.take('room')).you, 1);
});

test('a room holds four players', async (t) => {
  const s = await relay(t);
  const a = await host(s);
  const ids = [];
  for (let i = 0; i < 3; i++) ids.push((await join(s, a.room.code, 'P' + i)).room.you);
  assert.deepEqual(ids, [1, 2, 3]);
  const e = await client(s);
  e.send({ t: 'join', code: a.room.code, name: 'Eve', build: 'b1' });
  assert.equal((await e.take('error')).code, 'full');
});

test('ready and start', async (t) => {
  const s = await relay(t);
  const a = await host(s);
  const b = await join(s, a.room.code);
  b.send({ t: 'start' });
  assert.equal((await b.take('error')).code, 'state');       // only the host starts
  a.send({ t: 'start' });
  assert.equal((await a.take('error')).code, 'not-ready');
  b.send({ t: 'ready', on: true });
  await until(() => a.inbox.some((m) => m.t === 'players' && m.players[1].ready), 3000, 'ready seen by the host');
  a.send({ t: 'start' });
  const sa = await a.take('start'), sb = await b.take('start');
  assert.deepEqual(sa, sb);
  assert.ok(Number.isInteger(sa.seed) && sa.seed >= 0 && sa.seed <= 0xffffffff);
  assert.equal(sa.turnMs, 100);
  assert.equal(sa.ticksPerTurn, 3);
  assert.equal(sa.delay, 2);
  assert.deepEqual(sa.players.map((p) => [p.id, p.name, p.here]), [[0, 'Ann', true], [1, 'Bob', true]]);

  const c = await client(s);
  c.send({ t: 'join', code: a.room.code, name: 'Late', build: 'b1' });
  assert.equal((await c.take('error')).code, 'started');
});

test('host migration in the lobby', async (t) => {
  const s = await relay(t);
  const a = await host(s);
  const b = await join(s, a.room.code, 'Bob');
  const c = await join(s, a.room.code, 'Cy');
  await a.close();
  const pb = await until(() => b.inbox.find((m) => m.t === 'players' && m.players.every((p) => p.id !== 0)), 3000, 'the host leaving');
  assert.equal(pb.host, 1);
  assert.deepEqual(pb.players.map((p) => [p.id, p.ready]), [[1, true], [2, false]]);
  await until(() => c.inbox.find((m) => m.t === 'players' && m.host === 1));

  c.send({ t: 'start' });
  assert.equal((await c.take('error')).code, 'state');
  c.send({ t: 'ready', on: true });
  await until(() => b.inbox.some((m) => m.t === 'players' && m.players.every((p) => p.ready)));
  b.send({ t: 'start' });
  assert.equal((await c.take('start')).host, 1);

  // The freed seat 0 is given to the next player to join a lobby.
  const d = await host(s);
  const e = await join(s, d.room.code);
  e.send({ t: 'leave' });
  await e.take('left');
  assert.equal((await join(s, d.room.code, 'Fay')).room.you, 1);
});

// ---------------------------------------------------------------- the match

test('two clients send commands; both get the same turns, commands two turns later', async (t) => {
  const s = await relay(t);
  const [a, b] = await match(s);
  const sent = [];                       // [player, command, the relay's turn when it was sent]
  for (let i = 0; i < 5; i++) {
    let k = await a.nextTurn();
    a.send({ t: 'cmd', c: `1,${i},-5` });
    sent.push([0, `1,${i},-5`, k]);
    k = await b.nextTurn();
    b.send({ t: 'cmd', c: `2,${i}` });
    sent.push([1, `2,${i}`, k]);
  }
  await until(() => a.turns.length >= 20 && b.turns.length >= 20, 4000, 'twenty turns');
  const n = Math.min(a.turns.length, b.turns.length);
  const ta = a.turns.slice(0, n), tb = b.turns.slice(0, n);
  assert.deepEqual(ta, tb);                                   // identical streams
  assert.ok(consecutive(ta), 'turn numbers run 0, 1, 2, ...');
  assert.ok(!('cmds' in ta[0]) && !('cmds' in ta[1]), 'empty turns carry no cmds');

  const got = cmdsOf(ta);
  assert.equal(got.length, sent.length);
  let exact = 0;
  for (const [player, c, k] of sent) {
    const hit = got.find((g) => g[1] === player && g[2] === c);
    assert.ok(hit, `command ${c} arrived`);
    const lag = hit[0] - k;
    // Sent the moment turn k arrived, so the relay was in turn k (or, on a stalled machine, k + 1).
    assert.ok(lag === 2 || lag === 3, `command ${c} sent in turn ${k} ran in turn ${hit[0]}`);
    if (lag === 2) exact++;
  }
  assert.ok(exact >= 8, `${exact} of 10 commands ran exactly two turns later`);
  // Each player's commands keep their order.
  assert.deepEqual(got.filter((g) => g[1] === 0).map((g) => g[2]), [0, 1, 2, 3, 4].map((i) => `1,${i},-5`));
});

test('turn timing: 100 ms a turn over 3 seconds, without drift', async (t) => {
  const s = await relay(t);
  const [a] = await match(s, 1);
  const t0 = performance.now();
  await sleep(3000);
  const turns = a.turns.slice(), at = a.turnAt.slice();
  assert.ok(consecutive(turns));
  const inWindow = at.filter((x) => x - t0 <= 3000).length;
  assert.ok(inWindow >= 29 && inWindow <= 32, `${inWindow} turns in 3 s`);
  // How late each turn was against a perfect 100 ms grid laid from the first one.
  const off = at.map((x, i) => x - at[0] - i * 100);
  const median = (xs) => xs.slice().sort((p, q) => p - q)[xs.length >> 1];
  const drift = median(off.slice(-7)) - median(off.slice(0, 7));
  t.diagnostic(`turns ${turns.length}, drift ${drift.toFixed(1)} ms, worst offset ${Math.max(...off.map(Math.abs)).toFixed(1)} ms`);
  assert.ok(Math.abs(drift) < 30, `drift over 3 s was ${drift.toFixed(1)} ms`);
  assert.ok(off.every((x) => Math.abs(x - median(off)) < 80), 'no turn far off the grid');
});

test('pause stops the turns and anyone can lift it', async (t) => {
  const s = await relay(t);
  const [a, b] = await match(s);
  await until(() => a.turns.length >= 3);
  b.send({ t: 'pause', on: true });
  assert.deepEqual(await a.take('paused'), { t: 'paused', on: true, by: 1 });
  assert.deepEqual(await b.take('paused'), { t: 'paused', on: true, by: 1 });
  const na = a.turns.length, nb = b.turns.length;
  b.send({ t: 'cmd', c: '7,7' });                         // given during the pause: runs after it
  await sleep(450);
  assert.equal(a.turns.length, na, 'no turns while paused');
  assert.equal(b.turns.length, nb);

  a.send({ t: 'pause', on: false });
  assert.deepEqual(await b.take('paused'), { t: 'paused', on: false, by: 0 });
  await until(() => a.turns.length >= na + 5 && b.turns.length >= na + 5, 3000, 'turns after the pause');
  assert.ok(consecutive(a.turns), 'numbering goes on without a gap');
  const got = cmdsOf(a.turns).filter((g) => g[2] === '7,7');
  assert.equal(got.length, 1);
  assert.ok(got[0][0] >= na, 'the paused command ran after the pause');
});

test('hashes: equal ones pass, different ones stop the match with a desync', async (t) => {
  const s = await relay(t);
  const [a, b] = await match(s);
  await until(() => a.turns.length >= 11 && b.turns.length >= 11);
  a.send({ t: 'hash', tick: 30, h: 'c0ffee' });
  b.send({ t: 'hash', tick: 30, h: 'c0ffee' });
  await until(() => a.turns.length >= 21 && b.turns.length >= 21, 3000, 'turns going on after equal hashes');
  assert.equal(a.inbox.filter((m) => m.t === 'desync').length, 0);

  a.send({ t: 'hash', tick: 60, h: 'aaaa' });
  await sleep(150);
  assert.equal(a.inbox.filter((m) => m.t === 'desync').length, 0, 'nothing is compared until everyone reported');
  b.send({ t: 'hash', tick: 60, h: 'bbbb' });
  const want = { t: 'desync', tick: 60, hashes: { 0: 'aaaa', 1: 'bbbb' } };
  assert.deepEqual(await a.take('desync'), want);
  assert.deepEqual(await b.take('desync'), want);
  assert.equal((await a.take('end')).reason, 'desync');
  const n = a.turns.length;
  await sleep(350);
  assert.equal(a.turns.length, n, 'the clock stopped');
});

test('hash comparison ignores a missing player', async (t) => {
  const s = await relay(t);
  const [a, b, c] = await match(s, 3);
  await until(() => a.turns.length >= 11);
  // a and b disagree, c has not reported: nothing yet. c drops: the row is compared without it.
  a.send({ t: 'hash', tick: 30, h: 'one' });
  b.send({ t: 'hash', tick: 30, h: 'one' });
  await sleep(150);
  assert.equal(a.inbox.filter((m) => m.t === 'desync').length, 0);
  await c.close();
  await until(() => a.inbox.some((m) => m.t === 'players' && m.players[2].here === false), 3000, 'c marked as gone');
  await until(() => a.turns.length >= 21);
  assert.equal(a.inbox.filter((m) => m.t === 'desync').length, 0, 'equal hashes of the two who stayed pass');
  a.send({ t: 'hash', tick: 60, h: 'one' });
  b.send({ t: 'hash', tick: 60, h: 'two' });
  assert.deepEqual((await a.take('desync')).hashes, { 0: 'one', 1: 'two' });
});

test('disconnect, then rejoin with catch-up', async (t) => {
  const s = await relay(t);
  const [a, b] = await match(s);
  await a.nextTurn();
  a.send({ t: 'cmd', c: '1,1' });
  b.send({ t: 'cmd', c: '2,2' });
  await until(() => cmdsOf(b.turns).length === 2, 3000, 'both commands');
  await b.close();
  const gone = await until(() => a.inbox.find((m) => m.t === 'players' && m.players[1].here === false), 3000, 'b marked as gone');
  assert.equal(gone.players[0].here, true);
  a.send({ t: 'cmd', c: '3,3' });                         // the match goes on without b
  await until(() => cmdsOf(a.turns).length === 3);
  a.inbox.length = 0;

  // A wrong key does not get the seat.
  const x = await client(s);
  x.send({ t: 'rejoin', code: a.room.code, id: 1, key: 'not-the-key' });
  assert.equal((await x.take('error')).code, 'no-room');

  const b2 = await client(s);
  b2.send({ t: 'rejoin', code: a.room.code, id: 1, key: b.room.key });
  const r = await b2.take('resume');
  assert.equal(r.fromTurn, 0);
  assert.equal(r.you, 1);
  assert.equal(r.seed, a.started.seed);
  assert.ok(r.turn >= b.turns.length);
  assert.ok((await a.take('players')).players[1].here, 'the others see b back');

  await until(() => b2.turns.length >= r.turn + 5, 4000, 'catch-up and live turns');
  await until(() => a.turns.length >= b2.turns.length);
  assert.ok(consecutive(b2.turns), 'every turn from the start, in order');
  assert.deepEqual(b2.turns, a.turns.slice(0, b2.turns.length));
  assert.deepEqual(cmdsOf(b2.turns).map((g) => g[2]).sort(), ['1,1', '2,2', '3,3']);

  // A second rejoin replaces the socket; 'from' skips the turns the client already has.
  const b3 = await client(s);
  b3.send({ t: 'rejoin', code: a.room.code, id: 1, key: b.room.key, from: 5 });
  assert.equal((await b3.take('resume')).fromTurn, 5);
  assert.equal((await b2.closed).code, 4000);
  await until(() => b3.turns.length >= 3);
  assert.ok(consecutive(b3.turns, 5));
});

test('a long catch-up arrives whole and in order', async (t) => {
  const s = await relay(t, { turnMs: 2 });                 // a fast clock to build a long log quickly
  const [a, b] = await match(s);
  for (let i = 0; i < 30; i++) { a.send({ t: 'cmd', c: `9,${i}` }); await sleep(5); }
  await b.close();
  await until(() => a.turns.length >= 1500, 8000, '1500 turns');
  const b2 = await client(s);
  b2.send({ t: 'rejoin', code: a.room.code, id: 1, key: b.room.key });
  const r = await b2.take('resume');
  assert.ok(r.turn >= 1500);
  await until(() => b2.turns.length >= r.turn + 20, 8000, 'the whole log');
  assert.ok(consecutive(b2.turns));
  await until(() => a.turns.length >= b2.turns.length);
  assert.deepEqual(cmdsOf(b2.turns), cmdsOf(a.turns.slice(0, b2.turns.length)));
  assert.equal(cmdsOf(b2.turns).length, 30);
});

test('the seat and the room expire', async (t) => {
  const s = await relay(t, { rejoinMs: 150, emptyMs: 150 });
  const [a, b] = await match(s);
  // The host drops and does not come back: the seat goes and the other player becomes host.
  await a.close();
  const p = await until(() => b.inbox.find((m) => m.t === 'players' && m.host === 1), 3000, 'the host passing on');
  assert.equal(p.players[0].here, false);
  const a2 = await client(s);
  a2.send({ t: 'rejoin', code: a.room.code, id: 0, key: a.room.key });
  assert.equal((await a2.take('error')).code, 'no-room');
  // Nobody connected: the room is deleted.
  await b.close();
  await until(() => s.relay.stats().rooms === 0, 3000, 'the room being deleted');
  a2.send({ t: 'rejoin', code: a.room.code, id: 1, key: b.room.key });
  assert.equal((await a2.take('error')).code, 'no-room');
  const health = await (await fetch(`http://127.0.0.1:${s.port}/health`)).json();
  assert.equal(health.ok, true);
  assert.equal(health.rooms, 0);
});

test('leave in a match gives the seat up', async (t) => {
  const s = await relay(t);
  const [a, b] = await match(s);
  b.send({ t: 'leave' });
  await b.take('left');
  await until(() => a.inbox.find((m) => m.t === 'players' && m.players[1].here === false));
  b.send({ t: 'rejoin', code: a.room.code, id: 1, key: b.room.key });
  assert.equal((await b.take('error')).code, 'no-room');
  const n = a.turns.length;
  await until(() => a.turns.length >= n + 3, 3000, 'the match going on');
});

test('command rate limit: 40 a second, the rest dropped and counted', async (t) => {
  const s = await relay(t);
  const [a] = await match(s, 1);
  await a.nextTurn();
  for (let i = 0; i < 100; i++) a.send({ t: 'cmd', c: `5,${i}` });
  await sleep(450);
  const got = cmdsOf(a.turns);
  assert.ok(got.length >= 40 && got.length <= 45, `${got.length} of 100 commands passed`);
  assert.deepEqual(got.slice(0, 40).map((g) => g[2]), Array.from({ length: 40 }, (_, i) => `5,${i}`));

  // The log, on request, to the host: what ran and how much was dropped.
  a.send({ t: 'getlog' });
  const log = await a.take('log');
  assert.equal(log.part, 0);
  assert.equal(log.parts, 1);
  assert.equal(log.seed, a.started.seed);
  assert.deepEqual(log.cmds, got);
  assert.equal(log.dropped[0], 100 - got.length);

  // A second later the bucket is full again.
  await sleep(1000);
  a.send({ t: 'cmd', c: '6,6' });
  await until(() => cmdsOf(a.turns).some((g) => g[2] === '6,6'), 2000, 'a command after the limit');
});

test('bad commands are refused', async (t) => {
  const s = await relay(t);
  const [a] = await match(s, 1);
  a.send({ t: 'cmd', c: '1; drop table' });
  assert.equal((await a.take('error')).code, 'bad');
  a.send({ t: 'cmd', c: '1,'.repeat(101) });                // 202 characters
  assert.equal((await a.take('error')).code, 'bad');
  a.send({ t: 'cmd', c: '1,'.repeat(100) });                // 200: the longest allowed
  await until(() => cmdsOf(a.turns).length === 1, 2000, 'the 200-character command');
});

test('rematch returns everyone still connected to the lobby', async (t) => {
  const s = await relay(t);
  const [a, b, c] = await match(s, 3);
  await until(() => a.turns.length >= 3);
  b.send({ t: 'rematch' });
  assert.equal((await b.take('error')).code, 'state');       // host only
  await c.close();
  await until(() => a.inbox.find((m) => m.t === 'players' && m.players[2].here === false));

  a.send({ t: 'rematch' });
  const ra = await a.take('room'), rb = await b.take('room');
  assert.equal(ra.code, a.room.code);
  assert.equal(ra.you, 0);
  assert.equal(rb.you, 1);
  assert.equal(rb.key, b.room.key);
  assert.deepEqual(ra.players, [{ id: 0, name: 'Ann', ready: true, here: true }, { id: 1, name: 'P1', ready: false, here: true }]);
  const n = a.turns.length;
  await sleep(300);
  assert.equal(a.turns.length, n, 'no turns in the lobby');

  // And the next match starts clean.
  a.turns.length = 0; b.turns.length = 0;
  a.send({ t: 'start' });
  assert.equal((await a.take('error')).code, 'not-ready');
  b.send({ t: 'ready', on: true });
  await until(() => a.inbox.some((m) => m.t === 'players' && m.players.every((p) => p.ready)));
  a.send({ t: 'start' });
  const again = await b.take('start');
  assert.equal(again.players.length, 2);
  await until(() => b.turns.length >= 3);
  assert.ok(consecutive(b.turns), 'turns start at 0 again');
});

test('a match is cut at its time limit', async (t) => {
  const s = await relay(t, { matchMaxMs: 300 });
  const [a] = await match(s, 1);
  const e = await a.take('end', 2000);
  assert.equal(e.reason, 'time');
  const n = a.turns.length;
  assert.ok(n >= 2 && n <= 5, `${n} turns in 300 ms`);
  await sleep(250);
  assert.equal(a.turns.length, n);
});

test('a full command log ends the match', async (t) => {
  const s = await relay(t, { maxLogCmds: 5 });
  const [a, b] = await match(s);
  for (let i = 0; i < 6; i++) a.send({ t: 'cmd', c: `4,${i}` });
  assert.equal((await b.take('end')).reason, 'log');
  a.send({ t: 'getlog' });
  const log = await a.take('log');
  assert.equal(log.ended, 'log');
  assert.deepEqual(log.cmds, cmdsOf(a.turns), 'the log holds what went out in turns, nothing else');
  const n = a.turns.length;
  await sleep(250);
  assert.equal(a.turns.length, n);
});

// ---------------------------------------------------------------- hostile input

test('an oversized frame closes the connection', async (t) => {
  const s = await relay(t);
  const a = await client(s);
  a.send(JSON.stringify({ t: 'ping', at: 1, pad: 'x'.repeat(16000) }));   // under 16 KB: fine
  assert.equal((await a.take('pong')).at, 1);
  a.send('x'.repeat(16 * 1024 + 1));
  assert.equal((await a.closed).code, 1009);
});

test('bad JSON and unknown types get an error; three close the connection', async (t) => {
  const s = await relay(t);
  const a = await client(s);
  a.send('{nope');
  assert.deepEqual(await a.take('error'), { t: 'error', code: 'bad', text: 'not JSON' });
  a.send({ t: 'dance' });
  assert.equal((await a.take('error')).code, 'bad');
  a.send({ t: 'list' });                                    // still served after two strikes
  assert.deepEqual((await a.take('rooms')).rooms, []);
  a.send('[1,2,3]');
  assert.equal((await a.take('error')).code, 'bad');
  assert.equal((await a.closed).code, 1008);

  // Prototype names are not message types.
  const b = await client(s);
  b.send({ t: 'constructor' });
  assert.equal((await b.take('error')).code, 'bad');
  b.send({ t: 'host', name: 5, build: 'b1' });
  assert.equal((await b.take('error')).code, 'bad');
});

test('wrong room codes are counted per address', async (t) => {
  const s = await relay(t, { maxMisses: 3 });
  const a = await client(s);
  for (let i = 0; i < 3; i++) {
    a.send({ t: 'join', code: 'QQQQ', name: 'Bob', build: 'b1' });
    assert.equal((await a.take('error')).code, 'no-room');
  }
  a.send({ t: 'join', code: 'QQQQ', name: 'Bob', build: 'b1' });
  assert.equal((await a.take('error')).code, 'limit');
  assert.equal((await a.closed).code, 1008);
});

test('eight connections per address', async (t) => {
  const s = await relay(t);
  const cs = [];
  for (let i = 0; i < 8; i++) cs.push(await client(s));
  await assert.rejects(client(s));
  const r = await raw(s);
  assert.equal(r.status, 429);
  await cs[0].close();
  await until(() => s.relay.stats().connections === 7);
  assert.ok(await client(s));
});

test('the room limit', async (t) => {
  const s = await relay(t, { maxRooms: 2, maxPerAddr: 20 });
  await host(s); await host(s);
  const c = await client(s);
  c.send({ t: 'host', name: 'Cy', build: 'b1' });
  assert.equal((await c.take('error')).code, 'limit');
});

test('origin check on the upgrade', async (t) => {
  const s = await relay(t);
  assert.equal((await raw(s, { headers: { Origin: 'https://evil.example' } })).status, 403);
  assert.equal((await raw(s, { headers: { Origin: 'http://localhost.evil.example' } })).status, 403);
  assert.equal((await raw(s, { headers: { Origin: 'http://localhost:8080' } })).status, 101);
  assert.equal((await raw(s, { headers: { Origin: 'http://127.0.0.1:5173' } })).status, 101);
  assert.equal((await raw(s, { path: '/other' })).status, 404);

  const live = await relay(t, { origins: 'https://horde.example, https://www.horde.example/' });
  assert.equal((await raw(live, { headers: { Origin: 'https://horde.example' } })).status, 101);
  assert.equal((await raw(live, { headers: { Origin: 'https://www.horde.example' } })).status, 101);
  assert.equal((await raw(live, { headers: { Origin: 'http://localhost:8080' } })).status, 403);
});

// ---------------------------------------------------------------- frames (ws.mjs)

test('handshake, fragments, ping and close at frame level', async (t) => {
  const s = await relay(t);
  const r = await raw(s);
  assert.equal(r.status, 101);
  assert.match(r.head, new RegExp('sec-websocket-accept: ' + acceptKey(r.key).replace(/[+/=]/g, '\\$&'), 'i'));
  assert.doesNotMatch(r.head, /sec-websocket-extensions/i);

  // One message in three pieces, with a ping in the middle.
  r.frame(0x1, '{"t":"pi', { fin: false });
  r.frame(0x9, 'hello');
  r.frame(0x0, 'ng","at"', { fin: false });
  r.frame(0x0, ':7}');
  await until(() => r.text().length === 1 && r.frames.some((f) => f.op === 0xA), 2000, 'pong frame and pong message');
  assert.deepEqual(r.text()[0], { t: 'pong', at: 7 });
  assert.equal(r.frames.find((f) => f.op === 0xA).data.toString(), 'hello');
  assert.ok(r.frames.every((f) => !f.masked), 'server frames are not masked');

  // Close: the code comes back and the socket ends.
  r.frame(0x8, Buffer.from([0x03, 0xe8]));
  await until(() => r.gone, 2000, 'the socket closing');
  assert.equal(r.closeCode(), 1000);
});

test('frames that break the rules close the connection', async (t) => {
  const s = await relay(t);
  const cases = [
    ['unmasked', (r) => r.frame(0x1, '{"t":"list"}', { mask: false }), 1002],
    ['binary', (r) => r.frame(0x2, 'abc'), 1003],
    ['too long, announced', (r) => r.frame(0x1, 'only the header matters', { announce: 20000 }), 1009],
    ['too long in pieces', (r) => { r.frame(0x1, 'x'.repeat(9000), { fin: false }); r.frame(0x0, 'x'.repeat(9000)); }, 1009],
    ['continuation without a start', (r) => r.frame(0x0, 'abc'), 1002],
    ['not UTF-8', (r) => r.frame(0x1, Buffer.from([0xff, 0xfe, 0xfd])), 1007],
    ['fragmented ping', (r) => r.frame(0x9, 'x', { fin: false }), 1002],
  ];
  for (const [name, send, code] of cases) {
    const r = await raw(s);
    send(r);
    await until(() => r.gone, 3000, `${name}: the socket closing`);
    assert.equal(r.closeCode(), code, name);
  }
  assert.equal(s.relay.stats().connections, 0);
});

test('a silent connection is pinged, then closed; one that answers stays', async (t) => {
  const s = await relay(t, { idleMs: 150 });
  const quiet = await raw(s);                               // never answers the ping
  const alive = await client(s);                            // the WebSocket client answers pings itself
  await until(() => quiet.frames.some((f) => f.op === 0x9), 1000, 'a ping');
  assert.equal(quiet.gone, false);
  await until(() => quiet.gone, 1000, 'the silent socket closing');
  assert.equal(quiet.closeCode(), 4001);
  await sleep(300);
  assert.equal(alive.ws.readyState, WebSocket.OPEN);
  alive.send({ t: 'ping', at: 1 });
  assert.equal((await alive.take('pong')).at, 1);
});

test('a flood of messages closes the connection', async (t) => {
  const s = await relay(t, { msgBurst: 50, msgsPerSec: 10 });
  const a = await client(s);
  for (let i = 0; i < 120; i++) a.send({ t: 'ping', at: i });
  assert.equal((await a.closed).code, 1008);
  assert.ok(a.inbox.filter((m) => m.t === 'pong').length <= 52);
});

test('pings from a client that never reads do not pile up pongs without bound', async (t) => {
  // The frame limit is lifted so the test is quick; at the real 100 a second the pile only grows slower.
  const s = await relay(t, { msgsPerSec: 1e9, msgBurst: 1e9, maxBuffered: 256 * 1024 });
  const r = await raw(s);
  r.sock.pause();                                           // never reads what the relay answers
  r.sock.on('error', () => {});
  // Masked pings with 125 bytes each (mask key zero), about a megabyte a write.
  const ping = Buffer.concat([Buffer.from([0x89, 0x80 | 125, 0, 0, 0, 0]), Buffer.alloc(125, 0x61)]);
  const chunk = Buffer.concat(Array(8000).fill(ping));
  let sent = 0;
  while (s.relay.stats().connections > 0 && sent < 60 && !r.sock.destroyed) { r.sock.write(chunk); sent++; await sleep(20); }
  assert.equal(s.relay.stats().connections, 0, `still connected after ${sent} MB of pings`);
});

test('pause: a player who keeps pausing is slowed down, and anyone can still lift it', async (t) => {
  const s = await relay(t, { pausesPerMin: 120 });           // one more pause every half second, two at once
  const [a, b] = await match(s, 2);
  const pauseBy = async (c, id) => { c.send({ t: 'pause', on: true }); assert.deepEqual(await a.take('paused'), { t: 'paused', on: true, by: id }); };
  const lift = async () => { a.send({ t: 'pause', on: false }); assert.deepEqual(await a.take('paused'), { t: 'paused', on: false, by: 0 }); };
  await pauseBy(b, 1); await lift();
  await pauseBy(b, 1); await lift();
  // The third in a row is refused: the clock keeps running and nobody is told it stopped.
  b.send({ t: 'pause', on: true });
  const e = await b.take('error');
  assert.equal(e.code, 'limit');
  const n = a.turns.length;
  await until(() => a.turns.length >= n + 3, 2000, 'turns going on');
  assert.equal(a.inbox.filter((m) => m.t === 'paused').length, 0);
  // The other player's own pauses are not used up by it, and after a while the first may pause again.
  await pauseBy(a, 0); await lift();
  await sleep(600);
  await pauseBy(b, 1);
  b.send({ t: 'pause', on: false });                        // lifting is never limited
  assert.equal((await a.take('paused')).on, false);
});

// ---------------------------------------------------------------- mounting

test('attach() on another http server, with the options the main server passes', async (t) => {
  const server = http.createServer((req, res) => res.end('page'));
  const relay = attach(server, { origins: ['https://horde.example'], trustProxy: true, env: {}, log() {}, now: Date.now });
  await new Promise((ok) => server.listen(0, '127.0.0.1', ok));
  const socks = [];
  t.after(async () => {
    for (const r of socks) r.sock.destroy();
    relay.close();
    server.closeAllConnections();
    await new Promise((ok) => server.close(ok));
  });
  const s = { port: server.address().port };
  assert.equal(await (await fetch(`http://127.0.0.1:${s.port}/`)).text(), 'page');   // plain requests are not touched
  assert.equal((await raw(s, { headers: { Origin: 'http://localhost:1' } })).status, 403);
  assert.equal((await raw(s, { path: '/api/x' })).status, 404);

  // Behind a trusted proxy the limit counts on the address the proxy saw (the last one in the header),
  // not on what the client wrote in front of it.
  const open = async (xff) => { const r = await raw(s, { headers: { Origin: 'https://horde.example', 'X-Forwarded-For': xff } }); socks.push(r); return r.status; };
  for (let i = 0; i < 8; i++) assert.equal(await open(`9.9.9.${i}, 10.0.0.1`), 101);
  assert.equal(await open('7.7.7.7, 10.0.0.1'), 429);
  assert.equal(await open('10.0.0.2'), 101);
  // IPv6 counts by its /64.
  for (let i = 0; i < 8; i++) assert.equal(await open(`2001:db8:1:2::${i + 1}`), 101);
  assert.equal(await open('2001:db8:1:2:aaaa::1'), 429);
  assert.equal(await open('2001:db8:1:3::1'), 101);

  // And the protocol works through it.
  const r = socks.at(-1);
  r.frame(0x1, JSON.stringify({ t: 'host', name: 'Ann', build: 'b1', open: true }));
  await until(() => r.text().length === 1, 2000, 'the room reply');
  assert.equal(r.text()[0].t, 'room');
});

test('relay.mjs runs alone', async (t) => {
  const file = fileURLToPath(new URL('../relay.mjs', import.meta.url));
  const child = spawn(process.execPath, [file], { env: { ...process.env, HORDE_RELAY_PORT: '0' }, stdio: ['ignore', 'pipe', 'inherit'] });
  t.after(() => child.kill());
  let out = '';
  child.stdout.on('data', (d) => { out += d; });
  const port = Number((await until(() => out.match(/:(\d+)\/relay/), 5000, 'the start line'))[1]);
  assert.deepEqual(await (await fetch(`http://127.0.0.1:${port}/health`)).json(), { ok: true, rooms: 0, connections: 0 });
  const a = await host({ port });
  assert.match(a.room.code, /^[A-HJ-NP-Z]{4}$/);
  await a.close();
});
