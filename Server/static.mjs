// static.mjs - serve a game build directory for local play (env HORDE_WEB).
// GET and HEAD only, nothing outside the directory, no dotfiles. A .br or .gz file is sent as it
// is with Content-Encoding set and the type of the file inside, which is what the Unity loader expects.

import { createReadStream } from 'node:fs';
import { stat, realpath } from 'node:fs/promises';
import { resolve, sep, extname } from 'node:path';

const TYPES = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8', '.json': 'application/json; charset=utf-8', '.wasm': 'application/wasm',
  '.data': 'application/octet-stream', '.bundle': 'application/octet-stream', '.unityweb': 'application/octet-stream',
  '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.gif': 'image/gif', '.webp': 'image/webp',
  '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.txt': 'text/plain; charset=utf-8', '.map': 'application/json; charset=utf-8',
  '.mp3': 'audio/mpeg', '.ogg': 'audio/ogg', '.wav': 'audio/wav', '.mp4': 'video/mp4', '.webm': 'video/webm',
  '.woff': 'font/woff', '.woff2': 'font/woff2', '.ttf': 'font/ttf',
};
const ENCODINGS = { '.br': 'br', '.gz': 'gzip' };

// Content-Type and Content-Encoding for a file name.
export function headersFor(name) {
  const lower = name.toLowerCase();
  const enc = ENCODINGS[extname(lower)];
  const inner = enc ? lower.slice(0, -extname(lower).length) : lower;
  const h = { 'Content-Type': TYPES[extname(inner)] || 'application/octet-stream' };
  if (enc) h['Content-Encoding'] = enc;
  return h;
}

// Returns an async handler (req, res, url) -> true when it answered.
export async function createStatic(dir) {
  const root = await realpath(resolve(dir));
  const plain = (res, status, text) => {
    res.writeHead(status, { 'Content-Type': 'text/plain; charset=utf-8', 'Content-Length': Buffer.byteLength(text), 'X-Content-Type-Options': 'nosniff' });
    res.end(text);
    return true;
  };

  return async function serve(req, res, url) {
    if (req.method !== 'GET' && req.method !== 'HEAD') return false;
    let path;
    try { path = decodeURIComponent(url.pathname); } catch { return plain(res, 400, 'bad path\n'); }
    // No NUL, no backslash, no drive letters, no dot-segments, no dotfiles.
    if (/[\0\\:]/.test(path) || path.split('/').some(p => p === '..' || p.startsWith('.'))) return plain(res, 404, 'not found\n');
    let file = resolve(root, '.' + path);
    if (file !== root && !file.startsWith(root + sep)) return plain(res, 404, 'not found\n');
    try {
      let st = await stat(file);
      if (st.isDirectory()) { file = resolve(file, 'index.html'); st = await stat(file); }
      if (!st.isFile()) return plain(res, 404, 'not found\n');
      // A link inside the directory must not lead out of it.
      const real = await realpath(file);
      if (real !== root && !real.startsWith(root + sep)) return plain(res, 404, 'not found\n');
      res.writeHead(200, { ...headersFor(file), 'Content-Length': st.size, 'Cache-Control': 'no-cache', 'X-Content-Type-Options': 'nosniff' });
      if (req.method === 'HEAD') { res.end(); return true; }
      const stream = createReadStream(real);
      stream.on('error', () => res.destroy());
      stream.pipe(res);
      return true;
    } catch {
      return plain(res, 404, 'not found\n');
    }
  };
}
