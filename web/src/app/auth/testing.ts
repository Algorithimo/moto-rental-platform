/** A token with this content, for the tests. It is built when the test runs: none is written in a file. */
export function token(claims: object): string {
  return [{ alg: 'none' }, claims, 'signature'].map((part) => base64Url(JSON.stringify(part))).join('.');
}

function base64Url(text: string): string {
  return btoa(String.fromCharCode(...new TextEncoder().encode(text)))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '');
}
