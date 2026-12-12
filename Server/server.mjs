// server.mjs - entry. One http server: the ranked API under /api, the co-op relay when
// Server/relay.mjs is there, and (for local play) a game build directory.
//
//   node Server/server.mjs
//
// Environment: see README.md.

import { createServer } from 'node:http';
import { existsSync } from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { dirname, join, resolve } from 'node:path';
import { randomBytes } from 'node:crypto';
import { openStore } from './store.mjs';
import { createRanked } from './ranked.mjs';
import { createStatic } from './static.mjs';
import { send } from './util.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const list = s => String(s || '').split(',').map(x => x.trim()).filter(Boolean);

// A secret from the environment, or (development only) a random one printed once at start.
function secret(env, name, log) {
  const v = env[name];
  if (typeof v === 'string' && v.length >= 16) return v;
  if (v) throw new Error(`${name} is too short: use at least 16 characters`);
  const made = randomBytes(32).toString('hex');
  log(`${name} is not set. Generated for this run (development only): ${made}`);
  return made;
}

// The hourly ticket limits per network from the environment (ranked.mjs LIMITS has the defaults). A host where
// many new players share one address (a campus, a carrier's shared addresses) may want a wider 'fresh' count.
function envLimits(env) {
  const out = {};
  for (const [name, k] of [['HORDE_LIMIT_FRESH', 'fresh'], ['HORDE_LIMIT_KNOWN', 'known']]) {
    const v = Number.parseInt(env[name], 10);
    if (Number.isSafeInteger(v) && v > 0) out[k] = v;
  }
  return out;
}

// Start the server. Options override the environment (tests pass them); returns { server, port, url, store, close }.
export async function start(opts = {}) {
  const env = opts.env || process.env;
  const log = opts.log || (m => console.log('[horde] ' + m));
  const now = opts.now || Date.now;

  const key = opts.key || secret(env, 'HORDE_HMAC_KEY', log);
  const adminToken = opts.adminToken || secret(env, 'HORDE_ADMIN_TOKEN', log);
  const verifyToken = opts.verifyToken || secret(env, 'HORDE_VERIFY_TOKEN', log);
  const origins = opts.origins !== undefined ? opts.origins : (env.HORDE_ORIGINS ? list(env.HORDE_ORIGINS) : null);
  const trustProxy = opts.trustProxy !== undefined ? opts.trustProxy : (Number.parseInt(env.HORDE_TRUST_PROXY, 10) || 0);

  const store = opts.store || openStore(opts.db || env.HORDE_DB || join(HERE, 'data', 'horde.db'));
  const ranked = createRanked({
    store, key, adminToken, verifyToken, now, origins, trustProxy, log,
    builds: opts.builds || list(env.HORDE_BUILDS),
    boardSize: opts.boardSize ?? (env.HORDE_BOARD_SIZE ? Number(env.HORDE_BOARD_SIZE) : undefined),
    rate: opts.rate, limits: opts.limits ?? envLimits(env),
    period: opts.period ?? env.HORDE_PERIOD,
  });
  const webDir = opts.web !== undefined ? opts.web : env.HORDE_WEB;
  const web = webDir ? await createStatic(webDir) : null;

  const server = createServer(async (req, res) => {
    try {
      let url;
      try { url = new URL(req.url, 'http://local'); } catch { return send(res, 400, { ok: false, reason: 'bad_url' }); }
      if (url.pathname === '/api' || url.pathname.startsWith('/api/')) return await ranked.handle(req, res, url);
      if (web && await web(req, res, url)) return;
      send(res, 404, { ok: false, reason: 'not_found' });
    } catch (e) {
      log('request failed: ' + (e && e.stack || e));
      if (!res.headersSent) send(res, 500, { ok: false, reason: 'server' }); else res.destroy();
    }
  });
  server.requestTimeout = 60000;      // a whole request, body included
  server.headersTimeout = 15000;

  // The co-op relay is another part; mount it when it is there and carry on when it is not.
  let relay = null;
  if (opts.relay !== false && existsSync(join(HERE, 'relay.mjs'))) {
    try {
      const mod = await import(pathToFileURL(join(HERE, 'relay.mjs')).href);
      if (typeof mod.attach === 'function') relay = await mod.attach(server, { origins: origins ?? undefined, trustProxy, env }) || true;
      else log('relay.mjs has no attach(): co-op relay not mounted');
    } catch (e) {
      log('relay.mjs failed to load, co-op relay not mounted: ' + (e && e.message || e));
    }
  }

  const port = opts.port ?? Number(env.PORT || env.HORDE_PORT || 8787);
  const host = opts.host || env.HORDE_HOST || '127.0.0.1';
  await new Promise((ok, fail) => { server.once('error', fail); server.listen(port, host, ok); });
  const at = server.address().port;
  const shown = host.includes(':') ? `[${host}]` : host;

  return {
    server, port: at, url: `http://${shown}:${at}`, store, relay: !!relay,
    async close() {
      ranked.close();
      if (relay && typeof relay.close === 'function') { try { await relay.close(); } catch { /* its own business */ } }
      await new Promise(ok => { server.close(ok); server.closeAllConnections(); });
      if (!opts.store) store.close();
    },
  };
}

// Run directly: start with the environment and stop cleanly on Ctrl+C.
if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const s = await start();
  console.log(`[horde] listening on ${s.url}` + (s.relay ? ' (ranked API + co-op relay)' : ' (ranked API)'));
  const stop = () => s.close().then(() => process.exit(0));
  process.on('SIGINT', stop);
  process.on('SIGTERM', stop);
}
