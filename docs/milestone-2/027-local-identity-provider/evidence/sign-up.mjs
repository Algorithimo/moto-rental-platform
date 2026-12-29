// A person creates an account in the page of Keycloak, as the front end and Swagger will send them, in the copy of local-copy.sh.
// Prints the roles and the subject of the token, never the token. Run: node sign-up.mjs
import { createHash, randomBytes } from 'node:crypto';
const realm = 'http://localhost:28180/realms/moto-rental', back = 'http://localhost:8080/swagger/oauth2-redirect.html';
const password = randomBytes(12).toString('hex'), mail = `new.${Date.now()}@example.test`, jar = new Map();
async function browse(url, form) {
  for (;;) {
    const r = await fetch(url, { redirect: 'manual', method: form ? 'POST' : 'GET', body: form && new URLSearchParams(form), headers: { cookie: [...jar].map(c => c.join('=')).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [, k, v] = c.match(/^([^=]*)=([^;]*)/); jar.set(k, v); }
    const next = r.headers.get('location');
    if (!next) return { url, html: await r.text() };
    url = new URL(next, url).href; form = undefined;
    if (url.startsWith(back)) return { url };
  }
}
const link = (html, pattern) => { const m = html.match(pattern); if (!m) throw new Error(`not in the page: ${pattern}`); return m[1].replaceAll('&amp;', '&'); };
const verifier = randomBytes(32).toString('base64url'), client = { client_id: 'moto-rental-web', redirect_uri: back };
const login = await browse(`${realm}/protocol/openid-connect/auth?${new URLSearchParams({ ...client, response_type: 'code', scope: 'openid', code_challenge_method: 'S256', code_challenge: createHash('sha256').update(verifier).digest('base64url') })}`);
const form = await browse(new URL(link(login.html, /href="([^"]*login-actions\/registration[^"]*)"/), login.url).href);
const end = await browse(link(form.html, /<form[^>]*\saction="([^"]+)"/), { username: mail, email: mail, firstName: 'New', lastName: 'Person', password, 'password-confirm': password });
const code = new URL(end.url).searchParams.get('code');
if (!code) throw new Error('the flow ended with no code');
const answer = await fetch(`${realm}/protocol/openid-connect/token`, { method: 'POST', headers: { origin: 'http://localhost:4200' }, body: new URLSearchParams({ grant_type: 'authorization_code', ...client, code, code_verifier: verifier }) });
const c = JSON.parse(Buffer.from((await answer.json()).access_token.split('.')[1], 'base64url'));
console.log(`a new person signed up, back at the address of Swagger: roles ${JSON.stringify(c.roles)}, aud ${JSON.stringify(c.aud)}; origin allowed to the front end: ${answer.headers.get('access-control-allow-origin')}`);
process.exit(JSON.stringify(c.roles) === '["driver"]' ? 0 : 1);
