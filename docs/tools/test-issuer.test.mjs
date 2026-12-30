import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createPublicKey, verify } from 'node:crypto';
import { startIssuer } from './test-issuer.mjs';

const json = async url => (await fetch(url)).json();
const part = text => JSON.parse(Buffer.from(text, 'base64url'));

async function withIssuer(options, work) {
  const server = await startIssuer(options);
  try { await work(server, `http://127.0.0.1:${server.address().port}`); } finally { server.close(); server.closeAllConnections(); }
}

test('the document, the keys and a token agree', () => withIssuer({}, async (server, address) => {
  const document = await json(`${address}/.well-known/openid-configuration`);
  assert.equal(document.issuer, address);
  const { keys: [key] } = await json(document.jwks_uri);
  assert.equal('d' in key, false, 'the private key is served');

  const token = await (await fetch(`${address}/token?role=admin`)).text();
  const [head, content, signature] = token.split('.');
  assert.deepEqual(part(head), { alg: 'RS256', kid: key.kid, typ: 'JWT' });
  assert.ok(verify('sha256', Buffer.from(`${head}.${content}`), createPublicKey({ key, format: 'jwk' }), Buffer.from(signature, 'base64url')));
  const { iss, aud, roles, iat, exp, sub } = part(content);
  assert.deepEqual({ iss, aud, roles, life: exp - iat }, { iss: address, aud: 'moto-rental-api', roles: ['admin'], life: 300 });
  assert.ok(sub);
}));

test('the life of a token is a parameter, and a token may have two roles or none', () => withIssuer({ lifeSeconds: 7200 }, async (server, address) => {
  const content = async query => part((await (await fetch(`${address}/token${query}`)).text()).split('.')[1]);
  const both = await content('?role=admin&role=driver');
  assert.deepEqual([both.roles, both.exp - both.iat], [['admin', 'driver'], 7200]);
  assert.deepEqual((await content('')).roles, []);
}));

test('a token is of the person who is asked for, and of the same one when nobody is', () => withIssuer({}, async (server, address) => {
  const person = async query => part((await (await fetch(`${address}/token${query}`)).text()).split('.')[1]).sub;
  assert.equal(await person('?role=driver&sub=ana'), 'ana');
  assert.equal(await person('?role=driver'), await person('?role=admin'));
}));

test('it listens on 127.0.0.1 only', () => withIssuer({}, async server => {
  assert.equal(server.address().address, '127.0.0.1');
}));

test('the key is a new one at each start', () => withIssuer({}, (one, first) => withIssuer({}, async (two, second) => {
  assert.notEqual((await json(`${first}/keys`)).keys[0].n, (await json(`${second}/keys`)).keys[0].n);
})));
