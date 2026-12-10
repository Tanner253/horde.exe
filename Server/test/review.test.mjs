// One test per finding of the review of the ranked API. Each of these failed before its fix.

import test from 'node:test';
import assert from 'node:assert/strict';
import net from 'node:net';
import { startServer, newPlayer, newDevice, call, verifyOnce } from '../testkit/helpers.mjs';
import { simulate, play } from '../testkit/fakegame/sim.mjs';
import { openStore } from '../store.mjs';

async function server(t, opts) {
  const srv = await startServer(opts);
  t.after(() => srv.close());
  return srv;
}
const board = async (srv, q = '') => (await call(srv, 'GET', '/api/leaderboard' + q)).json;
const exported = async (srv, q = '') => (await call(srv, 'GET', '/api/admin/export' + q, undefined, srv.admin)).json;
const next = srv => call(srv, 'POST', '/api/verify/next', undefined, srv.verifier);
const MIN = 60 * 1000, HOUR = 60 * MIN, DAY = 24 * HOUR;

// A claim nobody played: a ticket, twenty minutes of waiting, then a big score with an empty log.
async function fake(srv, opts, score = 100000000) {
  const p = newPlayer(srv, opts);
  const tk = (await p.ticket()).json;
  srv.clock.advance(20 * MIN);
  const sub = await p.submit({ ticket: tk.ticket, wave: 1, tick: 100000, score, hash: 'x', log: '' });
  return { p, sub: sub.json };
}

test('unverified claims do not fill the board, hide verified entries or set the cutoff', async t => {
  const srv = await server(t, { boardSize: 2 });
  const a = newPlayer(srv), b = newPlayer(srv);
  const ra = await a.playRun(1), rb = await b.playRun(0);
  const ida = (await a.submit(ra.claim)).json.run, idb = (await b.submit(rb.claim)).json.run;
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  const low = Math.min(ra.result.score, rb.result.score);

  // Two claims far above both, from two other networks, not replayed yet.
  for (const ip of ['10.7.0.1', '10.8.0.1']) assert.equal((await fake(srv, { ip })).sub.status, 'pending');

  let brd = await board(srv);
  assert.deepEqual(brd.entries.map(e => [e.rank, e.status, e.run]), [[1, 'verified', ida], [2, 'verified', idb]]);
  assert.equal(brd.pending.length, 2);
  assert.ok(brd.pending.every(e => e.score === 100000000 && e.rank === undefined && e.run === undefined));
  assert.equal(brd.cutoff, low);
  assert.equal((await exported(srv)).entries.length, 2);

  // An honest run better than both verified entries is taken, not answered "below".
  const c = newPlayer(srv);
  const rc = await c.playRun(3);
  assert.ok(rc.result.score > Math.max(ra.result.score, rb.result.score));
  const sub = await c.submit(rc.claim);
  assert.equal(sub.json.status, 'pending');
  assert.equal(sub.json.cutoff, low);

  // The verifier works through the queue: the fakes go, the honest run is on the board.
  const done = [];
  for (let i = 0; i < 3; i++) done.push((await verifyOnce(srv, simulate)).answer.status);
  assert.deepEqual(done.sort(), ['rejected', 'rejected', 'verified']);
  brd = await board(srv);
  assert.deepEqual(brd.entries.map(e => e.run), [sub.json.run, ida]);
  assert.deepEqual(brd.pending, []);
  assert.equal(brd.cutoff, ra.result.score);
});

test('a score the claimed tick cannot have earned is refused at once', async t => {
  const srv = await server(t);
  const p = newPlayer(srv);
  const tk = (await p.ticket()).json;
  assert.deepEqual((await p.submit({ ticket: tk.ticket, wave: 0, tick: 0, score: 1000000000000, hash: 'x', log: '' })).json, { status: 'rejected', reason: 'score_too_high' });
  assert.equal(srv.store.countRows('runs'), 0);

  // The same rule on a wave report; a score inside it passes.
  const q = newPlayer(srv);
  const tk2 = (await q.ticket()).json;
  srv.clock.advance(5000);
  const high = await q.call('POST', '/api/ranked/wave', { ticket: tk2.ticket, wave: 1, tick: 150, hash: 'aa', score: 150 * 2000 + 1 });
  assert.equal(high.status, 409);
  assert.equal(high.json.reason, 'score_too_high');
  assert.equal((await q.call('POST', '/api/ranked/wave', { ticket: tk2.ticket, wave: 1, tick: 150, hash: 'aa', score: 150 * 2000 })).status, 200);
  // A run that ended at once with nothing scored is still a run.
  const z = newPlayer(srv);
  const tk3 = (await z.ticket()).json;
  assert.equal((await z.submit({ ticket: tk3.ticket, wave: 0, tick: 0, score: 0, hash: 'x', log: '' })).json.status, 'pending');
});

test('a pending claim under a rival\'s address does not replace the verified entry or leave the export', async t => {
  const srv = await server(t);
  const victim = newPlayer(srv);
  const run = await victim.playRun(2);
  const id = (await victim.submit(run.claim)).json.run;
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');

  const f = await fake(srv, { address: victim.address, ip: '10.9.9.9' });
  assert.equal(f.sub.status, 'pending');
  const brd = await board(srv);
  assert.deepEqual(brd.entries.map(e => [e.rank, e.status, e.score, e.run]), [[1, 'verified', run.result.score, id]]);
  assert.deepEqual(brd.pending.map(e => [e.address, e.score]), [[victim.address.slice(0, 4) + '..' + victim.address.slice(-4), 100000000]]);

  let ex = await exported(srv);
  assert.deepEqual(ex.entries.map(e => [e.rank, e.address, e.run]), [[1, victim.address, id]]);
  assert.equal(ex.final, false);
  assert.deepEqual(ex.unsettled, { pending: [f.sub.run], stuck: [] });

  // Frozen with the fake still pending: the victim is still in the list the owner pays from.
  assert.equal((await call(srv, 'POST', '/api/admin/season/freeze', { season: '2026-12' }, srv.admin)).status, 200);
  const csv = await call(srv, 'GET', '/api/admin/export?format=csv', undefined, srv.admin);
  const lines = csv.text.trim().split('\r\n');
  assert.equal(lines.length, 2);
  assert.ok(lines[1].startsWith('1,' + victim.address + ','));
  assert.equal(csv.headers.get('x-horde-final'), 'false');
  assert.equal(csv.headers.get('x-horde-unsettled'), '1');
});

test('a run the worker cannot judge is parked after three attempts and does not hold the queue', async t => {
  const srv = await server(t);
  const f = await fake(srv, { ip: '10.7.0.1' });                      // submitted first
  const honest = newPlayer(srv);
  const run = await honest.playRun(2);
  const id = (await honest.submit(run.claim)).json.run;

  // A worker that hangs on the fake and judges everything else.
  const handed = [];
  for (let i = 0; i < 12; i++) {
    const r = await next(srv);
    if (r.status === 200) {
      handed.push(r.json.run);
      assert.ok(r.json.budgetMs >= 60000);
      if (r.json.run !== f.sub.run) {
        const s = simulate(r.json.seed, r.json.log);
        await call(srv, 'POST', '/api/verify/result', { run: r.json.run, ok: s.ok, wave: s.wave, tick: s.tick, score: s.score, hash: s.hash }, srv.verifier);
      }
    }
    srv.clock.advance(3 * HOUR);                                       // any claim has run out by then
  }
  assert.deepEqual(handed, [f.sub.run, id, f.sub.run, f.sub.run]);     // tried three times, never ahead of a run not tried yet
  assert.equal(srv.store.run(id).status, 'verified');
  assert.equal(srv.store.run(f.sub.run).status, 'stuck');

  // Parked: off the public board, named to the admin, in the export's unsettled list.
  const brd = await board(srv);
  assert.deepEqual(brd.entries.map(e => e.run), [id]);
  assert.deepEqual(brd.pending, []);
  let flags = (await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags;
  assert.equal(flags.length, 1);
  assert.deepEqual([flags[0].kind, flags[0].run, flags[0].runStatus], ['run', f.sub.run, 'stuck']);
  assert.match(flags[0].reason, /^not judged after 3 attempts/);
  assert.deepEqual((await exported(srv)).unsettled, { pending: [], stuck: [f.sub.run] });
  assert.equal((await next(srv)).status, 204);

  // The admin sends it round again; this time the worker says why it cannot judge, and no strike is given.
  const review = (verdict, r = f.sub.run) => call(srv, 'POST', '/api/admin/review', { run: r, verdict }, srv.admin);
  assert.equal((await review('retry', id)).status, 409);               // only a stuck run
  assert.equal((await review('retry')).status, 200);
  assert.equal(srv.store.run(f.sub.run).status, 'pending');
  const answers = [];
  for (let i = 0; i < 3; i++) {
    assert.equal((await next(srv)).json.run, f.sub.run);
    const r = await call(srv, 'POST', '/api/verify/result', { run: f.sub.run, judged: false, detail: 'the page crashed' }, srv.verifier);
    assert.equal(r.status, 200);
    answers.push(r.json.status);                                       // given back at once: no waiting for the claim to lapse
  }
  assert.deepEqual(answers, ['pending', 'pending', 'stuck']);
  assert.equal(srv.store.run(f.sub.run).detail, 'the page crashed');
  flags = (await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags;
  assert.ok(flags.every(x => x.kind === 'run'), 'not being judged is not a strike');
  assert.match(flags[0].reason, /the page crashed$/);
  assert.equal((await review('remove')).status, 200);
  assert.equal(srv.store.run(f.sub.run).status, 'removed');
  assert.deepEqual((await exported(srv)).unsettled, { pending: [], stuck: [] });
});

test('the queue is served by attempts and in turn across networks, not strictly oldest first', async t => {
  const srv = await server(t);
  // Three claims from one network, then one from another.
  const ids = [];
  for (let i = 0; i < 3; i++) { ids.push((await fake(srv, { ip: '10.7.0.' + (i + 1) })).sub.run); srv.clock.advance(1000); }
  const other = (await fake(srv, { ip: '10.8.0.1' })).sub.run;
  const order = [];
  for (let i = 0; i < 4; i++) order.push((await next(srv)).json.run);
  assert.deepEqual(order, [ids[0], other, ids[1], ids[2]]);
});

test('pending runs are capped per session and per network, at the ticket and at the submit', async t => {
  const srv = await server(t, { limits: { fresh: 1e6, known: 1e6 } });  // the real caps on waiting runs
  // One session: two runs waiting, then no ticket until one is judged.
  const p = newPlayer(srv, { ip: '10.20.0.1' });
  for (let i = 0; i < 2; i++) {
    const run = await p.playRun(1);
    assert.equal((await p.submit(run.claim)).json.status, 'pending');
  }
  const refused = await p.ticket();
  assert.equal(refused.status, 429);
  assert.equal(refused.json.reason, 'pending_limit');
  assert.ok(Number(refused.headers.get('retry-after')) > 0);
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  assert.equal((await p.ticket()).status, 200);

  // One network: tickets taken first, then submitted together. The ninth waiting run is refused.
  const crowd = [];
  for (let i = 0; i < 10; i++) {
    const q = newPlayer(srv, { ip: '10.30.0.' + (i + 1) });
    crowd.push([q, (await q.ticket()).json]);
  }
  srv.clock.advance(20 * MIN);
  const got = [];
  for (const [q, tk] of crowd) got.push((await q.submit({ ticket: tk.ticket, wave: 1, tick: 30000, score: 100000 + got.length, hash: 'x', log: '' })).json);
  assert.deepEqual(got.map(g => g.status), [...Array(8).fill('pending'), 'rejected', 'rejected']);
  assert.equal(got[8].reason, 'pending_limit');
  const late = await newPlayer(srv, { ip: '10.30.0.99' }).ticket();
  assert.equal(late.json.reason, 'pending_limit');
  assert.equal((await newPlayer(srv, { ip: '10.31.0.1' }).ticket()).status, 200);       // the next network is not affected
});

test('the server clock also bounds a run from below: more than the pause allowance is too slow', async t => {
  const srv = await server(t);
  const wave = (p, tk, w) => p.call('POST', '/api/ranked/wave', { ticket: tk.ticket, wave: w.wave, tick: w.tick, hash: w.hash, score: w.score });

  // Five seconds of game time reported 2 h 55 min after the ticket.
  const a = newPlayer(srv);
  const tka = (await a.ticket()).json;
  srv.clock.advance(175 * MIN);
  const slow = await a.call('POST', '/api/ranked/wave', { ticket: tka.ticket, wave: 1, tick: 150, hash: 'aa', score: 300 });
  assert.equal(slow.status, 409);
  assert.equal(slow.json.reason, 'too_slow');

  // The whole ticket spent on a 30 second run, every wave reported in one burst at the end.
  const b = newPlayer(srv);
  const tkb = (await b.ticket()).json;
  const rb = play(tkb.seed, 2);
  srv.clock.advance(179 * MIN);
  for (const w of rb.result.waves) assert.equal((await wave(b, tkb, w)).json.reason, w.wave === 1 ? 'too_slow' : 'wave_order');
  assert.equal((await b.submit({ ticket: tkb.ticket, wave: rb.result.wave, tick: rb.result.tick, score: rb.result.score, hash: rb.result.hash, log: rb.log })).json.status, 'rejected');
  // No wave reports at all, and the final claim late by itself.
  const c = newPlayer(srv);
  const tkc = (await c.ticket()).json;
  const rc = play(tkc.seed, 0);
  srv.clock.advance(15 * MIN);
  assert.deepEqual((await c.submit({ ticket: tkc.ticket, wave: 1, tick: rc.result.waves[0].tick - 1, score: 0, hash: 'x', log: '' })).json, { status: 'rejected', reason: 'too_slow' });
  assert.equal(srv.store.countRows('runs'), 0);

  // Inside the allowance: nine minutes of pause in one wave, then on. Three more minutes later is over it.
  const d = newPlayer(srv);
  const tkd = (await d.ticket()).json;
  const rd = play(tkd.seed, 3);
  let at = 0;
  const reach = async (w, pauseMs) => { srv.clock.advance((w.tick - at) / 30 * 1000 + pauseMs); at = w.tick; return wave(d, tkd, w); };
  assert.equal((await reach(rd.result.waves[0], 0)).status, 200);
  assert.equal((await reach(rd.result.waves[1], 9 * MIN)).status, 200);
  assert.equal((await reach(rd.result.waves[2], 0)).status, 200);
  assert.equal((await reach(rd.result.waves[3], 3 * MIN)).json.reason, 'too_slow');

  // Time saved at 3x in one wave does not pay for a pause in a later one.
  const e = newPlayer(srv);
  const tke = (await e.ticket()).json;
  srv.clock.advance(400 * 1000);                                        // 36,000 ticks at 3x: 20 minutes of game in 400 s
  assert.equal((await e.call('POST', '/api/ranked/wave', { ticket: tke.ticket, wave: 1, tick: 36000, hash: 'aa', score: 300 })).status, 200);
  srv.clock.advance(5000 + 12 * MIN);                                   // 150 ticks later, twelve minutes late
  assert.equal((await e.call('POST', '/api/ranked/wave', { ticket: tke.ticket, wave: 2, tick: 36150, hash: 'bb', score: 600 })).json.reason, 'too_slow');

  // An honest run at 1x and one at 3x both pass.
  const f = newPlayer(srv);
  const rf = await f.playRun(3);
  assert.equal((await f.submit(rf.claim)).json.status, 'pending');
  const g = newPlayer(srv);
  const tkg = (await g.ticket()).json;
  const rg = play(tkg.seed, 3);
  at = 0;
  for (const w of rg.result.waves) { srv.clock.advance((w.tick - at) / 90 * 1000 + 50); at = w.tick; assert.equal((await wave(g, tkg, w)).status, 200); }
  srv.clock.advance((rg.result.tick - at) / 90 * 1000 + 50);
  assert.equal((await g.submit({ ticket: tkg.ticket, wave: rg.result.wave, tick: rg.result.tick, score: rg.result.score, hash: rg.result.hash, log: rg.log })).json.status, 'pending');
});

test('a device string somebody else also sends does not use up this player\'s limits', async t => {
  const srv = await server(t);
  const X = newDevice();
  // The attacker takes the device's ten tickets of the day on its own network ...
  for (let i = 0; i < 10; i++) assert.equal((await newPlayer(srv, { device: X, ip: '99.9.9.9' }).ticket()).status, 200);
  assert.equal((await newPlayer(srv, { device: X, ip: '99.9.9.10' }).ticket()).json.reason, 'device_limit');
  // ... and the player with that same device string elsewhere still plays.
  const victim = newPlayer(srv, { device: X, ip: '10.0.0.1' });
  assert.equal((await victim.ticket()).status, 200);

  // With the real buckets: junk wave reports under that device string do not empty the victim's bucket.
  const real = await server(t, { rate: undefined });
  const v = newPlayer(real, { device: X, ip: '10.0.0.1' });
  const tk = (await v.ticket()).json;
  const a = newPlayer(real, { device: X, ip: '99.9.9.9' });
  const tka = (await a.ticket()).json;
  for (let i = 0; i < 29; i++) assert.equal((await a.call('POST', '/api/ranked/wave', { ticket: tka.ticket, wave: 5, tick: 1, hash: 'x', score: 0 })).json.reason, 'wave_order');
  real.clock.advance(5000);
  assert.equal((await v.call('POST', '/api/ranked/wave', { ticket: tk.ticket, wave: 1, tick: 150, hash: 'aa', score: 300 })).status, 200);
});

test('a flag on a device hash says how many networks its rejected runs came from', async t => {
  const srv = await server(t);
  const X = newDevice();
  for (let i = 0; i < 3; i++) {
    const p = newPlayer(srv, { device: X, ip: `10.${40 + i}.0.1` });
    const run = await p.playRun(1);
    await p.submit({ ...run.claim, score: 90000 + i });
    assert.equal((await verifyOnce(srv, simulate)).answer.status, 'rejected');
  }
  const flags = (await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags;
  assert.deepEqual(flags.map(f => [f.kind, f.strikes, f.networks]), [['device', 3, 3]]);
});

test('the network ticket limit is by the hour and bites on new sessions; a known session draws from a wider one', async t => {
  const srv = await server(t, { limits: undefined });
  // A player who has been here for more than a day and has finished a run.
  const old = newPlayer(srv, { ip: '100.64.7.200' });
  const run = await old.playRun(1);
  assert.equal((await old.submit(run.claim)).json.status, 'pending');
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  srv.clock.advance(25 * HOUR);

  // A cookieless flood from that /24: six tickets, then refused until the hour turns.
  const codes = [];
  let last;
  for (let i = 0; i < 8; i++) { last = await newPlayer(srv, { ip: `100.64.7.${i % 5 + 1}` }).ticket(); codes.push(last.status); }
  assert.deepEqual(codes, [200, 200, 200, 200, 200, 200, 429, 429]);
  assert.equal(last.json.reason, 'network_limit');
  assert.ok(last.json.retryAfter > 0 && last.json.retryAfter <= 3600);

  assert.equal((await old.ticket()).status, 200);                        // the known session is not caught by it
  assert.equal((await newPlayer(srv, { ip: '100.64.8.1' }).ticket()).status, 200);
  srv.clock.advance(HOUR);
  assert.equal((await newPlayer(srv, { ip: '100.64.7.9' }).ticket()).status, 200);

  // IPv6 counts by /56, not /48.
  for (let i = 0; i < 6; i++) assert.equal((await newPlayer(srv, { ip: `2001:db8:1:ab0${i}::1` }).ticket()).status, 200);
  assert.equal((await newPlayer(srv, { ip: '2001:db8:1:abff::2' }).ticket()).json.reason, 'network_limit');
  assert.equal((await newPlayer(srv, { ip: '2001:db8:1:ac00::1' }).ticket()).status, 200);
});

test('freeze: the export says whether the list is final and names the runs still waiting', async t => {
  const srv = await server(t);
  const a = newPlayer(srv), b = newPlayer(srv);
  const ra = await a.playRun(0);
  const ida = (await a.submit(ra.claim)).json.run;
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  const rb = await b.playRun(3);
  const idb = (await b.submit(rb.claim)).json.run;

  let ex = await exported(srv);
  assert.equal(ex.final, false);                                         // open, and one run waiting
  await call(srv, 'POST', '/api/admin/season/freeze', { season: '2026-12' }, srv.admin);
  ex = await exported(srv);
  assert.deepEqual([ex.final, ex.unsettled, ex.entries.map(e => e.run)], [false, { pending: [idb], stuck: [] }, [ida]]);

  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  ex = await exported(srv);
  assert.deepEqual([ex.final, ex.unsettled, ex.entries.map(e => e.run)], [true, { pending: [], stuck: [] }, [idb, ida]]);
});

test('seasons: one made by hand wins over the month\'s own, and no season is current outside its dates', async t => {
  const srv = await server(t);
  const season = async () => (await call(srv, 'GET', '/api/season')).json;
  const make = body => call(srv, 'POST', '/api/admin/season', body, srv.admin);
  srv.clock.t = Date.UTC(2027, 0, 3);
  assert.equal((await season()).season.id, '2027-01');                   // the month's own, made by asking

  // (a) A hand-made season with the same start.
  assert.equal((await make({ id: 'launch', name: 'Launch', startsAt: Date.UTC(2027, 0, 1), endsAt: Date.UTC(2027, 0, 15), boardSize: 5 })).status, 200);
  const now = await season();
  assert.deepEqual([now.season.id, now.rules.boardSize], ['launch', 5]);
  assert.equal((await newPlayer(srv).ticket()).json.season, 'launch');
  srv.clock.t = Date.UTC(2027, 0, 16);
  assert.equal((await season()).season.id, '2027-01');                   // after it ended: the month's own again

  // (b) The month's id taken by a season with other dates.
  assert.equal((await make({ id: '2027-02', name: 'Mid February', startsAt: Date.UTC(2027, 1, 10), endsAt: Date.UTC(2027, 1, 20) })).status, 200);
  for (const [dayOfMonth, want] of [[3, '2027-02-auto'], [12, '2027-02'], [25, '2027-02-auto']]) {
    srv.clock.t = Date.UTC(2027, 1, dayOfMonth);
    const s = (await season()).season;
    assert.equal(s.id, want, 'on February ' + dayOfMonth);
    assert.ok(s.startsAt <= srv.clock.t && srv.clock.t < s.endsAt && !s.frozen && !s.ended);
    assert.equal((await newPlayer(srv, { ip: '10.60.0.' + dayOfMonth }).ticket()).json.season, want);
  }
  const over = (await board(srv, '?season=2027-02')).season;
  assert.deepEqual([over.frozen, over.ended], [true, true]);
});

test('a season ends at its end: tickets do not outlive it, and the next month starts empty', async t => {
  const srv = await server(t);
  srv.clock.t = Date.UTC(2026, 11, 31, 23, 50);
  const end = Date.UTC(2027, 0, 1);

  // Ten minutes before midnight: the ticket says it expires at midnight.
  const p = newPlayer(srv);
  const run = await p.playRun(0);                                        // eight seconds of play
  assert.equal(run.ticket.expiresAt, end);
  const sub = await p.submit(run.claim);
  assert.equal(sub.json.status, 'pending');
  assert.equal(srv.store.run(sub.json.run).season, '2026-12');

  // A run still going at midnight is not taken.
  const q = newPlayer(srv);
  const tk = (await q.ticket()).json;
  const rq = play(tk.seed, 0);
  srv.clock.t = end + 10 * MIN;
  assert.equal((await q.call('POST', '/api/ranked/wave', { ticket: tk.ticket, wave: 1, tick: 150, hash: 'aa', score: 300 })).json.reason, 'expired');
  assert.deepEqual((await q.submit({ ticket: tk.ticket, wave: rq.result.wave, tick: rq.result.tick, score: rq.result.score, hash: rq.result.hash, log: rq.log })).json, { status: 'rejected', reason: 'expired' });

  // January: a new season with an empty board; December reads as closed.
  assert.equal((await verifyOnce(srv, simulate)).answer.status, 'verified');
  const jan = await board(srv);
  assert.deepEqual([jan.season.id, jan.season.frozen, jan.season.ended, jan.entries.length], ['2027-01', false, false, 0]);
  const dec = await board(srv, '?season=2026-12');
  assert.deepEqual([dec.season.frozen, dec.season.ended, dec.entries.length], [true, true, 1]);
  assert.equal((await q.ticket()).json.season, '2027-01');
  const ex = await exported(srv, '?season=2026-12');
  assert.equal(ex.final, true);
});

test('housekeeping runs at start: old unused tickets go, a rejected run keeps its row and loses its log', async t => {
  const store = openStore(':memory:');
  t.after(() => store.close());
  const one = await startServer({ store });
  const keep = newPlayer(one), liar = newPlayer(one), idle = newPlayer(one);
  const rk = await keep.playRun(1);
  const idk = (await keep.submit(rk.claim)).json.run;
  assert.equal((await verifyOnce(one, simulate)).answer.status, 'verified');
  const rl = await liar.playRun(1);
  const idl = (await liar.submit({ ...rl.claim, score: rl.claim.score + 1 })).json.run;
  assert.equal((await verifyOnce(one, simulate)).answer.status, 'rejected');
  await idle.ticket();                                                   // never used
  assert.deepEqual([store.countRows('tickets'), store.countRows('run_logs')], [3, 2]);
  const t0 = one.clock.t;
  await one.close();

  // The server comes back a month later (and would not stay up for the hourly sweep).
  const logs = [];
  const two = await startServer({ store, now: () => t0 + 30 * DAY, log: m => logs.push(m) });
  t.after(() => two.close());
  assert.deepEqual([store.countRows('tickets'), store.countRows('runs'), store.countRows('run_logs')], [2, 2, 1]);
  assert.equal(store.runLog(idk), rk.log);
  assert.equal(store.runLog(idl), '');
  const kept = store.run(idl);
  assert.equal(kept.status, 'rejected');
  assert.match(kept.log_sha, /^[0-9a-f]{64}$/);
  assert.ok(logs.some(l => /^database: \d+ KB/.test(l)), logs.join('\n'));
});

test('close() does not wait for connections left open', async t => {
  const srv = await startServer();
  const sock = net.connect(srv.port, '127.0.0.1');
  await new Promise(ok => sock.once('connect', ok));
  sock.write('POST /api/ranked/submit HTTP/1.1\r\nHost: x\r\nContent-Length: 1000\r\n\r\n{');   // a request that never finishes
  const gone = new Promise(ok => sock.once('close', ok));
  sock.on('error', () => {});
  const t0 = Date.now();
  await srv.close();
  await gone;
  assert.ok(Date.now() - t0 < 3000);
});
