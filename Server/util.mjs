// util.mjs - small HTTP and crypto helpers shared by the ranked API.

import { createHmac, createHash, timingSafeEqual, randomBytes } from 'node:crypto';
import { isIP } from 'node:net';

export const hmac = (key, text) => createHmac('sha256', key).update(String(text)).digest('hex');
export const randomId = bytes => randomBytes(bytes).toString('hex');

// Constant-time compare of two strings of any length (both are hashed first).
export function safeEqual(a, b) {
  if (typeof a !== 'string' || typeof b !== 'string') return false;
  return timingSafeEqual(createHash('sha256').update(a).digest(), createHash('sha256').update(b).digest());
}

export const isInt = (v, min, max) => Number.isInteger(v) && v >= min && v <= max;

// Send JSON (or nothing when body is undefined).
export function send(res, status, body, headers = {}) {
  if (res.headersSent) return;
  const text = body === undefined ? '' : JSON.stringify(body);
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': Buffer.byteLength(text),
    'Cache-Control': 'no-store',
    ...headers,
  });
  res.end(text);
}

// Read a request body of at most `cap` bytes. A body over the cap is drained and thrown away (so the
// client can still read the 413) up to four times the cap; past that the socket is cut.
// Resolves { text } | { tooLarge, cut } | { aborted }.
export function readBody(req, cap) {
  return new Promise(resolve => {
    const hard = cap * 4 + 65536;
    let size = 0, over = Number(req.headers['content-length']) > cap, done = false;
    let chunks = [];
    const finish = v => { if (!done) { done = true; resolve(v); } };
    req.on('data', c => {
      size += c.length;
      if (size > cap) { over = true; chunks = []; }
      if (size > hard) { req.pause(); finish({ tooLarge: true, cut: true }); }
      else if (!over) chunks.push(c);
    });
    req.on('end', () => finish(over ? { tooLarge: true } : { text: Buffer.concat(chunks).toString('utf8') }));
    req.on('error', () => finish({ aborted: true }));
    req.on('close', () => finish({ aborted: true }));
  });
}

export function parseCookies(req) {
  const out = {};
  const raw = req.headers.cookie;
  if (typeof raw !== 'string' || raw.length > 4096) return out;
  for (const part of raw.split(';')) {
    const i = part.indexOf('=');
    if (i > 0) out[part.slice(0, i).trim()] = part.slice(i + 1).trim();
  }
  return out;
}

// The token of an "Authorization: Bearer X" header, or null. Never read from the query string.
export function bearer(req) {
  const h = req.headers.authorization;
  if (typeof h !== 'string' || h.length > 600) return null;
  const m = /^Bearer ([\x21-\x7e]+)$/.exec(h);
  return m ? m[1] : null;
}

// The caller's address: the socket's, or the X-Forwarded-For entry written by the outermost trusted
// proxy. hops = how many proxies are in front (0: none, the header is ignored). The entry is counted
// from the right, because the left end of the header is whatever the client chose to send.
export function clientIp(req, hops) {
  if (hops > 0) {
    const xff = req.headers['x-forwarded-for'];
    if (typeof xff === 'string' && xff.length <= 1000) {
      const parts = xff.split(',');
      const pick = (parts[parts.length - hops] || '').trim();
      if (isIP(pick)) return pick;
    }
  }
  return req.socket.remoteAddress || '';
}

// IPv4 -> a.b.c.0/24, IPv6 -> first 56 bits (what a home line is usually given; a /48 can be a whole
// carrier's worth of phones). Anything else -> 'unknown' (all such callers share one bucket).
export function netPrefix(ip) {
  ip = String(ip || '').trim();
  const zone = ip.indexOf('%');
  if (zone >= 0) ip = ip.slice(0, zone);
  const mapped = /^::ffff:(\d+\.\d+\.\d+\.\d+)$/i.exec(ip);
  if (mapped) ip = mapped[1];
  if (isIP(ip) === 4) return ip.split('.').slice(0, 3).join('.') + '.0/24';
  if (isIP(ip) !== 6) return 'unknown';
  // Expand the address to eight groups.
  let [head, tail] = ip.split('::');
  const groups = s => (s ? s.split(':') : []).flatMap(g => {
    if (!g.includes('.')) return [g];
    const p = g.split('.').map(Number);          // dotted quad at the end of an IPv6 address
    return [((p[0] << 8) | p[1]).toString(16), ((p[2] << 8) | p[3]).toString(16)];
  });
  const a = groups(head), b = tail === undefined ? [] : groups(tail);
  const full = [...a, ...Array(Math.max(0, 8 - a.length - b.length)).fill('0'), ...b].map(g => parseInt(g, 16) || 0);
  if (full.slice(0, 5).every(g => g === 0) && full[5] === 0xffff)   // ::ffff:7f00:1 is IPv4 too
    return `${full[6] >> 8}.${full[6] & 255}.${full[7] >> 8}.0/24`;
  return [full[0], full[1], full[2], full[3] & 0xff00].map(g => g.toString(16)).join(':') + '::/56';
}
