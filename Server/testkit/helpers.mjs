// helpers.mjs - shared by the ranked tests: a server on a random port with a clock the test
// moves by hand, and a "player" that keeps its cookie and talks real HTTP.

import { randomBytes, createHmac } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';
import { start } from '../server.mjs';
import { play } from './fakegame/sim.mjs';

export const FAKEGAME = join(dirname(fileURLToPath(import.meta.url)), 'fakegame');
export const BUILD = 'fake-1';
export const KEY = 'test-hmac-key-0123456789abcdef';
// The keyed hashes the server stores for a device string and for a /24.
export const devHash = device => createHmac('sha256', KEY).update('dev:' + device).digest('hex');
export const netHash = prefix => createHmac('sha256', KEY).update('net:' + prefix).digest('hex');
export const today = srv => Math.floor(srv.clock.t / 86400000);

const B58 = '123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz';
export function base58Encode(bytes) {
  let n = 0n;
  for (const b of bytes) n = n * 256n + BigInt(b);
  let s = '';
  while (n > 0n) { s = B58[Number(n % 58n)] + s; n /= 58n; }
  for (const b of bytes) { if (b !== 0) break; s = '1' + s; }
  return s;
}
// A well-formed address nobody owns.
export const newAddress = () => base58Encode(randomBytes(32));
export const newDevice = () => randomBytes(16).toString('hex');

// A server with an in-memory database. Rate limits, the hourly ticket limits per network and the caps
// on waiting runs are wide open unless the test narrows them (rate: undefined, limits: undefined).
export async function startServer(opts = {}) {
  const clock = { t: Date.UTC(2026, 11, 9, 12, 0, 0), advance(ms) { this.t += ms; } };
  const wide = { read: [1e6, 1e6], log: [1e6, 1e6], ticket: [1e6, 1e6], wave: [1e6, 1e6], submit: [1e6, 1e6], auth: [1e6, 1e6] };
  const open = { fresh: 1e6, known: 1e6, pendingSession: 1e6, pendingNetwork: 1e6 };
  const srv = await start({
    port: 0, db: ':memory:', key: KEY, adminToken: 'test-admin-token-0123456789', verifyToken: 'test-verify-token-0123456789',
    builds: [BUILD], trustProxy: true, relay: false, now: () => clock.t, log: () => {}, rate: wide, limits: open, ...opts,
  });
  srv.clock = clock;
  srv.admin = { Authorization: 'Bearer test-admin-token-0123456789' };
  srv.verifier = { Authorization: 'Bearer test-verify-token-0123456789' };
  return srv;
}

// One HTTP call. Returns { status, json, text, headers }.
export async function call(srv, method, path, body, headers = {}) {
  const res = await fetch(srv.url + path, {
    method,
    headers: { ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}), ...headers },
    body: body === undefined ? undefined : typeof body === 'string' ? body : JSON.stringify(body),
  });
  const text = await res.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* not JSON */ }
  return { status: res.status, json, text, headers: res.headers };
}

// A browser: one cookie jar, one device, one address, one network (sent as X-Forwarded-For).
export function newPlayer(srv, { device = newDevice(), address = newAddress(), ip = '10.0.0.1' } = {}) {
  const p = { device, address, ip, cookie: '' };
  p.call = async (method, path, body, headers = {}) => {
    const r = await call(srv, method, path, body, { 'X-Forwarded-For': p.ip, ...(p.cookie ? { Cookie: p.cookie } : {}), ...headers });
    const set = r.headers.getSetCookie();
    if (set.length) p.cookie = set[0].split(';')[0];
    return r;
  };
  p.ticket = () => p.call('POST', '/api/ranked/ticket', { address: p.address, device: p.device, build: BUILD });

  // Play an honest run with the fake game: ticket, the waves reported at real-time pace, the final claim.
  // Returns { ticket, log, result, claim } without submitting.
  p.playRun = async (skill = 2) => {
    const t = await p.ticket();
    if (t.status !== 200) throw new Error('no ticket: ' + t.text);
    const { log, result } = play(t.json.seed, skill);
    let at = 0;
    for (const w of result.waves) {
      srv.clock.advance((w.tick - at) / 30 * 1000);       // the game at speed 1
      at = w.tick;
      const r = await p.call('POST', '/api/ranked/wave', { ticket: t.json.ticket, wave: w.wave, tick: w.tick, hash: w.hash, score: w.score });
      if (r.status !== 200) throw new Error('wave refused: ' + r.text);
    }
    srv.clock.advance((result.tick - at) / 30 * 1000);
    const claim = { ticket: t.json.ticket, wave: result.wave, tick: result.tick, score: result.score, hash: result.hash, log };
    return { ticket: t.json, log, result, claim };
  };
  p.submit = claim => p.call('POST', '/api/ranked/submit', claim);
  return p;
}

// What an honest verifier does, without a browser: replay with the same simulation and post the result.
export async function verifyOnce(srv, simulate) {
  const next = await call(srv, 'POST', '/api/verify/next', undefined, srv.verifier);
  if (next.status === 204) return null;
  const job = next.json;
  const r = simulate(job.seed, job.log);
  const res = await call(srv, 'POST', '/api/verify/result', { run: job.run, ok: r.ok, wave: r.wave, tick: r.tick, score: r.score, hash: r.hash, detail: '' }, srv.verifier);
  return { job, replayed: r, status: res.status, answer: res.json };
}
