// The two lists of motorcycles and the plans, with 1, 10 and 50 clients that ask again as soon as they are answered.
// Same source of the server time as perf/response-time.js: the header Server-Timing.
import http from 'k6/http';
import { Trend, Counter } from 'k6/metrics';

const paths = {
  available: '/api/motorcycles/available', admin: '/api/admin/motorcycles', plans: '/api/rentals/plans',
  available100: '/api/motorcycles/available?pageSize=100',
};
const signedIn = { headers: { Authorization: `Bearer ${__ENV.TOKEN}` } };
const seconds = Number(__ENV.SECONDS || 4), clients = (__ENV.CLIENTS || '1,10,50').split(',').map(Number);
const lists = (__ENV.LISTS || 'available,admin,plans').split(',');
const server = new Trend('server', true), wrong = new Counter('wrong');
const cells = lists.flatMap(list => clients.map(vus => ({ name: `${list}_${vus}`, list, vus })));

export const options = {
  scenarios: { warmup: { executor: 'constant-vus', vus: Math.min(10, Math.max(...clients)), duration: '4s', gracefulStop: '1s', exec: 'warmup' } },
  thresholds: { wrong: ['count==0'] },
  summaryTrendStats: ['med', 'p(95)', 'max', 'count'],
};
cells.forEach(({ name, list, vus }, i) => {
  options.scenarios[name] = { executor: 'constant-vus', vus, duration: `${seconds}s`, gracefulStop: '1s', startTime: `${5 + i * (seconds + 1)}s`, env: { LIST: list } };
  options.thresholds[`server{scenario:${name}}`] = ['max>=0'];
  options.thresholds[`http_req_duration{scenario:${name}}`] = ['max>=0'];
});

export function warmup() { for (const list of lists) http.get(__ENV.BASE_URL + paths[list], signedIn); }

export default function () {
  const response = http.get(__ENV.BASE_URL + paths[__ENV.LIST], signedIn);
  const timing = /dur=([\d.]+)/.exec(response.headers['Server-Timing'] || '');
  if (response.status !== 200 || !timing) wrong.add(1); else server.add(Number(timing[1]));
}

export function handleSummary({ metrics }) {
  const f = v => (v === undefined ? '-' : v.toFixed(1));
  return { stdout: cells.map(({ name, list, vus }) => {
    const s = metrics[`server{scenario:${name}}`].values, c = metrics[`http_req_duration{scenario:${name}}`].values;
    return [__ENV.LABEL, list, vus, s.count, f(s.count / seconds), f(s.med), f(s['p(95)']), f(s.max), f(c.med), f(c['p(95)']), metrics.wrong?.values.count ?? 0].join('\t');
  }).join('\n') + '\n' };
}
