// ratelimit.mjs - token buckets in memory. One bucket per key; a request takes one token from
// every bucket it names, or from none of them.

const MAX_BUCKETS = 200000;

export function createLimiter(now) {
  const buckets = new Map();

  function level(key, burst, perMin, t) {
    let b = buckets.get(key);
    if (!b) { b = { tokens: burst, at: t }; buckets.set(key, b); }
    const dt = Math.max(0, t - b.at);
    b.tokens = Math.min(burst, b.tokens + dt / 60000 * perMin);
    b.at = t;
    return b;
  }

  // wanted: [[key, burst, perMinute], ...]. Returns 0 when allowed, else the seconds to wait.
  function take(wanted) {
    const t = now();
    if (buckets.size > MAX_BUCKETS) sweep();
    let wait = 0;
    const found = wanted.map(([key, burst, perMin]) => {
      const b = level(key, burst, perMin, t);
      if (b.tokens < 1) wait = Math.max(wait, Math.ceil((1 - b.tokens) / perMin * 60));
      return b;
    });
    if (wait > 0) return wait;
    for (const b of found) b.tokens -= 1;
    return 0;
  }

  // Forget buckets nobody has touched for ten minutes (they have refilled by then at every size used here).
  function sweep() {
    const t = now();
    for (const [key, b] of buckets) if (t - b.at > 600000) buckets.delete(key);
    if (buckets.size > MAX_BUCKETS) buckets.clear();
  }

  return { take, sweep, size: () => buckets.size };
}
