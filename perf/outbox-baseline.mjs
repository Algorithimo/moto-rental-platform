// Numbers of the outbox baseline (issue #195). perf/outbox-baseline.sh collects the raw files and calls:
//   node perf/outbox-baseline.mjs build <folder of raw files> <data.json>   joins them into one file
//   node perf/outbox-baseline.mjs report <data.json>                        writes the report in Markdown
// Exit code of "report" is 1 when a check fails.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

/** Nearest rank: the smallest value that has at least that share of the list at or below it. */
export function percentile(values, share) {
  if (!values.length) throw new Error('no values to take a percentile of');
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.max(0, Math.ceil((share / 100) * sorted.length) - 1)];
}

const three = values => (values.length ? [50, 95, 100].map(share => Math.round(percentile(values, share))).join(' / ') : '–');

function checks(part) {
  const count = wrong => part.events.filter(wrong).length;
  const found = [];
  const add = (number, text) => { if (number) found.push(`${part.name}: ${number} ${text}`); };
  if (!part.events.length) found.push(`${part.name}: no events`);
  add(part.failed, 'registrations not answered 201');
  add(part.dropped, 'registrations not sent by k6 at the wanted rate');
  if (part.accepted !== part.events.length) found.push(`${part.name}: ${part.accepted} registrations accepted and ${part.events.length} events`);
  add(count(event => event.sentMs === null), 'events not sent');
  add(count(event => event.attempts !== 1), 'events not tried exactly once');
  add(count(event => event.published !== 1), 'events not published exactly once');
  add(count(event => event.notifications !== 1), 'events without exactly one notification');
  return found;
}

export function render({ conditions, parts, orphanNotifications, idle }) {
  const errors = parts.flatMap(checks);
  if (!parts.length) errors.push('no parts');
  if (orphanNotifications) errors.push(`${orphanNotifications} notifications of no event`);
  if (!idle.statements || !idle.rounds) errors.push('idle: no statement of the polling was seen in the log of the database');

  const rows = parts.map(part => {
    const sent = part.events.filter(event => event.sentMs !== null).map(event => event.sentMs);
    const notified = part.events.filter(event => event.notifiedMs !== null).map(event => event.notifiedMs);
    const drain = part.drainMs === null ? '–' : (part.drainMs / 1000).toFixed(2);
    return `| ${part.name} | ${part.load} | ${part.events.length} | ${three(sent)} | ${three(notified)} | ${part.largestWaiting} | ${part.largestAgeSeconds} | ${drain} |`;
  });
  const total = parts.reduce((sum, part) => sum + part.events.length, 0);

  const markdown = [
    '## Outbox under a small load',
    '',
    '| Part | Load | Events | Until sent (ms): median / p95 / largest | Until notified (ms): median / p95 / largest | Largest waiting | Largest age (s) | Line empty after the last registration (s) |',
    '|---|---|---|---|---|---|---|---|',
    ...rows,
    '',
    `Idle: the database logged ${idle.statements} statements of the worker, ${idle.rounds} rounds of polling, in ${idle.seconds} s with no load.`,
    '',
    errors.length ? errors.map(error => `**Check failed:** ${error}`).join('\n') : `Checks: ${total} events, each tried once, published once and with one stored notification.`,
    '',
    'Conditions:',
    '',
    ...Object.entries(conditions).map(([name, value]) => `- ${name}: ${value}`),
    '',
  ].join('\n');
  return { markdown, errors };
}

/** Joins what the script collected: k6 per part, the rows of the database, the log of the worker, the idle count. */
export function build(folder) {
  const read = name => readFileSync(join(folder, name), 'utf8');
  const json = name => JSON.parse(read(name));
  const published = new Map();
  for (const [, id] of read('worker.log').matchAll(/Message published: \S+ with Id ([0-9a-f-]{36})/g)) {
    published.set(id, (published.get(id) ?? 0) + 1);
  }
  const rows = json('events.json');
  const parts = json('parts.json').map(({ key, name, load }) => {
    const k6 = existsSync(join(folder, `k6-${key}.json`)) ? json(`k6-${key}.json`) : {};
    const own = rows.filter(row => row.part === key);
    const latest = values => (values.length ? Math.max(...values) : null);
    const lastSent = latest(own.filter(row => row.sentAt !== null).map(row => row.sentAt));
    const lastOccurred = latest(own.map(row => row.occurredAt));
    return {
      name,
      load,
      accepted: k6.accepted ?? 0,
      failed: k6.failed ?? 0,
      dropped: k6.dropped ?? 0,
      largestWaiting: k6.largestWaiting ?? 'not read',
      largestAgeSeconds: k6.largestAgeSeconds ?? 'not read',
      // only the burst: in a steady part the line empties all the time
      drainMs: key === 'burst' && lastSent !== null ? lastSent - lastOccurred : null,
      events: own.map(row => ({
        sentMs: row.sentAt === null ? null : row.sentAt - row.occurredAt,
        notifiedMs: row.notifiedAt === null ? null : row.notifiedAt - row.occurredAt,
        attempts: row.attempts,
        published: published.get(row.id) ?? 0,
        notifications: row.notifications,
      })),
    };
  });
  return { conditions: json('conditions.json'), parts, orphanNotifications: json('orphans.json'), idle: json('idle.json') };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const [command, input, output] = process.argv.slice(2);
  if (command === 'build') {
    writeFileSync(output, `${JSON.stringify(build(input))}\n`);
  } else if (command === 'report') {
    const { markdown, errors } = render(JSON.parse(readFileSync(input, 'utf8')));
    console.log(markdown);
    for (const error of errors) console.error(`error: ${error}`);
    process.exitCode = errors.length ? 1 : 0;
  } else {
    console.error('usage: node perf/outbox-baseline.mjs build <folder> <data.json> | report <data.json>');
    process.exitCode = 2;
  }
}
