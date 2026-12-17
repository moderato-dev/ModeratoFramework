import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { phaseTimer, formatDuration } from '../lib/phases.mjs';

const clock = (...times) => () => times.shift();

describe('phaseTimer', () => {
  test('a phase lasts until the next one starts', () => {
    const timer = phaseTimer(clock(0, 1000, 4000));
    timer.start('pack');
    timer.start('build');
    timer.stop();
    assert.deepEqual(timer.phases(), [{ name: 'pack', ms: 1000 }, { name: 'build', ms: 3000 }]);
  });
  test('stop without a running phase changes nothing', () => {
    const timer = phaseTimer(clock(0, 10));
    timer.start('pack');
    timer.stop();
    timer.stop();
    assert.deepEqual(timer.phases(), [{ name: 'pack', ms: 10 }]);
  });
  test('the summary lists each phase and the total, aligned', () => {
    const timer = phaseTimer(clock(0, 65_000, 70_000));
    timer.start('pack');
    timer.start('install');
    timer.stop();
    assert.equal(timer.summary(), 'Phase durations:\n  1m05s  pack\n     5s  install\n  1m10s  total');
  });
});

describe('formatDuration', () => {
  test('seconds below a minute', () => assert.equal(formatDuration(4_400), '4s'));
  test('minutes and zero-padded seconds above', () => assert.equal(formatDuration(125_600), '2m06s'));
});
