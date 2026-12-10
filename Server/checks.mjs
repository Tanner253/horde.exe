// checks.mjs - the cheap checks. Pure functions: no storage, no clock of their own.
// Each failure has a name; the name is what the client is told.

import { hmac, safeEqual, isInt } from './util.mjs';

// The game's clock: 30 ticks a second at speed 1, at most 3x speed.
export const TICK_RATE = 30;
export const MAX_SPEED = 3;
export const CLOCK_SLACK = 1.05;        // 5% for clock drift between the game and the server
export const CLOCK_GRACE_TICKS = 300;   // and ten seconds flat
export const TICKET_LIFE_MS = 3 * 60 * 60 * 1000;

// The other side of the clock: the game never runs below speed 1, so real time beyond the game time
// is pause. All numbers here are the owner's to change (Docs/RANKED.md section 5).
export const PAUSE_ALLOWANCE_MS = 10 * 60 * 1000;   // pause in a whole run, draft and tech screens included
export const START_GRACE_MS = 60 * 1000;            // from the ticket to the first tick
export const SLOW_SLACK = 1.05;                     // a game running up to 5% behind real time is not pausing
export const REPORT_SLACK_MS = 2000;                // latency of one report

// A claimed score is only a claim, but it is bounded by the ticks it was earned in. Far above what
// the score table of section 5.1 can pay (2000 a tick is 60,000 points a second, kept up for the whole run).
export const SCORE_PER_TICK = 2000;

// The replay budget for the verifier: a flat part and the slowest replay speed still accepted.
// Headless Chrome has not been measured yet; the native bench runs at 240 to 360 ticks a second.
export const REPLAY_BASE_MS = 60 * 1000;
export const REPLAY_MIN_TPS = 150;
export const replayBudgetMs = tick => REPLAY_BASE_MS + Math.ceil(tick / REPLAY_MIN_TPS * 1000);

// The game's own rules for a log (Game.Orders.cs: Order.Parse, LoadReplay, Game.PerTick, Game.LogCap). A log the
// game would refuse is refused here, before it costs the verifier a page load and a replay.
export const LOG_MAX_LINES = 200000;    // Game.LogCap
export const LOG_MAX_BYTES = 3 * 1024 * 1024;
export const LOG_MAX_FIELDS = 10;       // tick, op and up to 8 arguments (Order.Max)
export const LOG_OP_MAX = 49;           // ops 1 to 49 (Op.Count is 50; 0 is no order)
export const LOG_PER_TICK = 64;         // orders on one tick (Game.PerTick)
export const INT_MAX = 2147483647;
export const WAVE_MAX = 100000;
export const SCORE_MAX = 1e12;

// ---- address ----

const B58 = '123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz';

// Decode base58 (the Bitcoin alphabet Solana uses). Returns the bytes, or null when a character is not in it.
export function base58Decode(s) {
  if (typeof s !== 'string' || s.length === 0 || s.length > 64) return null;
  const bytes = [];                       // little-endian number
  for (let i = 0; i < s.length; i++) {
    let carry = B58.indexOf(s[i]);
    if (carry < 0) return null;
    for (let j = 0; j < bytes.length; j++) { carry += bytes[j] * 58; bytes[j] = carry & 255; carry >>= 8; }
    while (carry > 0) { bytes.push(carry & 255); carry >>= 8; }
  }
  for (let i = 0; i < s.length && s[i] === '1'; i++) bytes.push(0);   // each leading '1' is a zero byte
  return Uint8Array.from(bytes.reverse());
}

// A Solana address: base58 that decodes to exactly 32 bytes.
export function isAddress(s) {
  if (typeof s !== 'string' || s.length < 32 || s.length > 44) return false;
  const b = base58Decode(s);
  return b !== null && b.length === 32;
}

export const isDevice = s => typeof s === 'string' && /^[\x21-\x7e]{16,128}$/.test(s);
export const isBuildId = s => typeof s === 'string' && /^[A-Za-z0-9._-]{1,64}$/.test(s);
export const isSeasonId = s => typeof s === 'string' && /^[A-Za-z0-9._-]{1,32}$/.test(s);
export const isRunId = s => typeof s === 'string' && /^[0-9a-f]{24}$/.test(s);

// A state hash as the game sends it: a short string, or an integer (kept as its decimal string).
export function normHash(v) {
  if (isInt(v, -Number.MAX_SAFE_INTEGER, Number.MAX_SAFE_INTEGER)) return String(v);
  if (typeof v === 'string' && /^[A-Za-z0-9+/=_-]{1,128}$/.test(v)) return v;
  return null;
}

// ---- ticket ----

// The ticket string the client carries: a random id and a keyed tag, so a made-up id is refused
// before the database is asked.
export function ticketToken(key, id) {
  return id + '.' + hmac(key, 'tid:' + id).slice(0, 32);
}

// The id inside a ticket string, or null when it is malformed or its tag is wrong.
export function ticketId(key, token) {
  if (typeof token !== 'string' || !/^[0-9a-f]{32}\.[0-9a-f]{32}$/.test(token)) return null;
  const id = token.slice(0, 32);
  return safeEqual(token.slice(33), hmac(key, 'tid:' + id).slice(0, 32)) ? id : null;
}

// The signature over everything a ticket says.
export function signTicket(key, t) {
  return hmac(key, ['ticket', t.ticket, t.seed, t.season, t.rules, t.issuedAt, t.expiresAt, t.build, t.address].join('|'));
}

// Most ticks a run can have reached this long after its ticket was issued.
export function maxTicks(elapsedMs) {
  return Math.floor(Math.max(0, elapsedMs) / 1000 * TICK_RATE * MAX_SPEED * CLOCK_SLACK + CLOCK_GRACE_TICKS);
}

// Most points a run can hold at a tick.
export const maxScore = tick => tick * SCORE_PER_TICK;

// Pause in the stretch from the ticket's last report (or its issue) to a report of `tick` made now:
// the real time beyond what those ticks take at speed 1. Time saved at 2x or 3x inside the stretch
// hides pause inside it, but is not carried to the next stretch.
export function pauseIn(t, tick, now) {
  const real = now - (t.last_at ?? t.issued_at);
  const game = (tick - t.last_tick) / TICK_RATE * 1000;
  return Math.max(0, Math.ceil(real - game * SLOW_SLACK - REPORT_SLACK_MS));
}
const tooSlow = (t, tick, now) => t.paused_ms + pauseIn(t, tick, now) > PAUSE_ALLOWANCE_MS + START_GRACE_MS;

// May this ticket be used by this caller at all? `t` is the stored ticket row (or undefined).
export function checkTicket(t, { session, sigOk }) {
  if (!t) return 'no_ticket';
  if (!sigOk) return 'bad_signature';
  if (!session || t.session !== session) return 'wrong_session';
  if (t.state === 'abandoned') return 'ticket_abandoned';
  if (t.state !== 'active') return 'already_submitted';
  return null;
}

// Is the run still inside its ticket's life, on a build that is still allowed?
export function checkAlive(t, { now, buildState }) {
  if (now > t.expires_at) return 'expired';
  if (buildState !== 'active' && buildState !== 'grace') return 'build_retired';
  return null;
}

// A wave report: the next wave, later than the last, a score its ticks can hold, and neither faster
// nor slower than the server's clock allows.
export function checkWave(t, w, now) {
  if (w.wave !== t.last_wave + 1) return 'wave_order';
  if (w.tick <= t.last_tick) return 'wave_order';
  if (w.score > maxScore(w.tick)) return 'score_too_high';
  if (w.tick > maxTicks(now - t.issued_at)) return 'too_fast';
  if (tooSlow(t, w.tick, now)) return 'too_slow';
  return null;
}

// ---- the order log ----

// Lines of "tick,op,arg,..." separated by '\n': integers only (a minus sign is allowed on an
// argument, not on the tick or the op), ticks from 1 and never decreasing, ops 1 to LOG_OP_MAX, at most
// LOG_MAX_FIELDS fields on a line and LOG_PER_TICK lines on one tick. Returns { lines, lastTick } or { reason }.
export function checkLog(log) {
  if (typeof log !== 'string') return { reason: 'bad_log' };
  if (log.length > LOG_MAX_BYTES) return { reason: 'log_too_long' };
  const n = log.length;
  let lines = 0, lastTick = 0, onTick = 0, i = 0;
  while (i < n) {
    let field = 0, digits = 0, val = 0, neg = false, tick = 0;
    for (; ; i++) {
      const c = i < n ? log.charCodeAt(i) : 10;       // the end of the text ends the last line
      if (c >= 48 && c <= 57) {
        if (++digits > 10) return { reason: 'bad_log' };
        val = val * 10 + (c - 48);
      } else if (c === 45) {
        if (digits > 0 || neg || field < 2) return { reason: 'bad_log' };
        neg = true;
      } else if (c === 44 || c === 10) {
        if (digits === 0 || val > INT_MAX) return { reason: 'bad_log' };
        if (field === 0) tick = val;
        if (field === 1 && (val < 1 || val > LOG_OP_MAX)) return { reason: 'bad_log' };
        if (++field > LOG_MAX_FIELDS) return { reason: 'bad_log' };
        digits = 0; val = 0; neg = false;
        if (c === 10) break;
      } else return { reason: 'bad_log' };
    }
    i++;
    if (field < 2) return { reason: 'bad_log' };       // a tick alone is not an order
    if (tick < 1 || tick < lastTick) return { reason: 'bad_log' };
    onTick = tick === lastTick ? onTick + 1 : 1;
    if (onTick > LOG_PER_TICK) return { reason: 'bad_log' };
    lastTick = tick;
    if (++lines > LOG_MAX_LINES) return { reason: 'log_too_long' };
  }
  return { lines, lastTick };
}

// The final claim against the log, the wave reports and the server's clock.
// s: { wave, tick, score }, log: the result of checkLog.
export function checkSubmit(t, s, log, now) {
  if (log.reason) return log.reason;
  if (s.tick < log.lastTick) return 'tick_before_log';
  if (t.last_wave !== s.wave && t.last_wave !== s.wave - 1) return 'wave_mismatch';
  if (t.last_tick > s.tick) return 'wave_tick';
  if (t.last_score > s.score) return 'wave_score';
  if (s.score > maxScore(s.tick)) return 'score_too_high';
  if (s.tick > maxTicks(now - t.issued_at)) return 'too_fast';
  if (tooSlow(t, s.tick, now)) return 'too_slow';
  return null;
}
