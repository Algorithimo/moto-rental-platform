// Asks the storage of the disposable stack directly, with no package: what the container of the photos holds, whether
// it has public access, and whether an account is accepted. It prints no key.
// node --env-file=<the .env of the stack> storage-check.mjs                    the account of the Compose file (STORAGE_KEY)
// ACCOUNT=... ACCOUNT_KEY=... node storage-check.mjs                          another account; exit code 1 when it is refused
import { createHmac } from 'node:crypto';

const account = process.env.ACCOUNT ?? 'motorental';
const key = process.env.ACCOUNT_KEY ?? process.env.STORAGE_KEY;
const host = process.env.STORAGE_URL ?? 'http://127.0.0.1:30000';
if (!key) throw new Error('STORAGE_KEY is missing: run with --env-file');

async function ask(query) {
  const path = `/${account}/licence-photos`;
  const headers = { 'x-ms-date': new Date().toUTCString(), 'x-ms-version': '2025-07-05' };
  const signed = Object.entries(headers).map(([name, value]) => `${name}:${value}\n`).join('');
  const resource = `/${account}${path}` + Object.entries(query).sort().map(([name, value]) => `\n${name}:${value}`).join('');
  // the verb, eleven standard headers that are empty here, then the ones of the storage and what is asked for
  const text = `GET${'\n'.repeat(12)}${signed}${resource}`;
  headers.Authorization = `SharedKey ${account}:${createHmac('sha256', Buffer.from(key, 'base64')).update(text, 'utf8').digest('base64')}`;
  return fetch(`${host}${path}?${new URLSearchParams(query)}`, { headers });
}

const properties = await ask({ restype: 'container' });
console.log(`account ${account}: ${properties.status} ${properties.headers.get('x-ms-error-code') ?? ''}`.trim());
if (!properties.ok) process.exit(1);
console.log(`public access: ${properties.headers.get('x-ms-blob-public-access') ?? 'none'}`);
const names = [...(await (await ask({ restype: 'container', comp: 'list' })).text()).matchAll(/<Name>([^<]+)<\/Name>/g)].map(m => m[1]);
console.log(`photos: ${names.length}`);
for (const name of names) console.log(name);
