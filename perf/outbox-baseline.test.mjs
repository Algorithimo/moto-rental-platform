// node --test perf/outbox-baseline.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { percentile, render } from './outbox-baseline.mjs';

const event = (changes = {}) => ({ sentMs: 100, notifiedMs: 150, attempts: 1, published: 1, notifications: 1, ...changes });

const part = (changes = {}) => ({
  name: 'Steady', load: '2 per second for 60 s', accepted: 2, failed: 0, dropped: 0,
  largestWaiting: 3, largestAgeSeconds: 1, drainMs: null,
  events: [event(), event({ sentMs: 900, notifiedMs: 950 })],
  ...changes,
});

const data = (parts = [part()]) => ({
  conditions: { Date: '2026-01-01' }, parts, orphanNotifications: 0,
  idle: { seconds: 60, statements: 240, rounds: 60 },
});

test('percentile of a known list is the value of the nearest rank', () => {
  const hundred = Array.from({ length: 100 }, (_, index) => 100 - index);
  assert.equal(percentile(hundred, 50), 50);
  assert.equal(percentile(hundred, 95), 95);
  assert.equal(percentile(hundred, 100), 100);
  assert.equal(percentile([7], 95), 7);
});

test('percentile of an empty list is an error, not a zero', () => {
  assert.throws(() => percentile([], 50), /no values/);
});

test('a complete run has no errors and states the three numbers of each delay', () => {
  const { markdown, errors } = render(data());
  assert.deepEqual(errors, []);
  assert.match(markdown, /\| Steady \| 2 per second for 60 s \| 2 \| 100 \/ 900 \/ 900 \| 150 \/ 950 \/ 950 \| 3 \| 1 \| – \|/);
  assert.match(markdown, /240 statements.*60 rounds.*60 s/);
  assert.match(markdown, /- Date: 2026-01-01/);
});

test('the time to empty the line is shown in seconds for the part that has it', () => {
  assert.match(render(data([part({ drainMs: 1234 })])).markdown, /\| 3 \| 1 \| 1\.23 \|/);
});

test('an event not sent fails the run', () => {
  const { errors } = render(data([part({ events: [event(), event({ sentMs: null, notifiedMs: null, attempts: 0, published: 0, notifications: 0 })] })]));
  assert.ok(errors.some(error => /Steady: 1 events not sent/.test(error)), errors.join('; '));
});

test('an event published twice, tried twice or notified twice fails the run', () => {
  for (const [changes, expected] of [
    [{ published: 2 }, /not published exactly once/],
    [{ attempts: 2 }, /not tried exactly once/],
    [{ notifications: 2 }, /without exactly one notification/],
  ]) {
    const { errors } = render(data([part({ events: [event(), event(changes)] })]));
    assert.ok(errors.some(error => expected.test(error)), errors.join('; '));
  }
});

test('an empty part is an error, not a zero', () => {
  const { markdown, errors } = render(data([part({ accepted: 0, events: [] })]));
  assert.ok(errors.some(error => /Steady: no events/.test(error)), errors.join('; '));
  assert.doesNotMatch(markdown, /0 \/ 0 \/ 0/);
});

test('a refused or a dropped registration, a lost event and an orphan notification fail the run', () => {
  assert.ok(render(data([part({ failed: 1 })])).errors.some(error => /1 registrations not answered 201/.test(error)));
  assert.ok(render(data([part({ dropped: 2 })])).errors.some(error => /2 registrations not sent by k6/.test(error)));
  assert.ok(render(data([part({ accepted: 3 })])).errors.some(error => /3 registrations accepted and 2 events/.test(error)));
  assert.ok(render({ ...data(), orphanNotifications: 1 }).errors.some(error => /1 notifications of no event/.test(error)));
});

test('a run with no part or with no statement while idle is incomplete', () => {
  assert.ok(render(data([])).errors.some(error => /no parts/.test(error)));
  assert.ok(render({ ...data(), idle: { seconds: 60, statements: 0, rounds: 0 } }).errors.some(error => /no statement/.test(error)));
  assert.ok(render({ ...data(), idle: { seconds: 60, statements: 55, rounds: 0 } }).errors.some(error => /no statement/.test(error)));
});
