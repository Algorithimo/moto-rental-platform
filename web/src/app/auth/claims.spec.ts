import { nameIn, rolesIn } from './claims';
import { token } from './testing';

describe('claims', () => {
  it('reads the name, also with accents, and the roles', () => {
    expect(nameIn(token({ name: 'João Conceição ÿ?>', preferred_username: 'joao@example.test' }))).toBe('João Conceição ÿ?>');
    expect(nameIn(token({ preferred_username: 'joao@example.test' }))).toBe('joao@example.test');
    expect(rolesIn(token({ roles: ['driver', 'admin'] }))).toEqual(['driver', 'admin']);
  });

  it.each([
    ['none', token({ sub: '1' })],
    ['one that is not of the application', token({ roles: ['offline_access'] })],
    ['a text and not a list', token({ roles: 'admin' })],
    ['a content that is not an object', token(null as unknown as object)],
    ['a content that cannot be read', 'a.b.c'],
    ['an empty text', ''],
  ])('gives no role for a token with none, or that cannot be read: %s', (_, value) => {
    expect(rolesIn(value)).toEqual([]);
  });
});
