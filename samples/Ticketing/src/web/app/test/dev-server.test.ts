import { resolveConfig } from 'vite';
import { describe, expect, it } from 'vitest';

describe('The dev server', () => {
  const proxied = async (path: string) => {
    const { server } = await resolveConfig({}, 'serve');
    return Object.keys(server.proxy ?? {}).some((context) =>
      context.startsWith('^') ? new RegExp(context).test(path) : path.startsWith(context),
    );
  };

  it('gets the tenant and venue addresses from the host, not from a file of its own', async () => {
    expect(await proxied('/config.json')).toBe(true);
  });

  it('sends the API behind a venue address to the host, and keeps its pages', async () => {
    expect(await proxied('/v/city-theatre/api/catalog/halls')).toBe(true);
    expect(await proxied('/v/city-theatre/admin')).toBe(false);
  });
});
