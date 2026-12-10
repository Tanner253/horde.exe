// sim.mjs - a tiny deterministic stand-in for the game, used by the tests in place of the real build.
// The page (index.html) and Node import this same file, so both run the same simulation.
// 32-bit integer maths only: the result is the same bit for bit wherever it runs.
//
// The "game": a post with 100 health under attack. Every 10 ticks the horde bites; kills made since
// the last bite soften it. Orders: 1 = fire(n), 2 = repair(n), 3 = take the wave's bonus.
// A wave ends every WAVE_TICKS ticks; the run ends when the post falls.

export const WAVE_TICKS = 150;
export const MAX_TICKS = 60000;
export const OP_FIRE = 1, OP_REPAIR = 2, OP_BONUS = 3;

// xorshift32
function roll(s) {
  let x = s.rng;
  x ^= x << 13; x >>>= 0;
  x ^= x >>> 17;
  x ^= x << 5; x >>>= 0;
  s.rng = x;
  return x;
}

export function create(seed) {
  return { rng: (seed >>> 0) || 0x9e3779b9, tick: 0, wave: 1, hp: 100, supply: 20, score: 0, kills: 0, recent: 0, bonus: 0, dead: false, waves: [] };
}

// FNV-1a over the state, as 8 hex digits.
export function hashOf(s) {
  let h = 0x811c9dc5;
  for (const v of [s.rng, s.tick, s.wave, s.hp, s.supply, s.score, s.kills, s.recent, s.bonus]) {
    for (let i = 0; i < 4; i++) { h ^= (v >>> (i * 8)) & 255; h = Math.imul(h, 0x01000193) >>> 0; }
  }
  return h.toString(16).padStart(8, '0');
}

// Apply one order. An order the state cannot pay for, or does not know, does nothing.
export function apply(s, op, a) {
  if (op === OP_FIRE) {
    const n = Math.min(5, Math.max(1, a | 0));
    if (s.supply < n) return;
    s.supply -= n;
    const kills = n + roll(s) % (n + 1);
    s.kills += kills; s.recent += kills;
    s.score += kills * (1 + (s.wave >> 1));
  } else if (op === OP_REPAIR) {
    const n = Math.min(10, Math.max(1, a | 0));
    if (s.supply < n) return;
    s.supply -= n;
    s.hp = Math.min(100, s.hp + n * 2);
  } else if (op === OP_BONUS) {
    if (s.bonus >= s.wave) return;
    s.bonus = s.wave;
    s.score += 25 * s.wave;
  }
}

// Advance one tick.
export function step(s) {
  s.tick++;
  if (s.tick % 2 === 0 && s.supply < 60) s.supply++;
  if (s.tick % 10 === 0) {
    const bite = s.wave * 2 + roll(s) % 4 - Math.min(s.recent, s.wave * 2 + 2);
    s.recent = 0;
    if (bite > 0) s.hp -= bite;
    if (s.hp <= 0) { s.hp = 0; s.dead = true; return; }
  }
  if (s.tick % WAVE_TICKS === 0) {
    s.score += 300 * s.wave;
    s.waves.push({ wave: s.wave, tick: s.tick, hash: hashOf(s), score: s.score });
    s.wave++;
  }
}

export function resultOf(s) {
  return { ok: s.dead, wave: s.wave, tick: s.tick, score: s.score, hash: hashOf(s), waves: s.waves };
}

// Replay an order log ("tick,op,arg" lines). An order stamped T runs at the start of tick T.
// until (as the real game): the claimed last tick; a run still going past it stops there as failed.
export function simulate(seed, log, until = 0) {
  const orders = String(log || '').split('\n').filter(Boolean).map(l => l.split(',').map(Number));
  const s = create(seed);
  let i = 0;
  while (!s.dead && s.tick < MAX_TICKS) {
    const t = s.tick + 1;
    while (i < orders.length && orders[i][0] <= t) { apply(s, orders[i][1], orders[i][2] || 0); i++; }
    step(s);
    if (until > 0 && !s.dead && s.tick > until) return { ok: false, error: 'the run went on past the claimed tick ' + until };
  }
  return resultOf(s);
}

// An honest player: plays the game tick by tick and writes down its orders.
// skill 0 does nothing; higher fires more often and repairs.
export function play(seed, skill = 2) {
  const s = create(seed);
  const lines = [];
  const order = (op, a) => { lines.push(`${s.tick + 1},${op},${a}`); apply(s, op, a); };
  while (!s.dead && s.tick < MAX_TICKS) {
    const t = s.tick + 1;
    if (skill >= 1 && t % 10 === 5 && s.supply >= 3) order(OP_FIRE, skill >= 2 ? 4 : 3);
    if (skill >= 2 && s.hp < 50 && s.supply >= 5 && t % 7 === 0) order(OP_REPAIR, 5);
    if (skill >= 3 && s.bonus < s.wave && t % WAVE_TICKS === 20) order(OP_BONUS, 0);
    step(s);
  }
  return { log: lines.join('\n'), result: resultOf(s) };
}
