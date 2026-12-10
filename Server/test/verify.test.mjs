// The verifier worker against the fake game, in a real headless Chrome when one is installed.
// The server serves the fake game itself (static.mjs), so the whole loop is real HTTP and real CDP.

import test from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { startServer, newPlayer, call, FAKEGAME, BUILD } from '../testkit/helpers.mjs';
import { createVerifier, findChrome, parseBuildUrls, parseResult, firstWaveMismatch } from '../verify.mjs';
import { play } from '../testkit/fakegame/sim.mjs';

const chrome = findChrome();
const skip = chrome ? false : 'no Chrome binary found (set HORDE_CHROME): the verifier API is covered with a simulated worker in ranked.test.mjs';

// A server that serves the fake game, and a worker pointed at one of its pages.
async function setup(t, page = '/', opts = {}) {
  const srv = await startServer({ web: FAKEGAME });
  const logs = [];
  const verifier = createVerifier({
    server: srv.url, token: srv.verifier.Authorization.slice(7), buildUrls: { [BUILD]: srv.url + page },
    chrome, loadTimeoutMs: 30000, budgetMs: 60000, log: m => logs.push(m), ...opts,
  });
  t.after(async () => { await verifier.close(); await srv.close(); });
  // A claim with a log whose first order tells the broken game how to go wrong.
  const submit = async log => {
    const p = newPlayer(srv);
    const tk = (await p.ticket()).json;
    srv.clock.advance(60000);
    return (await p.submit({ ticket: tk.ticket, wave: 1, tick: 100, score: 5, hash: 'abcd', log })).json.run;
  };
  const flags = async () => (await call(srv, 'GET', '/api/admin/flags', undefined, srv.admin)).json.flags;
  return { srv, verifier, logs, submit, flags };
}
const profiles = () => new Set(readdirSync(tmpdir()).filter(n => n.startsWith('horde-verify-')));

test('verifier in headless Chrome: honest run verified, edited score and edited log rejected', { skip, timeout: 180000 }, async t => {
  const { srv, verifier, logs } = await setup(t);
  assert.equal(await verifier.step(), 'idle');                 // an empty queue

  // 1. Honest.
  const honest = newPlayer(srv);
  const run = await honest.playRun(3);
  const id = (await honest.submit(run.claim)).json.run;
  assert.equal(await verifier.step(), 'verified', logs.join('\n'));
  const pub = (await call(srv, 'GET', '/api/runs/' + id)).json;
  assert.deepEqual(pub.result, { ok: true, wave: run.result.wave, tick: run.result.tick, score: run.result.score, hash: run.result.hash, detail: '' });
  const board = (await call(srv, 'GET', '/api/leaderboard')).json;
  assert.deepEqual([board.entries[0].status, board.entries[0].rank, board.entries[0].score], ['verified', 1, run.result.score]);

  // 2. The score edited upwards: Chrome replays the log and gets the real one.
  const liar = newPlayer(srv);
  const run2 = await liar.playRun(2);
  const id2 = (await liar.submit({ ...run2.claim, score: run2.claim.score + 1 })).json.run;
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  assert.equal(srv.store.run(id2).v_score, run2.result.score);

  // 3. The log edited (an order removed): the replay leaves the reported waves at the first one after the edit.
  const editor = newPlayer(srv);
  const run3 = await editor.playRun(2);
  const lines = run3.log.split('\n');
  const cut = lines.splice(8, 1)[0];
  const id3 = (await editor.submit({ ...run3.claim, log: lines.join('\n') })).json.run;
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  const firstBad = Math.floor(Number(cut.split(',')[0]) / 150) + 1;
  // Either the replay ends where the claim does and the first wave after the edit differs, or the edited run outlives
  // the claim and the game stops it one tick past the claimed tick.
  assert.match(srv.store.run(id3).detail, new RegExp(`^(wave ${firstBad}: hash reported [0-9a-f]{8}, replay [0-9a-f]{8}|the game reported the replay as failed: the run went on past the claimed tick ${run3.claim.tick})$`));

  // Only the honest run is on the board.
  const after = (await call(srv, 'GET', '/api/leaderboard')).json;
  assert.equal(after.entries.length, 1);
  assert.equal(after.entries[0].run, id);
  assert.equal(await verifier.step(), 'idle');
});

test('verifier: a claim that ends before the run does is stopped at the claimed tick and rejected', { skip, timeout: 120000 }, async t => {
  const { srv, verifier, logs } = await setup(t);
  // The orders of an honest run up to tick 80, claimed as a run that ended there: the post still stands at
  // tick 80, and without the claimed tick the replay would play on to the end of the game.
  const p = newPlayer(srv);
  const tk = (await p.ticket()).json;
  const { log: full, result } = play(tk.seed, 2);
  assert.ok(result.tick > 200);
  const log = full.split('\n').filter(l => Number(l.split(',')[0]) <= 80).join('\n');
  srv.clock.advance(80 / 30 * 1000 + 1000);
  const r = await p.submit({ ticket: tk.ticket, wave: 1, tick: 80, score: 0, hash: 'abcd', log });
  assert.equal(r.json.status, 'pending', JSON.stringify(r.json));
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  const row = srv.store.run(r.json.run);
  assert.equal(row.status, 'rejected');
  assert.equal(row.detail, 'the game reported the replay as failed: the run went on past the claimed tick 80');
});

test('verifier: a build it has no URL for is not judged; the attempt is counted and the reason kept', { skip, timeout: 60000 }, async t => {
  const { srv, verifier, logs } = await setup(t, '/', { buildUrls: {} });
  const p = newPlayer(srv);
  const run = await p.playRun(1);
  const id = (await p.submit(run.claim)).json.run;
  assert.equal(await verifier.step(), 'unjudged');
  assert.match(logs.join('\n'), /no URL for build "fake-1"/);
  const row = srv.store.run(id);
  assert.deepEqual([row.status, row.attempts, row.claimed_until], ['pending', 1, null]);
  assert.match(row.detail, /no URL for build "fake-1"/);
  assert.equal((await call(srv, 'GET', '/api/leaderboard')).json.pending.length, 1);
});

test('verifier: a page that never offers the replay entry is the verifier\'s fault, not the run\'s', { skip, timeout: 60000 }, async t => {
  // The URL is reachable but is not the game (the server's own 404 page).
  const { srv, verifier, logs } = await setup(t, '/nothing-here', { loadTimeoutMs: 2000 });
  const p = newPlayer(srv);
  const run = await p.playRun(1);
  const id = (await p.submit(run.claim)).json.run;
  assert.equal(await verifier.step(), 'unjudged');
  assert.match(logs.join('\n'), /did not offer hordeReplayStart/);
  assert.equal(srv.store.run(id).status, 'pending');
});

test('verifier: a replay that throws or fails is rejected, whatever shape the failure comes in', { skip, timeout: 120000 }, async t => {
  const { srv, verifier, logs, submit } = await setup(t, '/broken');

  const thrown = await submit('1,41');                     // the game throws on the log
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  assert.match(srv.store.run(thrown).detail, /^the game refused the log: Error: order 41 is not a thing/);

  const failed = await submit('1,1');                      // the game says the replay failed
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  assert.equal(srv.store.run(failed).detail, 'the game reported the replay as failed');

  const bare = await submit('1,45');                       // { ok: false, error } and nothing else
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  assert.equal(srv.store.run(bare).detail, 'the game reported the replay as failed: bad log line 1');
});

test('verifier: no answer, a blocked page, a dialog or a nonsense answer is "not judged": no strike, and the worker goes on', { skip, timeout: 120000 }, async t => {
  const { srv, verifier, logs, submit, flags } = await setup(t, '/broken', { budgetMs: 1500 });
  const unjudged = async (log, detail) => {
    const id = await submit(log);
    assert.equal(await verifier.step(), 'unjudged', logs.join('\n'));
    const row = srv.store.run(id);
    assert.deepEqual([row.status, row.attempts], ['pending', 1], log);
    assert.match(row.detail, detail);
    return id;
  };
  // Each of these is taken before the ones already tried, so one step deals with the one just submitted.
  const t0 = Date.now();
  await unjudged('1,40', /^no result within the budget of 2 s$/);              // the game never answers
  assert.ok(Date.now() - t0 >= 1500);
  await unjudged('1,43', /^no result within the budget of 2 s$/);              // hordeReplayStart never returns
  await unjudged('1,44', /^no result within the budget of 2 s$/);              // it answers after 4 s of work inside the call: the budget covers the call itself
  await unjudged('1,46', /^the page opened a dialog: something went wrong$/);
  await unjudged('1,42', /not in the agreed shape/);                           // not a result at all
  await unjudged('1,47', /not in the agreed shape/);                           // a score outside what the server takes
  assert.deepEqual(await flags(), []);                                         // nobody got a strike

  // The worker is still good for the next run.
  const failed = await submit('1,1');
  assert.equal(await verifier.step(), 'rejected', logs.join('\n'));
  assert.equal(srv.store.run(failed).status, 'rejected');
});

test('verifier: a page that opens a dialog or never stops working while loading does not hang the worker', { skip, timeout: 120000 }, async t => {
  for (const [page, detail] of [['/alert', /^the page opened a dialog: Failed to download file/], ['/busy', /did not offer hordeReplayStart within 3 s/]]) {
    const { srv, verifier, logs, submit } = await setup(t, page, { loadTimeoutMs: 3000 });
    const id = await submit('1,1');
    assert.equal(await verifier.step(), 'unjudged', logs.join('\n'));    // it comes back at all: the test's own timeout is the bound
    assert.match(srv.store.run(id).detail, detail);
  }
});

test('verifier: three attempts without a verdict park the run for the admin', { skip, timeout: 120000 }, async t => {
  const { srv, verifier, logs, submit, flags } = await setup(t, '/broken', { budgetMs: 300 });
  const id = await submit('1,40');
  const steps = [];
  for (let i = 0; i < 4; i++) steps.push(await verifier.step());
  assert.deepEqual(steps, ['unjudged', 'unjudged', 'stuck', 'idle'], logs.join('\n'));
  assert.equal(srv.store.run(id).status, 'stuck');
  const f = await flags();
  assert.deepEqual(f.map(x => [x.kind, x.run]), [['run', id]]);
  assert.match(f[0].reason, /^not judged after 3 attempts: no result within the budget/);
});

test('verifier: every replay has its own storage, so one run cannot change the next', { skip, timeout: 120000 }, async t => {
  // This page adds what it kept in localStorage on earlier visits to the score.
  const { srv, verifier, logs } = await setup(t, '/sticky');
  const ids = [];
  for (let i = 0; i < 3; i++) {
    const p = newPlayer(srv);
    const run = await p.playRun(2);
    ids.push((await p.submit(run.claim)).json.run);
  }
  const steps = [];
  for (let i = 0; i < 3; i++) steps.push(await verifier.step());
  assert.deepEqual(steps, ['verified', 'verified', 'verified'], logs.join('\n'));
  assert.deepEqual(ids.map(id => srv.store.run(id).status), ['verified', 'verified', 'verified']);
});

test('verifier: a Chrome that dies between runs is replaced, and its profile is not left behind', { skip, timeout: 120000 }, async t => {
  const before = profiles();
  const { srv, verifier, logs } = await setup(t);
  const once = async () => {
    const p = newPlayer(srv);
    const run = await p.playRun(1);
    await p.submit(run.claim);
    return verifier.step();
  };
  assert.equal(await once(), 'verified', logs.join('\n'));
  const port = Number(logs.find(l => /^Chrome started on port/.test(l)).match(/port (\d+)/)[1]);

  // Chrome is closed from outside, as a crash would.
  const ws = new WebSocket((await (await fetch(`http://127.0.0.1:${port}/json/version`)).json()).webSocketDebuggerUrl);
  await new Promise(ok => { ws.onopen = ok; });
  ws.send(JSON.stringify({ id: 1, method: 'Browser.close' }));
  await new Promise(ok => { ws.onclose = ok; });

  assert.equal(await once(), 'verified', logs.join('\n'));
  assert.equal(logs.filter(l => /^Chrome started on port/.test(l)).length, 2);
  await verifier.close();
  assert.deepEqual([...profiles()].filter(n => !before.has(n)), []);
});

test('verifier: wrong token gets nothing', { skip, timeout: 60000 }, async t => {
  const srv = await startServer();
  const verifier = createVerifier({ server: srv.url, token: 'not-the-token-0000000000', buildUrls: {}, chrome, log: () => {} });
  t.after(async () => { await verifier.close(); await srv.close(); });
  await assert.rejects(verifier.step(), /answered 401/);
});

test('verifier helpers: build URL map, result shape, first wave mismatch', () => {
  assert.deepEqual(parseBuildUrls('a=http://x/a, b=https://y/b?c=d'), { a: 'http://x/a', b: 'https://y/b?c=d' });
  assert.deepEqual(parseBuildUrls(''), {});

  assert.equal(parseResult('nope'), null);
  assert.equal(parseResult('[1]'), null);
  assert.equal(parseResult('{"ok":"yes","wave":1,"tick":1,"score":1,"hash":"a"}'), null);
  assert.equal(parseResult('{"ok":true,"wave":-1,"tick":1,"score":1,"hash":"a"}'), null);
  assert.equal(parseResult('{"ok":true,"wave":1,"tick":1.5,"score":1,"hash":"a"}'), null);
  assert.equal(parseResult('{"ok":true,"wave":1,"tick":1,"score":1,"hash":"a","waves":[null]}'), null);
  // A good result must be one the server takes: its ranges, its hash alphabet.
  assert.equal(parseResult('{"ok":true,"wave":1,"tick":1,"score":1000000000001,"hash":"a"}'), null);
  assert.equal(parseResult('{"ok":true,"wave":1,"tick":1,"score":1,"hash":"has space"}'), null);
  assert.equal(parseResult('{"ok":true,"wave":1,"tick":1,"score":1}'), null);
  assert.deepEqual(parseResult('{"ok":true,"wave":2,"tick":9,"score":7,"hash":123}'), { ok: true, wave: 2, tick: 9, score: 7, hash: '123', waves: [], error: '' });
  // A failed replay is a failed replay with or without the rest.
  assert.deepEqual(parseResult('{"ok":false,"error":"bad log line 1"}'), { ok: false, wave: 0, tick: 0, score: 0, hash: '', waves: [], error: 'bad log line 1' });
  assert.deepEqual(parseResult('{"ok":false,"wave":3,"tick":400,"score":-5,"hash":"ab"}'), { ok: false, wave: 3, tick: 400, score: 0, hash: 'ab', waves: [], error: '' });

  const replayed = [{ wave: 1, tick: 150, hash: 'aa', score: 300 }, { wave: 2, tick: 300, hash: 'bb', score: 900 }];
  assert.equal(firstWaveMismatch(replayed, replayed), null);
  assert.equal(firstWaveMismatch([replayed[0]], replayed), null);                  // the player died in wave 2
  assert.equal(firstWaveMismatch([{ ...replayed[0], hash: 'zz' }, { ...replayed[1], hash: 'yy' }], replayed), 'wave 1: hash reported zz, replay aa');
  assert.equal(firstWaveMismatch([replayed[0], { ...replayed[1], score: 901 }], replayed), 'wave 2: score reported 901, replay 900');
  assert.equal(firstWaveMismatch([...replayed, { wave: 3, tick: 450, hash: 'cc', score: 1800 }], replayed), 'wave 3: reported by the player, never reached in the replay');
});
