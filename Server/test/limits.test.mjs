// Abuse: ticket limits, bans, bad input, oversized bodies, rate limits. All over real HTTP.

import test from 'node:test';
import assert from 'node:assert/strict';
import { request } from 'node:http';
import { startServer, newPlayer, newAddress, newDevice, call, base58Encode, BUILD } from '../testkit/helpers.mjs';
import { simulate } from '../testkit/fakegame/sim.mjs';

async function server(t, opts) {
  const srv = await startServer(opts);
  t.after(() => srv.close());
  return srv;
}

test('ticket limit: 10 a day per device on one network, whatever the session or address', async t => {
  const srv = await server(t);
  const device = newDevice();
  for (let i = 0; i < 10; i++) {
    const p = newPlayer(srv, { device, ip: `10.99.0.${i + 1}` });      // a new session and address each time
    assert.equal((await p.ticket()).status, 200, 'ticket ' + (i + 1));
  }
  const p = newPlayer(srv, { device, ip: '10.99.0.200' });
  const r = await p.ticket();
  assert.equal(r.status, 429);
  assert.equal(r.json.reason, 'device_limit');
  assert.ok(Number(r.headers.get('retry-after')) > 0);
  assert.equal(p.cookie, '');                                          // refused: no session made

  // Another device on that network is not affected, nor is that device string sent from another network
  // (the page computes it, so it may be somebody else's phone of the same make, or somebody pretending).
  assert.equal((await newPlayer(srv, { ip: '10.99.0.1' }).ticket()).status, 200);
  assert.equal((await newPlayer(srv, { device, ip: '10.98.0.1' }).ticket()).status, 200);
  // The limit lifts the next UTC day.
  srv.clock.advance(12 * 3600 * 1000 + 1);
  assert.equal((await p.ticket()).status, 200);
});

// The hourly limit per network (new sessions tightly, known ones widely, IPv6 by /56) is in review.test.mjs.

test('ticket limit: 10 a day per session; asking again gives up the ticket in hand', async t => {
  const srv = await server(t);
  const p = newPlayer(srv);
  const first = (await p.ticket()).json;
  let last = first;
  for (let i = 1; i < 10; i++) {
    p.device = newDevice(); p.ip = `10.${i}.0.1`;                       // same cookie, everything else new
    const r = await p.ticket();
    assert.equal(r.status, 200, 'ticket ' + (i + 1));
    assert.notEqual(r.json.ticket, first.ticket);
    last = r.json;
  }
  p.device = newDevice(); p.ip = '10.50.0.1';
  const r = await p.ticket();
  assert.equal(r.status, 429);
  assert.equal(r.json.reason, 'session_limit');

  // Only the newest ticket is alive.
  srv.clock.advance(60000);
  const old = await p.call('POST', '/api/ranked/wave', { ticket: first.ticket, wave: 1, tick: 150, hash: 'aa', score: 300 });
  assert.equal(old.status, 403);
  assert.equal(old.json.reason, 'ticket_abandoned');
  assert.deepEqual((await p.submit({ ticket: first.ticket, wave: 1, tick: 100, score: 5, hash: 'aa', log: '' })).json, { status: 'rejected', reason: 'ticket_abandoned' });
  assert.equal((await p.call('POST', '/api/ranked/wave', { ticket: last.ticket, wave: 1, tick: 150, hash: 'aa', score: 300 })).status, 200);
});

test('a session cookie the server did not issue is not a session', async t => {
  const srv = await server(t);
  const p = newPlayer(srv);
  p.cookie = 'horde_sid=' + 'a'.repeat(32);
  const r = await p.ticket();
  assert.equal(r.status, 200);
  assert.notEqual(p.cookie, 'horde_sid=' + 'a'.repeat(32));            // a fresh one was set
  assert.equal(srv.store.countRows('sessions'), 1);
});

test('banned device, network and address are refused with a plain reason', async t => {
  const srv = await server(t);
  const cheat = newPlayer(srv, { ip: '198.51.100.7' });
  const run = await cheat.playRun(1);
  const sub = await cheat.submit({ ...run.claim, score: 50000 });
  assert.equal(sub.json.status, 'pending');
  assert.equal((await call(srv, 'GET', '/api/leaderboard')).json.pending.length, 1);

  // Ban by run: its device and its network, and the run leaves the list.
  const ban = await call(srv, 'POST', '/api/admin/ban', { run: sub.json.run, reason: 'memory editor' }, srv.admin);
  assert.deepEqual(ban.json, { ok: true, banned: ['device', 'network'], removed: sub.json.run });
  assert.deepEqual((await call(srv, 'GET', '/api/leaderboard')).json.pending, []);
  assert.equal((await call(srv, 'POST', '/api/verify/next', undefined, srv.verifier)).status, 204);    // nothing left to replay

  // The same device from another network, with a new session and address.
  const sameDevice = await newPlayer(srv, { device: cheat.device, ip: '192.0.2.1' }).ticket();
  assert.equal(sameDevice.status, 403);
  assert.deepEqual(sameDevice.json, { ok: false, reason: 'banned', kind: 'device', message: 'This device is banned from ranked play.' });
  // Another device on the banned network.
  const sameNet = await newPlayer(srv, { ip: '198.51.100.200' }).ticket();
  assert.equal(sameNet.status, 403);
  assert.equal(sameNet.json.kind, 'network');
  // Somebody else entirely is untouched, even using the cheat's address: an address alone was not banned.
  assert.equal((await newPlayer(srv, { address: cheat.address, ip: '192.0.2.2' }).ticket()).status, 200);

  // Ban an address by value.
  const addr = newAddress();
  assert.equal((await call(srv, 'POST', '/api/admin/ban', { kind: 'address', value: addr, reason: 'asked to be removed' }, srv.admin)).status, 200);
  const byAddr = await newPlayer(srv, { address: addr, ip: '192.0.2.3' }).ticket();
  assert.equal(byAddr.status, 403);
  assert.equal(byAddr.json.kind, 'address');

  // Banning by run a second time, from another network: that one is shut out as well.
  const late = newPlayer(srv, { ip: '192.0.2.50' });
  const lateRun = await late.playRun(1);
  const lateSub = await late.submit(lateRun.claim);
  await call(srv, 'POST', '/api/admin/ban', { run: lateSub.json.run, reason: 'x' }, srv.admin);
  assert.equal((await late.ticket()).status, 403);

  assert.equal((await call(srv, 'POST', '/api/admin/ban', { kind: 'device', value: 'not-a-hash', reason: 'x' }, srv.admin)).status, 400);
  assert.equal((await call(srv, 'POST', '/api/admin/ban', { kind: 'planet', value: 'earth' }, srv.admin)).status, 400);
});

test('a ban between ticket and submit rejects the submit', async t => {
  const srv = await server(t);
  const p = newPlayer(srv, { ip: '198.51.100.7' });
  const first = await p.playRun(1);
  const sub = await p.submit(first.claim);
  // The player starts another run on a second browser profile of the same machine, then gets banned.
  const q = newPlayer(srv, { device: p.device, ip: '198.51.100.7' });
  const second = await q.playRun(1);
  await call(srv, 'POST', '/api/admin/ban', { run: sub.json.run, reason: 'x' }, srv.admin);
  assert.deepEqual((await q.submit(second.claim)).json, { status: 'rejected', reason: 'banned' });
});

test('bad address and bad device are refused before any ticket', async t => {
  const srv = await server(t);
  const good = newAddress();
  const bad = [
    '', 'abc', good.slice(0, 20),                       // too short
    good.slice(0, -1) + '0', good.slice(0, -1) + 'O', good.slice(0, -1) + 'I', good.slice(0, -1) + 'l',   // not base58
    base58Encode(Buffer.alloc(31, 7)), base58Encode(Buffer.alloc(33, 7)),                                 // 31 and 33 bytes
    good + good, ' ' + good, good + '\n', 12345, null, [good], { address: good },
    '0x' + 'ab'.repeat(20),                              // an Ethereum address
  ];
  for (const address of bad) {
    const r = await call(srv, 'POST', '/api/ranked/ticket', { address, device: newDevice(), build: BUILD });
    assert.equal(r.status, 400, JSON.stringify(address));
    assert.equal(r.json.reason, 'bad_address');
    assert.equal(r.headers.getSetCookie().length, 0);
  }
  // Real ones: the system program (32 zero bytes) and the wrapped SOL mint.
  for (const address of ['11111111111111111111111111111111', 'So11111111111111111111111111111111111111112'])
    assert.equal((await call(srv, 'POST', '/api/ranked/ticket', { address, device: newDevice(), build: BUILD })).status, 200);

  for (const device of ['short', 'x'.repeat(129), 'has space in it 1234567', 42, null])
    assert.equal((await call(srv, 'POST', '/api/ranked/ticket', { address: good, device, build: BUILD })).json.reason, 'bad_device');
  assert.equal((await call(srv, 'POST', '/api/ranked/ticket', { address: good, device: newDevice(), build: '../x' })).json.reason, 'bad_build');
  assert.equal((await call(srv, 'POST', '/api/ranked/ticket', { address: good, device: newDevice(), build: 'unknown-build' })).json.reason, 'build_not_active');
  assert.equal(srv.store.countRows('tickets'), 2);
});

test('builds: grace lets a run in hand finish and gives no new ticket; retired refuses both', async t => {
  const srv = await server(t);
  const p = newPlayer(srv), q = newPlayer(srv);
  const run = await p.playRun(1), run2 = await q.playRun(1);
  const set = state => call(srv, 'POST', '/api/admin/build', { build: BUILD, state }, srv.admin);

  assert.equal((await set('grace')).status, 200);
  assert.deepEqual((await call(srv, 'GET', '/api/season')).json.builds, []);
  assert.equal((await newPlayer(srv).ticket()).json.reason, 'build_not_active');
  assert.equal((await p.submit(run.claim)).json.status, 'pending');

  // Retired: the run still in hand is refused. (Grace ends by itself after 24 hours; a ticket lives 3.)
  srv.clock.advance(60 * 1000);
  assert.equal((await set('retired')).status, 200);
  assert.deepEqual((await q.submit(run2.claim)).json, { status: 'rejected', reason: 'build_retired' });
});

test('oversized bodies are refused with 413', async t => {
  const srv = await server(t);
  const p = newPlayer(srv);
  const big = await p.call('POST', '/api/ranked/ticket', { address: p.address, device: p.device, build: BUILD, pad: 'x'.repeat(64 * 1024) });
  assert.equal(big.status, 413);
  assert.equal(big.json.reason, 'too_large');
  assert.equal((await p.call('POST', '/api/ranked/wave', { ticket: 'x', pad: 'x'.repeat(70000) })).status, 413);
  assert.equal(srv.store.countRows('tickets'), 0);

  // The submit takes up to 3 MB: a long, well-formed log goes through ...
  const tk = (await p.ticket()).json;
  srv.clock.advance(3600 * 1000);
  const lines = [];
  for (let i = 1; i <= 200000; i++) lines.push(`${i},9,${i % 7}`);
  const log = lines.join('\n');
  assert.ok(log.length > 1.5e6 && log.length < 3 * 1024 * 1024);
  const ok = await p.submit({ ticket: tk.ticket, wave: 1, tick: 200000, score: 10, hash: 'abcd', log });
  assert.equal(ok.status, 200);
  assert.equal(ok.json.status, 'pending');
  // ... the verifier gets it back byte for byte ...
  const job = (await call(srv, 'POST', '/api/verify/next', undefined, srv.verifier)).json;
  assert.equal(job.log, log);
  // ... one line more is one too many ...
  const q = newPlayer(srv);
  const tk2 = (await q.ticket()).json;
  srv.clock.advance(3600 * 1000);
  assert.deepEqual((await q.submit({ ticket: tk2.ticket, wave: 1, tick: 200001, score: 10, hash: 'abcd', log: log + '\n200001,9,0' })).json, { status: 'rejected', reason: 'log_too_long' });
  // ... and more than 3 MB is not read at all.
  const z = newPlayer(srv);
  const tk3 = (await z.ticket()).json;
  const huge = await z.submit({ ticket: tk3.ticket, wave: 1, tick: 5, score: 10, hash: 'abcd', log: '1,1,1\n'.repeat(600000) });
  assert.equal(huge.status, 413);
  assert.equal(srv.store.countRows('runs'), 1);
  // The 413 did not spend the ticket.
  srv.clock.advance(60000);
  assert.equal((await z.submit({ ticket: tk3.ticket, wave: 1, tick: 5, score: 11, hash: 'abcd', log: '' })).json.status, 'pending');
});

test('a body with no declared length is counted as it arrives', async t => {
  const srv = await server(t);
  // Chunked upload, no Content-Length: 70 KB to an endpoint that takes 64 KB.
  const status = await new Promise((ok, fail) => {
    const req = request({ host: '127.0.0.1', port: srv.port, path: '/api/ranked/ticket', method: 'POST', headers: { 'Content-Type': 'application/json', 'Transfer-Encoding': 'chunked' } },
      res => { res.resume(); res.on('end', () => ok(res.statusCode)); });
    req.on('error', fail);
    req.write('{"pad":"');
    for (let i = 0; i < 70; i++) req.write('x'.repeat(1024));
    req.end('"}');
  });
  assert.equal(status, 413);
});

test('rate limit: 429 with Retry-After, by device, by session and by network', async t => {
  const srv = await server(t, { rate: undefined });            // the real bucket sizes
  // By device: six ticket requests in a burst from one network, each with a new session.
  const device = newDevice();
  for (let i = 0; i < 6; i++) assert.equal((await newPlayer(srv, { device, ip: `10.77.0.${i + 1}` }).ticket()).status, 200);
  const r = await newPlayer(srv, { device, ip: '10.77.0.99' }).ticket();
  assert.equal(r.status, 429);
  assert.equal(r.json.reason, 'rate_limited');
  assert.ok(Number(r.headers.get('retry-after')) >= 1);
  // The bucket refills with time.
  srv.clock.advance(Number(r.headers.get('retry-after')) * 1000);
  assert.equal((await newPlayer(srv, { device, ip: '10.77.0.100' }).ticket()).status, 200);

  // By session: one cookie, new device and network every time.
  const p = newPlayer(srv, { ip: '10.100.0.1' });
  let codes = [];
  for (let i = 0; i < 8; i++) { p.device = newDevice(); p.ip = `10.${100 + i}.0.1`; codes.push((await p.ticket()).status); }
  assert.deepEqual(codes, [200, 200, 200, 200, 200, 200, 200, 429]);   // the first had no session yet

  // By network: reads from one /24 with no cookie; the bucket is 4 x 60.
  codes = [];
  for (let i = 0; i < 245; i++) codes.push((await call(srv, 'GET', '/api/leaderboard', undefined, { 'X-Forwarded-For': '172.16.5.' + (i % 250 + 1) })).status);
  assert.equal(codes.filter(c => c === 200).length, 240);
  assert.equal(codes.filter(c => c === 429).length, 5);
  assert.equal((await call(srv, 'GET', '/api/leaderboard', undefined, { 'X-Forwarded-For': '172.16.6.1' })).status, 200);

  // The submit and the wave report are limited too.
  const s = newPlayer(srv, { ip: '10.200.0.1' });
  await s.ticket();
  codes = [];
  for (let i = 0; i < 6; i++) codes.push((await s.submit({ ticket: 'x', wave: 1, tick: 1, score: 1, hash: 'a', log: '' })).status);
  assert.deepEqual(codes, [200, 200, 200, 200, 429, 429]);
  codes = [];
  for (let i = 0; i < 32; i++) codes.push((await s.call('POST', '/api/ranked/wave', { ticket: 'x', wave: 1, tick: 1, score: 1, hash: 'a' })).status);
  assert.deepEqual([codes.filter(c => c === 403).length, codes.filter(c => c === 429).length], [30, 2]);
});

test('wrong admin tokens are rate limited per network', async t => {
  const srv = await server(t, { rate: undefined });
  const codes = [];
  for (let i = 0; i < 45; i++) codes.push((await call(srv, 'GET', '/api/admin/flags', undefined, { Authorization: 'Bearer guess-' + i, 'X-Forwarded-For': '10.3.3.3' })).status);
  assert.equal(codes.filter(c => c === 401).length, 40);
  assert.equal(codes.filter(c => c === 429).length, 5);
  // The right token still works from there.
  assert.equal((await call(srv, 'GET', '/api/admin/flags', undefined, { ...srv.admin, 'X-Forwarded-For': '10.3.3.3' })).status, 200);
});

test('the proxy header: the entry the proxy wrote counts, not what the client put in front of it', async t => {
  const srv = await server(t, { limits: { fresh: 3 } });               // three new sessions an hour per network
  // The client sends its own X-Forwarded-For; the one trusted proxy appends the real address.
  for (let i = 0; i < 3; i++) assert.equal((await newPlayer(srv, { ip: `10.${i}.0.1, 203.0.113.9` }).ticket()).status, 200);
  assert.equal((await newPlayer(srv, { ip: '8.8.8.8, 203.0.113.9' }).ticket()).json.reason, 'network_limit');
  assert.equal((await newPlayer(srv, { ip: '203.0.113.9, 198.51.100.1' }).ticket()).status, 200);

  // Two proxies in front: the second entry from the right.
  const two = await server(t, { trustProxy: 2, limits: { fresh: 3 } });
  for (let i = 0; i < 3; i++) assert.equal((await newPlayer(two, { ip: `10.${i}.0.1, 203.0.113.9, 172.16.0.1` }).ticket()).status, 200);
  assert.equal((await newPlayer(two, { ip: '8.8.8.8, 203.0.113.77, 172.16.0.2' }).ticket()).json.reason, 'network_limit');
});

test('the proxy header is ignored unless the server is told to trust it', async t => {
  const srv = await server(t, { trustProxy: false, limits: { fresh: 3 } });
  // Every caller is 127.0.0.1 whatever it claims, so the network's limit covers them all.
  for (let i = 0; i < 3; i++) assert.equal((await newPlayer(srv, { ip: `10.${i}.0.1` }).ticket()).status, 200);
  assert.equal((await newPlayer(srv, { ip: '10.250.0.1' }).ticket()).json.reason, 'network_limit');
});

test('three rejected runs in a season flag the device for the admin; nothing is banned', async t => {
  const srv = await server(t);
  const device = newDevice();
  for (let i = 0; i < 3; i++) {
    const p = newPlayer(srv, { device, ip: `10.${i}.0.1` });          // a new session and network each time
    const run = await p.playRun(1);
    await p.submit({ ...run.claim, score: 90000 + i });
    const next = (await call(srv, 'POST', '/api/verify/next', undefined, srv.verifier)).json;
    const r = simulate(next.seed, next.log);
    const res = await call(srv, 'POST', '/api/verify/result', { run: next.run, ok: r.ok, wave: r.wave, tick: r.tick, score: r.score, hash: r.hash, detail: '' }, srv.verifier);
    assert.equal(res.json.status, 'rejected');
    const flags = (await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags;
    assert.equal(flags.length, i < 2 ? 0 : 1);
  }
  const flags = (await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags;
  assert.equal(flags[0].kind, 'device');
  assert.equal(flags[0].strikes, 3);
  assert.equal(flags[0].banned, false);
  assert.match(flags[0].key, /^[0-9a-f]{64}$/);                        // a keyed hash, not the device string
  assert.notEqual(flags[0].key, device);
  assert.equal((await newPlayer(srv, { device, ip: '10.9.0.1' }).ticket()).status, 200);   // flagged is not banned

  // The admin can ban what the flag names.
  assert.equal((await call(srv, 'POST', '/api/admin/ban', { kind: 'device', value: flags[0].key, reason: 'three fakes' }, srv.admin)).status, 200);
  assert.equal((await newPlayer(srv, { device, ip: '10.10.0.1' }).ticket()).json.reason, 'banned');
  assert.equal((await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags[0].banned, true);
});
