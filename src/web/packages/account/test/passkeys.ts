import { vi, type Mock } from 'vitest';

type Ask = (options: object) => Promise<object>;

// A browser with passkeys; jsdom has none.
export function stubPasskeys(): { get: Mock<Ask>; create: Mock<Ask> } {
  const parse = (options: unknown) => options;
  vi.stubGlobal('PublicKeyCredential', {
    parseRequestOptionsFromJSON: parse,
    parseCreationOptionsFromJSON: parse,
  });
  const get = vi.fn<Ask>().mockResolvedValue({ id: 'known' });
  const create = vi.fn<Ask>().mockResolvedValue({ id: 'made' });
  Object.defineProperty(navigator, 'credentials', { value: { get, create }, configurable: true });
  return { get, create };
}
