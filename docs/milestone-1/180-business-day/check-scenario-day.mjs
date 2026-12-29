// Proves the date function of the characterization at instants on each side of the boundaries, whatever the machine.
// Usage: node docs/milestone-1/180-business-day/check-scenario-day.mjs [time zone of the machine]   (exit code 1 on a difference)
import { businessDay } from '../../issues/004-dotnet10/business-day.mjs';

if (process.argv[2]) process.env.TZ = process.argv[2];

const inUtc = instant => new Date(instant).toISOString().slice(0, 10);
const cases = [
  ['20:59 of Brasilia', '2026-12-24T23:59:00Z', 0, '2026-12-24'],
  ['21:01 of Brasilia', '2026-12-25T00:01:00Z', 0, '2026-12-24'],
  ['23:59 of Brasilia', '2026-12-25T02:59:00Z', 0, '2026-12-24'],
  ['00:00 of Brasilia', '2026-12-25T03:00:00Z', 0, '2026-12-25'],
  ['21:01, 8 days later', '2026-12-25T00:01:00Z', 8, '2027-01-01'],
  ['21:01, the day before', '2026-12-25T00:01:00Z', -1, '2026-12-23'],
];
let wrong = 0;
console.log(`time zone of this process: ${Intl.DateTimeFormat().resolvedOptions().timeZone}`);
for (const [name, instant, n, expected] of cases) {
  const day = businessDay(new Date(instant), n);
  if (day !== expected) wrong++;
  console.log(`${day === expected ? 'ok   ' : 'WRONG'} ${name.padEnd(22)} ${instant} -> ${day}   (the day of UTC, used before: ${inUtc(instant)})`);
}
console.log(`${cases.length} cases, ${wrong} wrong`);
process.exit(wrong ? 1 : 0);
