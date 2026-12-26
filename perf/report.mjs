// Turns the summary that response-time.js writes into the report of the measurement, in Markdown.
// Usage: node perf/report.mjs <summary.json>
// Exit code 1 when the measurement is not complete (an endpoint without all its samples, a request that failed
// the check). A missed target is not an error here: k6 is what fails the run for it.
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

export const ENDPOINTS = JSON.parse(readFileSync(new URL('./endpoints.json', import.meta.url), 'utf8'));

const ms = value => value.toFixed(1);

function coldStart({ metrics, conditions }) {
  const first = metrics.first_request?.values.max;
  if (first === undefined) return 'First request: not timed.';
  const seconds = (first / 1000).toFixed(1);
  if (conditions.replicasBefore === '0') return `No replica was running before the first request. cold start: ${seconds} s.`;
  const why = conditions.replicasBefore === '' ? 'number of replicas not read' : 'the instance was already running';
  return `First request answered in ${seconds} s; ${why}; cold start not measured in this run.`;
}

// The first iteration of the path pays what the application does only once: it is shown, and judges nothing (D20).
function firstIteration(metrics) {
  const times = ENDPOINTS.map(({ key }) => metrics[`warmup_${key}`]?.values.max);
  if (times.every(time => time === undefined)) return 'First iteration, not in the percentiles: no time recorded.';
  const each = ENDPOINTS.map(({ label }, index) => `${label} ${times[index] === undefined ? 'no answer' : ms(times[index])}`);
  return `First iteration, not in the percentiles (server ms): ${each.join('; ')}.`;
}

export function render(summary) {
  const { metrics, conditions } = summary;
  const errors = [];
  const rows = ENDPOINTS.map(({ key, label }) => {
    const server = metrics[`server_${key}`];
    const samples = server?.values.count ?? 0;
    if (!samples) {
      errors.push(`${label}: no samples`);
      return `| ${label} | 0 | – | – | ${conditions.targetMs} | no samples |`;
    }
    if (samples < conditions.iterations) errors.push(`${label}: ${samples} of ${conditions.iterations} samples`);
    const verdicts = Object.values(server.thresholds ?? {});
    if (!verdicts.length) errors.push(`${label}: no threshold was evaluated`);
    const verdict = !verdicts.length ? 'not evaluated' : verdicts.every(threshold => threshold.ok) ? 'met' : 'missed';
    const client = metrics[`client_${key}`].values['p(95)'];
    return `| ${label} | ${samples} | ${ms(server.values['p(95)'])} | ${ms(client)} | ${conditions.targetMs} | ${verdict} |`;
  });

  const failed = metrics.check_failures?.values.count ?? 0;
  if (failed) errors.push(`${failed} requests failed the check (status or Server-Timing header)`);

  const markdown = [
    '## Response time of the happy path (NFR-16)',
    '',
    '| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |',
    '|---|---|---|---|---|---|',
    ...rows,
    '',
    coldStart(summary),
    '',
    firstIteration(metrics),
    '',
    ...errors.map(error => `**Incomplete:** ${error}`),
    ...(errors.length ? [''] : []),
    `- Date: ${conditions.date}`,
    `- Image of the API (commit): ${conditions.commit || 'not read'}`,
    `- Load: one virtual user, ${conditions.iterations} iterations, ${conditions.pauseSeconds} s of pause after each, to stay under ${conditions.permitsPerMinute} requests per minute; before them, one warm-up iteration that is not sampled`,
    '- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.',
    '',
  ].join('\n');
  return { markdown, errors };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const { markdown, errors } = render(JSON.parse(readFileSync(process.argv[2], 'utf8')));
  console.log(markdown);
  for (const error of errors) console.error(`error: ${error}`);
  process.exitCode = errors.length ? 1 : 0;
}
