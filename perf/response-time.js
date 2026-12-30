// Measures the response time of the happy path (issue #138, NFR-16, ADR 0010). One virtual user, not a load test.
// Run with k6: see perf/README.md. The server time of each answer comes from its Server-Timing header.
import http from 'k6/http';
import encoding from 'k6/encoding';
import exec from 'k6/execution';
import { sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';

const endpoints = JSON.parse(open('./endpoints.json'));

// Since #29 one person is one driver, so each iteration has a person of its own: the test issuer gives the tokens
const issuerUrl = (__ENV.ISSUER_URL || '').replace(/\/+$/, '');
const tokenOf = (role, person) => http.get(`${issuerUrl}/token?role=${role}&sub=${person}`, { tags: { name: 'token' } }).body;

const baseUrl = (__ENV.BASE_URL || '').replace(/\/+$/, '');
const targetMs = Number(__ENV.TARGET_MS || 100);
const iterations = Number(__ENV.ITERATIONS || 30);
const permitsPerMinute = Number(__ENV.PERMITS_PER_MINUTE || 100);
const summaryPath = __ENV.SUMMARY_PATH || 'summary.json';
// Each iteration sends one request per endpoint and the licence photo (#57); the pause alone keeps the run at 80% of
// the limit of the API.
const pauseSeconds = (60 * (endpoints.length + 1)) / (permitsPerMinute * 0.8);

const server = {};
const client = {};
const warmup = {};
const thresholds = { check_failures: ['count==0'] };
for (const { key } of endpoints) {
  server[key] = new Trend(`server_${key}`, true);
  client[key] = new Trend(`client_${key}`, true);
  warmup[key] = new Trend(`warmup_${key}`, true);
  thresholds[`server_${key}`] = [`p(95)<${targetMs}`];
}
const failures = new Counter('check_failures');
const firstRequest = new Trend('first_request', true);

export const options = {
  scenarios: { happy_path: { executor: 'shared-iterations', vus: 1, iterations, maxDuration: '30m' } },
  setupTimeout: '5m',
  summaryTrendStats: ['min', 'med', 'p(95)', 'max', 'count'],
  thresholds,
};

// The first request is timed apart: with no replica running it waits for one to start.
export function setup() {
  if (!baseUrl) exec.test.abort('BASE_URL is required');
  if (!issuerUrl) exec.test.abort('ISSUER_URL is required, the address of docs/tools/test-issuer.mjs: see perf/README.md');
  if (!(targetMs > 0 && iterations > 0 && permitsPerMinute > 0)) exec.test.abort('TARGET_MS, ITERATIONS and PERMITS_PER_MINUTE must be numbers above zero');
  const started = Date.now();
  let status = 0;
  while (status !== 200 && Date.now() - started < 180000) {
    if (status !== 0) sleep(2);
    status = http.get(`${baseUrl}/health/ready`, { timeout: '120s' }).status || -1;
  }
  if (status !== 200) exec.test.abort(`/health/ready did not answer 200 in three minutes; last status ${status}`);
  firstRequest.add(Date.now() - started);
  // what makes the values of this run different from those of another one
  const run = Date.now().toString(36);
  // One iteration before the sampled ones, so that the percentiles are of a running instance (D20): what the
  // application does only once is paid here. Paced as any other iteration.
  happyPath(`perf-${run}-warmup`, true);
  sleep(pauseSeconds);
  return { run };
}

/**
 * Sends one request of the path and keeps its times; null when the answer is not the one expected. A request of
 * the warm-up iteration is no sample and judges nothing: its server time is kept apart.
 */
function measured(key, path, body, token, warming) {
  const { status: expected } = endpoints.find(endpoint => endpoint.key === key);
  const response = http.post(baseUrl + path, JSON.stringify(body), {
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    tags: { name: key },
  });
  const timing = /(?:^|,\s*)app;dur=(\d+(?:\.\d+)?)/.exec(response.headers['Server-Timing'] || '');
  if (response.status !== expected || !timing) {
    if (!warming) failures.add(1);
    console.error(`${warming ? 'warm-up, ' : ''}${key}: status ${response.status} (expected ${expected}), Server-Timing ${timing ? 'present' : 'missing'}`);
    return null;
  }
  if (warming) {
    warmup[key].add(Number(timing[1]));
  } else {
    server[key].add(Number(timing[1]));
    client[key].add(response.timings.duration);
  }
  return response.json();
}

// A whole PNG of one pixel: the content of a licence photo is checked (#24)
const PNG = encoding.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==');

/** A rental asks for the photo (#57). Not one of the endpoints measured; false when it is not accepted. */
function sendPhoto(driver, token, warming) {
  const response = http.post(`${baseUrl}/api/drivers/${driver}/cnh-image`, { file: http.file(PNG, 'licence.png', 'image/png') }, {
    headers: { Authorization: `Bearer ${token}` },
    tags: { name: 'licence_photo' },
  });
  if (response.status === 200) return true;
  if (!warming) failures.add(1);
  console.error(`${warming ? 'warm-up, ' : ''}licence photo: status ${response.status} (expected 200)`);
  return false;
}

const LETTERS = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ';
const DIGITS = '0123456789';
const random = (from, length) => Array.from({ length }, () => from[Math.floor(Math.random() * from.length)]).join('');

// "perf-" marks what a run leaves in the database: the API cannot delete drivers or rentals
function happyPath(unique, warming) {
  const driverToken = tokenOf('driver', unique);
  const send = (key, path, body, token = driverToken) => measured(key, path, body, token, warming);
  const motorcycle = send('register_motorcycle', '/api/admin/motorcycles', {
    identifier: unique, year: 2024, model: 'perf model',
    plate: random(LETTERS, 3) + random(DIGITS, 1) + random(LETTERS, 1) + random(DIGITS, 2),
  }, tokenOf('admin', 'administrator'));
  if (!motorcycle) return;
  const driver = send('sign_up', '/api/drivers', {
    name: 'perf driver', cnpj: random(DIGITS, 14), birthDate: '1990-05-15',
    cnhNumber: random(DIGITS, 11), cnhType: 'A',
  });
  if (!driver || !sendPhoto(driver.data.id, driverToken, warming)) return;
  const rental = send('create_rental', '/api/rentals', { motorcycleId: motorcycle.data.id, plan: 'Days7' });
  if (!rental) return;
  const back = { returnDate: rental.data.expectedEndDate };
  if (!send('simulate_return', `/api/rentals/${rental.data.id}/simulate-return`, back)) return;
  send('return_rental', `/api/rentals/${rental.data.id}/return`, back);
}

export default function ({ run }) {
  happyPath(`perf-${run}-${exec.scenario.iterationInTest}`, false);
  sleep(pauseSeconds);
}

export function handleSummary(data) {
  const conditions = {
    date: new Date().toISOString(),
    targetMs,
    iterations,
    permitsPerMinute,
    pauseSeconds,
    replicasBefore: __ENV.REPLICAS_BEFORE || '',
    commit: __ENV.IMAGE_COMMIT || '',
  };
  // no address in the file: it is kept as an artifact of a public repository
  const lines = endpoints.map(({ key }) => {
    const values = data.metrics[`server_${key}`]?.values;
    return values ? `${key}: server p95 ${values['p(95)'].toFixed(1)} ms, ${values.count} samples` : `${key}: no samples`;
  });
  return {
    stdout: `\n${lines.join('\n')}\n`,
    [summaryPath]: JSON.stringify({ conditions, metrics: data.metrics }, null, 2),
  };
}
