// An open page for stack.sh: the WebSocket of Node, which puts the token in the address as a browser does.
// The token comes by the standard input. node page.mjs listen <url> <file> [origin] | node page.mjs status <url> [origin]
import { randomBytes } from 'node:crypto';
import { appendFileSync, readFileSync } from 'node:fs';
import { request } from 'node:http';

const [what, url, ...rest] = process.argv.slice(2);
const token = readFileSync(0, 'utf8').trim();
const address = token ? `${url}?access_token=${token}` : url;
const END = '\u001e';

if (what === 'listen') {
  const [file, origin] = rest;
  const tell = (line) => appendFileSync(file, `${line}\n`);
  const socket = new WebSocket(address.replace('http', 'ws'), origin ? { headers: { origin } } : undefined);
  socket.onopen = () => socket.send(JSON.stringify({ protocol: 'json', version: 1 }) + END);
  socket.onmessage = ({ data }) => {
    for (const text of data.split(END).filter(Boolean)) {
      const message = JSON.parse(text);
      if (text === '{}') tell('open');
      else if (message.type === 1) tell(`${message.target} ${JSON.stringify(message.arguments[0])}`);
    }
  };
  socket.onclose = ({ code }) => tell(`closed ${code}`);
} else {
  // The status of the answer, which the WebSocket of a browser does not tell
  const [origin] = rest;
  const asked = request(address.replace('ws:', 'http:'), {
    headers: { connection: 'Upgrade', upgrade: 'websocket', 'sec-websocket-version': '13', 'sec-websocket-key': randomBytes(16).toString('base64'), ...(origin && { origin }) },
  });
  asked.on('upgrade', (_, socket) => { console.log(101); socket.destroy(); });
  asked.on('response', (answer) => { console.log(answer.statusCode); answer.resume(); });
  asked.end();
}
