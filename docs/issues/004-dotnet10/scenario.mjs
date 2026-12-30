// Characterization (golden master) of the API: sends a fixed sequence of requests and prints status and body,
// with the values that change on every run (identifiers, timestamps) replaced by stable marks.
// Usage: node docs/issues/004-dotnet10/scenario.mjs [base URL] [address of docs/tools/test-issuer.mjs] > output.json   (the database must be empty)
import { businessDay } from './business-day.mjs';
const base = process.argv[2] || 'http://127.0.0.1:5067';
const token = async (role, person) => (await fetch(`${process.argv[3] || 'http://127.0.0.1:5068'}/token?role=${role}&sub=${person}`)).text();
// since #29 one person is one driver: "driver" is the first one, and each other sign-up has its person
const tokens = { admin: await token('admin', 'administrator'), driver: await token('driver', 'person-1') };
for (const n of [2, 3, 4, 5]) tokens['driver' + n] = await token('driver', 'person-' + n);
const ids = new Map();
const mark = v => {
  if (typeof v === 'string') {
    v = v.replace(/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi, g => { g = g.toLowerCase(); if (!ids.has(g)) ids.set(g, '<id-' + (ids.size + 1) + '>'); return ids.get(g); });
    v = v.replace(/\/[0-9a-f]{32}(\.[a-z]+)$/, '/<generated-name>$1'); // since #158 the server makes the name of a stored file
    return v.replace(/\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d+(Z|[+-]\d{2}:\d{2})?/g, '<timestamp>');
  }
  if (Array.isArray(v)) return v.map(mark);
  if (v && typeof v === 'object') return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, /^(traceId|requestId)$/i.test(k) ? '<trace>' : mark(x)]));
  return v;
};
const out = [];
const call = async (name, method, path, body, form, role = path.startsWith('/api/admin') ? 'admin' : 'driver') => {
  const init = { method, headers: role ? { Authorization: 'Bearer ' + tokens[role] } : {} };
  if (form) init.body = form; else if (body !== undefined) { init.headers['Content-Type'] = 'application/json'; init.body = JSON.stringify(body); }
  const r = await fetch(base + path, init); const text = await r.text(); let parsed;
  try { parsed = JSON.parse(text); } catch { parsed = text; }
  out.push({ step: name, request: method + ' ' + mark(path), status: r.status, contentType: (r.headers.get('content-type') || '').split(';')[0], body: mark(parsed) });
  return parsed;
};
const now = new Date(); // one instant for the whole run
const day = n => businessDay(now, n);
const png = new Blob([Uint8Array.from(atob('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg=='), c => c.charCodeAt(0))], { type: 'image/png' });
const file = (blob, name) => { const f = new FormData(); f.append('file', blob, name); return f; };

await call('health', 'GET', '/health', undefined, undefined, null);
// steps added by #28: who did not sign in, and who signed in with the other role
await call('sign-in: no token', 'GET', '/api/admin/motorcycles', undefined, undefined, null);
await call('sign-in: a driver at an address of the administrator', 'GET', '/api/admin/motorcycles', undefined, undefined, 'driver');
await call('sign-in: the plans, no token', 'GET', '/api/rentals/plans', undefined, undefined, null);
const m1 = await call('motorcycle: register, year 2024', 'POST', '/api/admin/motorcycles', { identifier: 'MOTO-001', year: 2024, model: 'Model A', plate: 'ABC1D23' });
const m2 = await call('motorcycle: register, year 2023', 'POST', '/api/admin/motorcycles', { identifier: 'MOTO-002', year: 2023, model: 'Model B', plate: 'XYZ9876' });
await call('motorcycle: same plate', 'POST', '/api/admin/motorcycles', { identifier: 'MOTO-003', year: 2024, model: 'Model C', plate: 'ABC1D23' });
await call('motorcycle: invalid plate', 'POST', '/api/admin/motorcycles', { identifier: 'MOTO-004', year: 2024, model: 'Model D', plate: 'TEST2024' });
await call('motorcycle: missing fields', 'POST', '/api/admin/motorcycles', { year: 2024 });
await call('motorcycle: list', 'GET', '/api/admin/motorcycles');
await call('motorcycle: filter by plate', 'GET', '/api/admin/motorcycles?plate=XYZ9876');
const id1 = m1?.data?.id, id2 = m2?.data?.id;
await call('motorcycle: get by id', 'GET', '/api/admin/motorcycles/' + id1);
await call('motorcycle: get unknown', 'GET', '/api/admin/motorcycles/11111111-1111-1111-1111-111111111111');
await call('motorcycle: change plate', 'PUT', '/api/admin/motorcycles/' + id2 + '/plate', { plate: 'DEF4G56' });
await call('motorcycle: change plate to one in use', 'PUT', '/api/admin/motorcycles/' + id2 + '/plate', { plate: 'ABC1D23' });
const d1 = await call('driver: sign up, licence A', 'POST', '/api/drivers', { name: 'Driver One', cnpj: '12345678000195', birthDate: '1990-05-15', cnhNumber: '12345678901', cnhType: 'A' });
await call('driver: sign up, licence B', 'POST', '/api/drivers', { name: 'Driver Two', cnpj: '98765432000110', birthDate: '1985-01-20', cnhNumber: '10987654321', cnhType: 'B' }, undefined, 'driver2');
await call('driver: same company number', 'POST', '/api/drivers', { name: 'Driver Three', cnpj: '12345678000195', birthDate: '1991-01-01', cnhNumber: '11122233344', cnhType: 'A' }, undefined, 'driver3');
await call('driver: under 18', 'POST', '/api/drivers', { name: 'Driver Four', cnpj: '11222333000144', birthDate: day(-365 * 10), cnhNumber: '55566677788', cnhType: 'A' }, undefined, 'driver4');
await call('driver: invalid licence type', 'POST', '/api/drivers', { name: 'Driver Five', cnpj: '22333444000155', birthDate: '1990-01-01', cnhNumber: '99988877766', cnhType: 'C' }, undefined, 'driver5');
const dr1 = d1?.data?.id;
await call('driver: get by id', 'GET', '/api/drivers/' + dr1);
await call('driver: get by identifier', 'GET', '/api/drivers/by-identifier/' + d1?.data?.identifier);
// step added by #57: no rental before the photo
await call('rental: driver with no photo', 'POST', '/api/rentals', { motorcycleId: id1, plan: 'Days7' });
await call('driver: licence photo, png', 'POST', '/api/drivers/' + dr1 + '/cnh-image', undefined, file(png, 'licence.png'));
await call('driver: licence photo, text file', 'POST', '/api/drivers/' + dr1 + '/cnh-image', undefined, file(new Blob(['not an image'], { type: 'text/plain' }), 'licence.txt'));
await call('rental: driver with licence B', 'POST', '/api/rentals', { motorcycleId: id1, plan: 'Days7', startDate: day(1) }, undefined, 'driver2');
await call('rental: invalid plan', 'POST', '/api/rentals', { motorcycleId: id1, plan: 'Days10', startDate: day(1) });
const r1 = await call('rental: create, 7 days', 'POST', '/api/rentals', { motorcycleId: id1, plan: 'Days7', startDate: day(1) });
await call('rental: same motorcycle again', 'POST', '/api/rentals', { motorcycleId: id1, plan: 'Days15', startDate: day(1) });
const rid = r1?.data?.id;
await call('rental: get by id', 'GET', '/api/rentals/' + rid);
await call('rental: list of the driver', 'GET', '/api/rentals/driver/' + dr1);
await call('return: simulate, 3 days early', 'POST', '/api/rentals/' + rid + '/simulate-return', { returnDate: day(5) });
await call('return: simulate, on the expected day', 'POST', '/api/rentals/' + rid + '/simulate-return', { returnDate: day(8) });
await call('return: simulate, 2 days late', 'POST', '/api/rentals/' + rid + '/simulate-return', { returnDate: day(10) });
await call('motorcycle: delete one with a rental', 'DELETE', '/api/admin/motorcycles/' + id1);
await call('return: process, 2 days late', 'POST', '/api/rentals/' + rid + '/return', { returnDate: day(10) });
// since #266 a date after the expected end is refused while that day is not today
await call('return: process, on the expected day', 'POST', '/api/rentals/' + rid + '/return', { returnDate: day(8) });
await call('return: process again', 'POST', '/api/rentals/' + rid + '/return', { returnDate: day(8) });
await call('motorcycle: delete one without rentals', 'DELETE', '/api/admin/motorcycles/' + id2);
// steps added by #5: the start chosen by the client is ignored, a return before the start is refused, the end date is stored
const r2 = await call('rental: create asking to start in 30 days', 'POST', '/api/rentals', { motorcycleId: id1, plan: 'Days15', startDate: day(30) });
const rid2 = r2?.data?.id;
await call('return: simulate, before the start', 'POST', '/api/rentals/' + rid2 + '/simulate-return', { returnDate: day(0) });
await call('return: process, before the start', 'POST', '/api/rentals/' + rid2 + '/return', { returnDate: day(0) });
await call('rental: still active after the refusals', 'GET', '/api/rentals/' + rid2);
await call('rental: the returned one, read again', 'GET', '/api/rentals/' + rid);
// steps added by #29: one person is one driver, who finds their registration and reaches only what is theirs
await call('driver: a second sign-up of one person', 'POST', '/api/drivers', { name: 'Driver One', cnpj: '22333444000155', birthDate: '1990-05-15', cnhNumber: '99988877766', cnhType: 'A' });
await call('driver: their own registration', 'GET', '/api/drivers/me');
await call('rental: the one of another driver', 'GET', '/api/rentals/' + rid, undefined, undefined, 'driver2');
const sw = await fetch(base + '/swagger/v1/swagger.json'); let paths = [];
try { const j = await sw.json(); paths = Object.entries(j.paths || {}).flatMap(([p, o]) => Object.keys(o).map(m => m.toUpperCase() + ' ' + p)).sort(); } catch {}
out.push({ step: 'swagger: document', status: sw.status, operations: paths });
// dates are relative to the day of the run: replace them by their distance from today
const today = day(0);
const rel = s => s.replace(/(\d{4}-\d{2}-\d{2})(T00:00:00(Z)?)?/g, (m, d) => { const n = Math.round((Date.parse(d) - Date.parse(today)) / 864e5); return Math.abs(n) < 400 ? '<today' + (n ? (n > 0 ? '+' : '') + n : '') + '>' : m; });
console.log(rel(JSON.stringify(out, null, 2)));
