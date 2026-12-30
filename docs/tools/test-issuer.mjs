// A test identity provider for the scripts that start the API with no Keycloak (#28). It gives a token to whoever asks,
// so it listens on this machine only, makes its key at each start, and is never an image or a service.
// usage: node docs/tools/test-issuer.mjs [port, 0 for a free one] [life of a token in seconds, 300]
//   the API:   Authentication__Issuer=http://127.0.0.1:<port> Authentication__RequireHttpsMetadata=false
//   a token:   curl -s "http://127.0.0.1:<port>/token?role=admin&role=driver"      (always the same person)
//              curl -s "http://127.0.0.1:<port>/token?role=driver&sub=person-2"     (another person: one is one driver, #29)
import { createServer } from 'node:http';
import { once } from 'node:events';
import { generateKeyPairSync, randomUUID, sign } from 'node:crypto';
import { pathToFileURL } from 'node:url';

export async function startIssuer({ port = 0, lifeSeconds = 300 } = {}) {
  const { publicKey, privateKey } = generateKeyPairSync('rsa', { modulusLength: 2048 });
  const kid = randomUUID(), person = randomUUID();
  const encoded = value => Buffer.from(JSON.stringify(value)).toString('base64url');
  const server = createServer((request, response) => {
    const issuer = `http://127.0.0.1:${server.address().port}`;
    const { pathname, searchParams } = new URL(request.url, issuer);
    const answer = {
      '/.well-known/openid-configuration': () => JSON.stringify({ issuer, jwks_uri: `${issuer}/keys` }),
      '/keys': () => JSON.stringify({ keys: [{ ...publicKey.export({ format: 'jwk' }), kid, use: 'sig', alg: 'RS256' }] }),
      '/token': () => {
        const now = Math.floor(Date.now() / 1000);
        const text = `${encoded({ alg: 'RS256', kid, typ: 'JWT' })}.${encoded({ iss: issuer, aud: 'moto-rental-api', sub: searchParams.get('sub') ?? person, roles: searchParams.getAll('role'), iat: now, exp: now + lifeSeconds })}`;
        return `${text}.${sign('sha256', Buffer.from(text), privateKey).toString('base64url')}`;
      },
    }[pathname];
    response.writeHead(answer ? 200 : 404).end(answer?.());
  }).listen(port, '127.0.0.1');
  await once(server, 'listening');
  return server;
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const server = await startIssuer({ port: Number(process.argv[2] ?? 0), lifeSeconds: Number(process.argv[3] ?? 300) });
  console.log(`http://127.0.0.1:${server.address().port}`);
}
