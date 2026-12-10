// Unit tests for the pure pieces: base58, the log scanner, the clock rule, network prefixes, buckets,
// and the fake game agreeing with itself.

import test from 'node:test';
import assert from 'node:assert/strict';
import { base58Decode, isAddress, checkLog, maxTicks, maxScore, pauseIn, replayBudgetMs, checkWave, checkSubmit, ticketToken, ticketId, normHash, LOG_MAX_LINES } from '../checks.mjs';
import { netPrefix, safeEqual } from '../util.mjs';
import { createLimiter } from '../ratelimit.mjs';
import { base58Encode } from '../testkit/helpers.mjs';
import { play, simulate } from '../testkit/fakegame/sim.mjs';

test('base58: decodes what it should and nothing else', () => {
  assert.deepEqual([...base58Decode('2g')], [0x61]);                               // "a"
  assert.deepEqual(Buffer.from(base58Decode('StV1DL6CwTryKyV')).toString(), 'hello world');
  assert.deepEqual([...base58Decode('111')], [0, 0, 0]);
  assert.equal(base58Decode('0OIl'), null);
  assert.equal(base58Decode(''), null);
  for (let i = 0; i < 50; i++) {
    const bytes = Buffer.from(Array.from({ length: 32 }, (_, j) => (i * 37 + j * 101 + (j < i % 4 ? 0 : 1) * 13) & 255));
    if (i % 5 === 0) bytes[0] = 0;
    assert.deepEqual(Buffer.from(base58Decode(base58Encode(bytes))), bytes);
    assert.equal(isAddress(base58Encode(bytes)), true);
  }
  assert.equal(isAddress('TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5DA'), true);       // the SPL token program
  assert.equal(isAddress('TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5D'), false);        // one character short: 31 bytes
});

test('order log: well-formed logs pass and report their last tick', () => {
  assert.deepEqual(checkLog(''), { lines: 0, lastTick: 0 });
  assert.deepEqual(checkLog('5,1'), { lines: 1, lastTick: 5 });
  assert.deepEqual(checkLog('5,1\n'), { lines: 1, lastTick: 5 });
  assert.deepEqual(checkLog('1,3,0\n7,1,-4,12\n7,2,5\n2147483647,49'), { lines: 4, lastTick: 2147483647 });
  assert.deepEqual(checkLog('5,1,2147483648'), { reason: 'bad_log' });
  assert.deepEqual(checkLog(7), { reason: 'bad_log' });
  const many = Array.from({ length: LOG_MAX_LINES }, (_, i) => `${i + 1},1`).join('\n');
  assert.equal(checkLog(many).lines, LOG_MAX_LINES);
  assert.deepEqual(checkLog(many + '\n999999,1'), { reason: 'log_too_long' });
  assert.deepEqual(checkLog('1,1,'.padEnd(3 * 1024 * 1024 + 1, '1')), { reason: 'log_too_long' });
});

test('order log: what the game itself would refuse is refused', () => {
  // The game's rules (Game.Orders.cs): ticks from 1, ops 1 to 49, at most 8 arguments, at most 64 orders a tick.
  for (const log of ['0,1', '0,3,0\n7,1', '5,0', '5,50', '5,99', '5,-1', '5,-3,1', '5,1,1,2,3,4,5,6,7,8,9']) assert.deepEqual(checkLog(log), { reason: 'bad_log' }, log);
  assert.deepEqual(checkLog('5,1,1,2,3,4,5,6,7,8'), { lines: 1, lastTick: 5 });
  const tick = (t, n) => Array.from({ length: n }, () => `${t},41`);
  assert.deepEqual(checkLog([...tick(5, 64), ...tick(6, 64)].join('\n')), { lines: 128, lastTick: 6 });
  assert.deepEqual(checkLog([...tick(5, 65)].join('\n')), { reason: 'bad_log' });
  assert.deepEqual(checkLog([...tick(4, 1), ...tick(5, 65)].join('\n')), { reason: 'bad_log' });
  assert.deepEqual(checkLog(tick(9, 5000).join('\n')), { reason: 'bad_log' });
});

test('server clock: 90 ticks a second, 5% slack, 300 ticks flat', () => {
  assert.equal(maxTicks(0), 300);
  assert.equal(maxTicks(1000), 394);
  assert.equal(maxTicks(600000), 57000);          // ten minutes
  assert.equal(maxTicks(-5000), 300);
});

test('server clock, the other way: pause is the real time beyond the ticks at speed 1, counted report by report', () => {
  const t = { issued_at: 1000000, last_at: null, last_wave: 0, last_tick: 0, last_score: 0, paused_ms: 0 };
  // 300 ticks are 10 s of game: with 5% and 2 s of slack, 12.5 s of real time is no pause at all.
  assert.equal(pauseIn(t, 300, t.issued_at + 12500), 0);
  assert.equal(pauseIn(t, 300, t.issued_at + 72500), 60000);
  assert.equal(pauseIn(t, 300, t.issued_at + 2000), 0);                 // ahead of 1x (2x, 3x) is never negative pause
  // From the last report on, not from the ticket.
  const later = { ...t, last_at: t.issued_at + 500000, last_tick: 9000, last_wave: 3, paused_ms: 600000 };
  assert.equal(pauseIn(later, 9300, later.last_at + 12500), 0);
  assert.equal(checkWave(later, { wave: 4, tick: 9300, score: 0 }, later.last_at + 12500), null);
  // Ten minutes of allowance and one of grace: 600 s used, 60 s more is the last that passes.
  assert.equal(checkWave(later, { wave: 4, tick: 9300, score: 0 }, later.last_at + 72500), null);
  assert.equal(checkWave(later, { wave: 4, tick: 9300, score: 0 }, later.last_at + 72501), 'too_slow');
  assert.equal(checkSubmit(later, { wave: 4, tick: 9300, score: 0 }, { lines: 0, lastTick: 0 }, later.last_at + 72501), 'too_slow');
});

test('score bound and replay budget', () => {
  assert.equal(maxScore(0), 0);
  assert.equal(maxScore(150), 300000);
  const t = { issued_at: 0, last_at: null, last_wave: 0, last_tick: 0, last_score: 0, paused_ms: 0 };
  assert.equal(checkWave(t, { wave: 1, tick: 150, score: 300001 }, 5000), 'score_too_high');
  assert.equal(checkSubmit(t, { wave: 0, tick: 0, score: 1 }, { lines: 0, lastTick: 0 }, 0), 'score_too_high');
  assert.equal(checkSubmit(t, { wave: 0, tick: 0, score: 0 }, { lines: 0, lastTick: 0 }, 0), null);
  // A minute flat, and no slower than 150 ticks a second: the longest run a ticket allows gets under two hours.
  assert.equal(replayBudgetMs(0), 60000);
  assert.equal(replayBudgetMs(9000), 120000);
  assert.ok(replayBudgetMs(maxTicks(3 * 3600 * 1000)) < 2 * 3600 * 1000);
});

test('ticket strings: the tag is checked, in constant time', () => {
  const key = 'k'.repeat(32), id = 'ab'.repeat(16);
  const token = ticketToken(key, id);
  assert.equal(ticketId(key, token), id);
  assert.equal(ticketId('another key 0123456789', token), null);
  assert.equal(ticketId(key, token.slice(0, -1) + (token.endsWith('0') ? '1' : '0')), null);
  assert.equal(ticketId(key, id), null);
  assert.equal(ticketId(key, null), null);
  assert.equal(ticketId(key, { toString: () => token }), null);
  assert.equal(safeEqual('a', 'a'), true);
  assert.equal(safeEqual('a', 'ab'), false);
  assert.equal(safeEqual('a', undefined), false);
  assert.equal(normHash(12345), '12345');
  assert.equal(normHash('ab12'), 'ab12');
  assert.equal(normHash('has space'), null);
  assert.equal(normHash(1.5), null);
});

test('network prefix: /24 for IPv4, /56 for IPv6', () => {
  assert.equal(netPrefix('203.0.113.77'), '203.0.113.0/24');
  assert.equal(netPrefix('::ffff:203.0.113.77'), '203.0.113.0/24');
  assert.equal(netPrefix('::ffff:cb00:714d'), '203.0.113.0/24');
  assert.equal(netPrefix('2001:db8:abcd:12::1'), '2001:db8:abcd:0::/56');
  assert.equal(netPrefix('2001:db8:abcd:1234::1'), '2001:db8:abcd:1200::/56');
  assert.equal(netPrefix('2001:db8:abcd:12ff:1:2:3:4'), '2001:db8:abcd:1200::/56');
  assert.equal(netPrefix('2001:0db8:abcd:ffff:ffff:ffff:ffff:ffff'), '2001:db8:abcd:ff00::/56');
  assert.equal(netPrefix('2001:db8::1'), '2001:db8:0:0::/56');
  assert.equal(netPrefix('::1'), '0:0:0:0::/56');
  assert.equal(netPrefix('fe80::1%eth0'), 'fe80:0:0:0::/56');
  assert.equal(netPrefix('not an ip'), 'unknown');
  assert.equal(netPrefix(undefined), 'unknown');
});

test('token buckets: all named buckets or none, refill with time', () => {
  let t = 0;
  const lim = createLimiter(() => t);
  const a = ['a', 2, 60], b = ['b', 1, 60];
  assert.equal(lim.take([a, b]), 0);
  assert.equal(lim.take([a, b]), 1);              // b is empty: a second to wait, and a is not charged
  assert.equal(lim.take([a]), 0);
  assert.equal(lim.take([a]), 1);
  t += 1000;
  assert.equal(lim.take([a, b]), 0);
});

test('fake game: the replay of a played log gives the played result, and a changed log does not', () => {
  for (const seed of [0, 1, 7, 123456789, 4294967295]) {
    for (const skill of [0, 1, 2, 3]) {
      const { log, result } = play(seed, skill);
      assert.deepEqual(simulate(seed, log), result);
      assert.equal(result.ok, true);
      assert.equal(result.waves.length, result.wave - 1);
      if (skill > 0) {
        const lines = log.split('\n');
        lines.splice(2, 1);
        assert.notEqual(simulate(seed, lines.join('\n')).hash, result.hash);
        assert.notEqual(simulate(seed + 1, log).hash, result.hash);
      }
    }
  }
});
