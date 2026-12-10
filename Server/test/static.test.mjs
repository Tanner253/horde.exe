// static.mjs: types, Content-Encoding for .br, and nothing served from outside the directory.

import test from 'node:test';
import assert from 'node:assert/strict';
import { request } from 'node:http';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { brotliCompressSync } from 'node:zlib';
import { startServer, call, FAKEGAME } from '../testkit/helpers.mjs';
import { headersFor } from '../static.mjs';
import { start } from '../server.mjs';

// A request whose path is sent exactly as written (fetch would tidy "/../" away).
function raw(srv, path, method = 'GET') {
  return new Promise((ok, fail) => {
    const req = request({ host: '127.0.0.1', port: srv.port, path, method }, res => {
      const chunks = [];
      res.on('data', c => chunks.push(c));
      res.on('end', () => ok({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.on('error', fail);
    req.end();
  });
}

test('static: the fake game is served with the right types', async t => {
  const srv = await startServer({ web: FAKEGAME });
  t.after(() => srv.close());
  const page = await raw(srv, '/');
  assert.equal(page.status, 200);
  assert.equal(page.headers['content-type'], 'text/html; charset=utf-8');
  assert.match(page.body.toString(), /hordeReplayStart/);
  assert.equal((await raw(srv, '/index.html?replay=1&nopause=1')).status, 200);
  const mod = await raw(srv, '/sim.mjs');
  assert.equal(mod.headers['content-type'], 'text/javascript; charset=utf-8');
  assert.equal(mod.headers['x-content-type-options'], 'nosniff');
  const head = await raw(srv, '/sim.mjs', 'HEAD');
  assert.equal(head.status, 200);
  assert.equal(head.body.length, 0);
  assert.equal(Number(head.headers['content-length']), mod.body.length);
  // The API is still there next to it.
  assert.equal((await call(srv, 'GET', '/api/season')).status, 200);
  assert.equal((await raw(srv, '/missing.js')).status, 404);
  assert.equal((await raw(srv, '/sim.mjs', 'POST')).status, 404);
});

test('static: no path leads out of the directory', async t => {
  const dir = mkdtempSync(join(tmpdir(), 'horde-static-'));
  mkdirSync(join(dir, 'web', 'Build'), { recursive: true });
  mkdirSync(join(dir, 'web', '.git'));
  writeFileSync(join(dir, 'secret.txt'), 'outside');
  writeFileSync(join(dir, 'web', 'index.html'), '<p>hi</p>');
  writeFileSync(join(dir, 'web', '.env'), 'KEY=1');
  writeFileSync(join(dir, 'web', '.git', 'config'), 'x');
  const wasm = Buffer.from('\0asm fake wasm bytes '.repeat(50));
  writeFileSync(join(dir, 'web', 'Build', 'game.wasm.br'), brotliCompressSync(wasm));
  writeFileSync(join(dir, 'web', 'Build', 'game.framework.js.br'), brotliCompressSync(Buffer.from('var x = 1;')));
  writeFileSync(join(dir, 'web', 'Build', 'game.data.br'), brotliCompressSync(Buffer.from('data')));
  writeFileSync(join(dir, 'web', 'Build', 'game.loader.js'), 'var y = 2;');
  const srv = await startServer({ web: join(dir, 'web') });
  t.after(async () => { await srv.close(); rmSync(dir, { recursive: true, force: true }); });

  assert.equal((await raw(srv, '/index.html')).body.toString(), '<p>hi</p>');
  for (const path of [
    '/../secret.txt', '/..%2fsecret.txt', '/%2e%2e/secret.txt', '/%2e%2e%2fsecret.txt', '/..%5csecret.txt', '/..\\secret.txt',
    '/Build/../../secret.txt', '/Build/..%2f..%2fsecret.txt', '//../secret.txt', '/%252e%252e/secret.txt', '/....//secret.txt',
    '/.env', '/.git/config', '/Build/%00', '/index.html%00.js', '/C:/Windows/win.ini', '/%c0%ae%c0%ae/secret.txt', '/%zz',
  ]) {
    const r = await raw(srv, path);
    assert.ok(r.status === 404 || r.status === 400, `${path} -> ${r.status}`);
    assert.ok(!r.body.toString().includes('outside') && !r.body.toString().includes('KEY=1'), path);
  }

  // Brotli files go out as they are, typed as what is inside them.
  const w = await raw(srv, '/Build/game.wasm.br');
  assert.equal(w.status, 200);
  assert.equal(w.headers['content-type'], 'application/wasm');
  assert.equal(w.headers['content-encoding'], 'br');
  const viaFetch = await fetch(srv.url + '/Build/game.wasm.br');          // fetch undoes the encoding, as a browser does
  assert.deepEqual(Buffer.from(await viaFetch.arrayBuffer()), wasm);
  const js = await raw(srv, '/Build/game.framework.js.br');
  assert.deepEqual([js.headers['content-type'], js.headers['content-encoding']], ['text/javascript; charset=utf-8', 'br']);
  const data = await raw(srv, '/Build/game.data.br');
  assert.deepEqual([data.headers['content-type'], data.headers['content-encoding']], ['application/octet-stream', 'br']);
  const loader = await raw(srv, '/Build/game.loader.js');
  assert.equal(loader.headers['content-encoding'], undefined);
});

test('static: header table', () => {
  assert.deepEqual(headersFor('a.wasm.gz'), { 'Content-Type': 'application/wasm', 'Content-Encoding': 'gzip' });
  assert.deepEqual(headersFor('A.WASM'), { 'Content-Type': 'application/wasm' });
  assert.deepEqual(headersFor('thing.unknown'), { 'Content-Type': 'application/octet-stream' });
});

test('server entry: starts with the relay mount attempted, whatever state relay.mjs is in', async t => {
  const logs = [];
  const srv = await start({ port: 0, db: ':memory:', key: 'k'.repeat(32), adminToken: 'a'.repeat(32), verifyToken: 'v'.repeat(32), log: m => logs.push(m) });
  t.after(() => srv.close());
  assert.equal((await call(srv, 'GET', '/api/season')).status, 200);
  assert.equal(typeof srv.relay, 'boolean');
});

test('server entry: secrets come from the environment, a short one is refused, a missing one is generated and printed once', async t => {
  const logs = [];
  const env = { HORDE_HMAC_KEY: 'h'.repeat(40), HORDE_ADMIN_TOKEN: 'admin-token-from-env-123', HORDE_BUILDS: 'b1, b2', HORDE_DB: ':memory:', HORDE_BOARD_SIZE: '7' };
  const srv = await start({ port: 0, env, relay: false, log: m => logs.push(m) });
  t.after(() => srv.close());
  // The admin token from the environment works; the verifier's was generated and printed once.
  assert.equal((await call(srv, 'GET', '/api/admin/flags', undefined, { Authorization: 'Bearer admin-token-from-env-123' })).status, 200);
  const printed = logs.filter(l => /HORDE_VERIFY_TOKEN is not set/.test(l));
  assert.equal(printed.length, 1);
  const made = printed[0].match(/: ([0-9a-f]{64})$/)[1];
  assert.equal((await call(srv, 'POST', '/api/verify/next', undefined, { Authorization: 'Bearer ' + made })).status, 204);
  assert.ok(!logs.some(l => l.includes('admin-token-from-env-123') || l.includes('h'.repeat(40))));
  const season = (await call(srv, 'GET', '/api/season')).json;
  assert.deepEqual(season.builds, ['b1', 'b2']);
  assert.equal(season.rules.boardSize, 7);

  await assert.rejects(start({ port: 0, env: { ...env, HORDE_ADMIN_TOKEN: 'short' }, relay: false, log: () => {} }), /HORDE_ADMIN_TOKEN is too short/);
});
