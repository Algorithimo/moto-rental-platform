// The load of the outbox baseline (issue #195): registrations of motorcycles of the cutoff year, so that each
// one produces a notification. One part per run of k6, started by perf/outbox-baseline.sh.
// PART names the part; COUNT alone is a burst of one user, RATE with SECONDS a steady rate.
import http from 'k6/http';
import exec from 'k6/execution';
import { sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';

const baseUrl = __ENV.BASE_URL;
const part = __ENV.PART;
const signedIn = { Authorization: `Bearer ${__ENV.TOKEN}` };
const rate = Number(__ENV.RATE || 0);
const seconds = Number(__ENV.SECONDS || 0);
const count = Number(__ENV.COUNT || 0);
// How long the state of the outbox is read: the whole part, with a little to spare
const watchSeconds = Number(__ENV.WATCH_SECONDS || seconds + 2);

const accepted = new Counter('accepted');
const failed = new Counter('failed');
const waiting = new Trend('waiting');
const age = new Trend('age');

export const options = {
  scenarios: {
    register: rate
      ? { executor: 'constant-arrival-rate', exec: 'register', rate, timeUnit: '1s', duration: `${seconds}s`, preAllocatedVUs: 20, maxVUs: 100 }
      : { executor: 'shared-iterations', exec: 'register', vus: 1, iterations: count, maxDuration: '5m' },
    watch: { executor: 'constant-vus', exec: 'watch', vus: 1, duration: `${watchSeconds}s` },
  },
  summaryTrendStats: ['max', 'count'],
};

// Each part has its own range of plates: the database of the run is new, so a counter is enough to be unique
const FIRST_PLATE = { warm: 0, low: 100000, high: 200000, burst: 300000 };
const LETTER = index => String.fromCharCode(65 + (index % 26));

function plate(number) {
  const digits = String(number % 100).padStart(2, '0');
  let rest = Math.floor(number / 100);
  const fifth = LETTER(rest);
  rest = Math.floor(rest / 26);
  return `${LETTER(rest / 676)}${LETTER(rest / 26)}${LETTER(rest)}${Math.floor(rest / 17576) % 10}${fifth}${digits}`;
}

export function register() {
  const number = exec.scenario.iterationInTest;
  const response = http.post(`${baseUrl}/api/admin/motorcycles`, JSON.stringify({
    identifier: `bl-${part}-${number}`, year: 2024, model: 'baseline', plate: plate(FIRST_PLATE[part] + number),
  }), { headers: { 'Content-Type': 'application/json', ...signedIn } });
  if (response.status === 201) {
    accepted.add(1);
  } else {
    failed.add(1);
    console.error(`${part}: registration answered ${response.status}`);
  }
}

export function watch() {
  const response = http.get(`${baseUrl}/health/outbox`, { headers: signedIn });
  if (response.status === 200) {
    waiting.add(response.json('waiting'));
    age.add(response.json('oldestAgeSeconds'));
  }
  sleep(0.2);
}

export function handleSummary({ metrics }) {
  return {
    stdout: JSON.stringify({
      accepted: metrics.accepted?.values.count ?? 0,
      failed: metrics.failed?.values.count ?? 0,
      dropped: metrics.dropped_iterations?.values.count ?? 0,
      largestWaiting: metrics.waiting?.values.max,
      largestAgeSeconds: metrics.age?.values.max,
    }),
  };
}
