// node --test perf/report.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { ENDPOINTS, render } from './report.mjs';

const trend = (p95, count) => ({ values: { 'p(95)': p95, count } });

function summary({ server = {}, samples = {}, failures = 0, replicas = '', firstRequestMs = 812.4 } = {}) {
  const metrics = { first_request: { values: { max: firstRequestMs, count: 1 } } };
  if (failures) metrics.check_failures = { values: { count: failures } };
  for (const { key } of ENDPOINTS) {
    const p95 = server[key] ?? 12.345;
    const count = samples[key] ?? 30;
    if (count === 0) continue;
    metrics[`server_${key}`] = { ...trend(p95, count), thresholds: { 'p(95)<100': { ok: p95 < 100 } } };
    metrics[`client_${key}`] = trend(p95 + 40, count);
  }
  return {
    conditions: { date: '2030-06-10T12:00:00.000Z', iterations: 30, pauseSeconds: 3.75, permitsPerMinute: 100, replicasBefore: replicas, commit: 'abc1234', targetMs: 100 },
    metrics,
  };
}

const row = (markdown, label) => markdown.split('\n').find(line => line.startsWith(`| ${label} |`));

test('each endpoint has its samples, both percentiles, the target and the verdict', () => {
  const { markdown, errors } = render(summary());

  assert.deepEqual(errors, []);
  assert.equal(ENDPOINTS.length, 5);
  for (const { label } of ENDPOINTS) assert.equal(row(markdown, label), `| ${label} | 30 | 12.3 | 52.3 | 100 | met |`);
});

test('an endpoint over the target says missed, and only that one', () => {
  const { markdown, errors } = render(summary({ server: { create_rental: 140 } }));

  assert.deepEqual(errors, []);
  assert.match(row(markdown, 'Create a rental'), /\| 140\.0 \| 180\.0 \| 100 \| missed \|$/);
  assert.match(row(markdown, 'Sign up a driver'), /\| met \|$/);
});

test('an endpoint with no samples is an error and not met', () => {
  const { markdown, errors } = render(summary({ samples: { return_rental: 0 } }));

  assert.match(row(markdown, 'Return'), /\| 0 \| – \| – \| 100 \| no samples \|$/);
  assert.equal(errors.length, 1);
  assert.match(errors[0], /Return/);
});

test('fewer samples than iterations is an error', () => {
  const { errors } = render(summary({ samples: { sign_up: 29 } }));

  assert.equal(errors.length, 1);
  assert.match(errors[0], /29 of 30/);
});

test('a failed request of the check is an error', () => {
  const { markdown, errors } = render(summary({ failures: 2 }));

  assert.equal(errors.length, 1);
  assert.match(markdown, /2 requests failed the check/);
});

test('the cold start is stated only when there was no replica before the first request', () => {
  const cold = render(summary({ replicas: '0', firstRequestMs: 27_345 })).markdown;
  const warm = render(summary({ replicas: '1' })).markdown;
  const unknown = render(summary()).markdown;

  assert.match(cold, /cold start: 27\.3 s/);
  assert.match(warm, /the instance was already running; cold start not measured in this run/);
  assert.doesNotMatch(warm, /cold start: /);
  assert.match(unknown, /replicas not read; cold start not measured in this run/);
});

test('the report states the date, the commit and the conditions', () => {
  const { markdown } = render(summary());

  assert.match(markdown, /2030-06-10T12:00:00\.000Z/);
  assert.match(markdown, /abc1234/);
  assert.match(markdown, /one virtual user/);
  assert.match(markdown, /30 iterations, 3\.75 s of pause/);
});

const firstIterationLine = markdown => markdown.split('\n').find(line => line.startsWith('First iteration'));

test('the times of the first iteration are reported apart and never in the table', () => {
  const data = summary();
  ENDPOINTS.forEach(({ key }, index) => { data.metrics[`warmup_${key}`] = { values: { max: 530 + index, count: 1 } }; });

  const { markdown, errors } = render(data);

  assert.deepEqual(errors, []);
  assert.equal(firstIterationLine(markdown), 'First iteration, not in the percentiles (server ms): Register a motorcycle 530.0; Sign up a driver 531.0; Create a rental 532.0; Simulate the return 533.0; Return 534.0.');
  for (const { label } of ENDPOINTS) assert.equal(row(markdown, label), `| ${label} | 30 | 12.3 | 52.3 | 100 | met |`);
});

test('an endpoint the first iteration did not get an answer from says so', () => {
  const data = summary();
  data.metrics.warmup_register_motorcycle = { values: { max: 530, count: 1 } };

  const { markdown, errors } = render(data);

  assert.deepEqual(errors, []);
  assert.match(firstIterationLine(markdown), /Register a motorcycle 530\.0; Sign up a driver no answer;/);
});

test('a summary with no time of the first iteration says so, and is not an error', () => {
  const { markdown, errors } = render(summary());

  assert.deepEqual(errors, []);
  assert.equal(firstIterationLine(markdown), 'First iteration, not in the percentiles: no time recorded.');
});

test('the conditions name the iteration that is not sampled', () => {
  assert.match(render(summary()).markdown, /one warm-up iteration that is not sampled/);
});
