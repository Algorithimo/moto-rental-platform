// The other side of the webhook, for the check of #67 on the Compose stack (receiver.yml, stack.sh).
// It computes the signature by itself, from the text of ADR 0012 and not from the code of the simulator.
// POST /payments          a delivery: one line in the log, never with a secret or a signature
// PUT  /answers [500,...] the next answers, in order; then 204
// GET  /deliveries        what arrived since the last PUT /answers
import { createHmac, timingSafeEqual } from 'node:crypto';
import { createServer } from 'node:http';

const key = Buffer.from(process.env.RECEIVER_SECRET.slice('whsec_'.length), 'base64');
let answers = [];
let deliveries = [];
let last;

const read = async (request) => {
  const parts = [];
  for await (const part of request) parts.push(part);
  return Buffer.concat(parts);
};

function check(headers, body) {
  const id = headers['webhook-id'], time = headers['webhook-timestamp'];
  const wanted = Buffer.from(`v1,${createHmac('sha256', key).update(`${id}.${time}.`).update(body).digest('base64')}`);
  const sent = Buffer.from(headers['webhook-signature'] ?? '');
  const now = Date.now();
  const delivery = {
    id,
    signature: sent.length === wanted.length && timingSafeEqual(sent, wanted) ? 'good' : 'bad',
    age: Math.round(now / 1000 - Number(time)),
    waited: last ? Math.round((now - last) / 100) / 10 : null,
    body: JSON.parse(body),
  };
  last = now;
  return delivery;
}

createServer(async (request, response) => {
  const body = await read(request);
  const reply = (status, value) => { response.writeHead(status, { 'content-type': 'application/json' }); response.end(value && JSON.stringify(value)); };
  if (request.method === 'POST' && request.url === '/payments') {
    const delivery = check(request.headers, body);
    delivery.answered = answers.shift() ?? 204;
    deliveries.push(delivery);
    console.log(`delivery ${deliveries.length}: ${delivery.id}, signature ${delivery.signature}, signed ${delivery.age} s ago, ${delivery.waited ?? '-'} s after the one before, answered ${delivery.answered}`);
    return reply(delivery.answered);
  }
  if (request.method === 'PUT' && request.url === '/answers') { answers = JSON.parse(body); deliveries = []; last = undefined; return reply(200, answers); }
  if (request.method === 'GET' && request.url === '/deliveries') return reply(200, deliveries);
  return reply(404);
}).listen(9000);
process.on('SIGTERM', () => process.exit(0));
