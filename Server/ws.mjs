// ws.mjs - a minimal RFC 6455 WebSocket server on node:http 'upgrade' and node:crypto.
// Text messages only. No extensions, no subprotocols, no binary. Client frames must be masked.
// A message (all its fragments together) may carry at most MAX_PAYLOAD bytes.

import { createHash } from 'node:crypto';
import { EventEmitter } from 'node:events';

const GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
export const MAX_PAYLOAD = 16 * 1024;
const MAX_FRAGMENTS = 64;                 // pieces one message may come in
const MAX_BUFFERED = 8 * 1024 * 1024;     // unsent bytes before a reader that is too slow is dropped
const EMPTY = Buffer.alloc(0);
const REASONS = { 400: 'Bad Request', 403: 'Forbidden', 404: 'Not Found', 426: 'Upgrade Required', 429: 'Too Many Requests', 503: 'Service Unavailable' };
const utf8 = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true });

export function acceptKey(key) {
  return createHash('sha1').update(key + GUID).digest('base64');
}

// Answer an upgrade request with a plain HTTP error and hang up.
export function refuse(socket, status, text, extraHeaders = '') {
  if (socket.destroyed) return;
  const body = text + '\n';
  socket.end(`HTTP/1.1 ${status} ${REASONS[status] || 'Error'}\r\n${extraHeaders}Connection: close\r\n` +
    `Content-Type: text/plain; charset=utf-8\r\nContent-Length: ${Buffer.byteLength(body)}\r\n\r\n${body}`);
}

// Do the handshake. Returns a WsConn, or null after refusing.
export function upgrade(req, socket, head, opts = {}) {
  const h = req.headers;
  const key = h['sec-websocket-key'];
  const ok = req.method === 'GET' &&
    String(h.upgrade).toLowerCase() === 'websocket' &&
    /(^|,)\s*upgrade\s*(,|$)/i.test(String(h.connection)) &&
    typeof key === 'string' && /^[A-Za-z0-9+/]{22}==$/.test(key);
  if (!ok) { refuse(socket, 400, 'not a websocket handshake'); return null; }
  if (h['sec-websocket-version'] !== '13') {
    refuse(socket, 426, 'websocket version 13 only', 'Sec-WebSocket-Version: 13\r\n');
    return null;
  }
  // No Sec-WebSocket-Extensions and no Sec-WebSocket-Protocol in the answer: none are accepted.
  socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n' +
    `Sec-WebSocket-Accept: ${acceptKey(key)}\r\n\r\n`);
  return new WsConn(socket, head, opts);
}

// One server frame (never masked).
function frame(opcode, payload) {
  const n = payload.length;
  let head;
  if (n < 126) { head = Buffer.alloc(2); head[1] = n; }
  else if (n < 65536) { head = Buffer.alloc(4); head[1] = 126; head.writeUInt16BE(n, 2); }
  else { head = Buffer.alloc(10); head[1] = 127; head.writeUInt32BE(Math.floor(n / 2 ** 32), 2); head.writeUInt32BE(n >>> 0, 6); }
  head[0] = 0x80 | opcode;
  return Buffer.concat([head, payload]);
}

// Events: 'message' (string), 'frame' (any valid frame arrived, pongs included), 'close' (code), once.
export class WsConn extends EventEmitter {
  constructor(socket, head, { maxPayload = MAX_PAYLOAD, maxBuffered = MAX_BUFFERED } = {}) {
    super();
    this.socket = socket;
    this.max = maxPayload;
    this.maxBuffered = maxBuffered;
    this.buf = EMPTY;        // bytes not yet parsed
    this.frags = null;       // pieces of a fragmented message
    this.fragLen = 0;
    this.closing = false;    // a close frame was sent; nothing more is read or written
    this.gone = false;
    this.code = 1006;        // what 'close' reports: 1006 = the socket just dropped
    socket.setNoDelay(true); // turns are small and must not wait for Nagle
    socket.setTimeout(0);
    socket.on('data', (d) => this.#data(d));
    socket.on('error', () => socket.destroy());
    socket.on('end', () => socket.destroy());
    socket.on('close', () => { if (!this.gone) { this.gone = true; this.emit('close', this.code); } });
    if (head && head.length) socket.unshift(head);
  }

  get buffered() { return this.socket.writableLength; }
  onDrain(fn) { this.socket.once('drain', fn); }

  // Every frame goes out through here, pongs included: a peer that does not read what it is sent
  // is dropped once too much is waiting, whatever kind of frame it made the server write.
  #write(bytes) {
    if (this.socket.destroyed) return false;
    if (this.socket.writableLength > this.maxBuffered) { this.socket.destroy(); return false; }
    this.socket.write(bytes);
    return true;
  }

  send(text) {
    return !this.closing && this.#write(frame(0x1, Buffer.from(text, 'utf8')));
  }

  ping() {
    if (!this.closing) this.#write(frame(0x9, EMPTY));
  }

  // Send a close frame and hang up. The peer gets a second to finish before the socket is destroyed.
  close(code = 1000, reason = '') {
    if (this.closing || this.socket.destroyed) return;
    this.code = code;
    const text = Buffer.from(reason, 'utf8').subarray(0, 123);
    const payload = Buffer.alloc(2 + text.length);
    payload.writeUInt16BE(code, 0);
    text.copy(payload, 2);
    this.#hangUp(frame(0x8, payload));
  }

  destroy() { this.socket.destroy(); }

  #hangUp(closeFrame) {
    this.closing = true;
    this.buf = EMPTY;
    this.frags = null;
    if (this.socket.writableLength > this.maxBuffered) return this.socket.destroy();   // it is not reading: no goodbye
    this.socket.end(closeFrame);
    setTimeout(() => this.socket.destroy(), 1000).unref();
  }

  #data(chunk) {
    if (this.closing) return;
    this.buf = this.buf.length ? Buffer.concat([this.buf, chunk]) : chunk;
    while (!this.closing && this.buf.length >= 2) {
      const b0 = this.buf[0], b1 = this.buf[1];
      const fin = (b0 & 0x80) !== 0, op = b0 & 0x0f;
      let len = b1 & 0x7f, off = 2;
      if (b0 & 0x70) return this.close(1002, 'reserved bits');          // no extensions were agreed
      if (!(b1 & 0x80)) return this.close(1002, 'client frames must be masked');
      if (op >= 0x8 && (!fin || len > 125)) return this.close(1002, 'bad control frame');
      if (len === 126) {
        if (this.buf.length < 4) return;
        len = this.buf.readUInt16BE(2); off = 4;
      } else if (len === 127) {
        if (this.buf.length < 10) return;
        if (this.buf.readUInt32BE(2) !== 0) return this.close(1009, 'message too big');
        len = this.buf.readUInt32BE(6); off = 10;
      }
      // Refuse on the announced length, before the payload has been received.
      if (len > this.max || (op < 0x8 && this.fragLen + len > this.max)) return this.close(1009, 'message too big');
      if (this.buf.length < off + 4 + len) return;
      const mask = this.buf.subarray(off, off + 4);
      const payload = Buffer.from(this.buf.subarray(off + 4, off + 4 + len));   // a copy: buf moves on
      for (let i = 0; i < len; i++) payload[i] ^= mask[i & 3];
      this.buf = this.buf.subarray(off + 4 + len);
      this.#frame(op, fin, payload);
    }
  }

  #frame(op, fin, payload) {
    switch (op) {
      case 0x0:                                   // continuation
        if (!this.frags) return this.close(1002, 'continuation without a start');
        if (this.frags.length >= MAX_FRAGMENTS) return this.close(1008, 'too many fragments');
        this.frags.push(payload); this.fragLen += payload.length;
        if (fin) { const all = Buffer.concat(this.frags); this.frags = null; this.fragLen = 0; this.#text(all); }
        else this.emit('frame');
        return;
      case 0x1:                                   // text
        if (this.frags) return this.close(1002, 'new message inside a fragmented one');
        if (fin) return this.#text(payload);
        this.frags = [payload]; this.fragLen = payload.length;
        this.emit('frame');
        return;
      case 0x2:
        return this.close(1003, 'text only');
      case 0x8: {                                 // close: echo the code and hang up
        if (payload.length === 1) return this.close(1002, 'bad close frame');
        this.code = payload.length >= 2 ? payload.readUInt16BE(0) : 1005;
        return this.#hangUp(frame(0x8, payload.subarray(0, 2)));
      }
      case 0x9:                                   // ping: answer with the same payload
        this.emit('frame');
        if (!this.closing) this.#write(frame(0xA, payload));
        return;
      case 0xA:                                   // pong
        this.emit('frame');
        return;
      default:
        return this.close(1002, 'unknown opcode');
    }
  }

  #text(bytes) {
    let text;
    try { text = utf8.decode(bytes); } catch { return this.close(1007, 'not UTF-8'); }
    this.emit('frame');
    this.emit('message', text);
  }
}
