import { readFileSync } from 'node:fs';
import { parseRuntimeConfig } from '@moderato-dev/shell';
import { resolveConfig } from 'vite';
import { describe, expect, it } from 'vitest';

describe('The dev server', () => {
  it('knows the venue addresses of the host', () => {
    const config = parseRuntimeConfig(JSON.parse(readFileSync('public/config.json', 'utf8')));
    expect(config.unitPaths).toEqual(['/v/{venue}']);
  });

  it('sends the API behind a venue address to the host, and keeps its pages', async () => {
    const { server } = await resolveConfig({}, 'serve');
    const proxied = (path: string) =>
      Object.keys(server.proxy ?? {}).some((context) =>
        context.startsWith('^') ? new RegExp(context).test(path) : path.startsWith(context),
      );
    expect(proxied('/v/city-theatre/api/catalog/halls')).toBe(true);
    expect(proxied('/v/city-theatre/admin')).toBe(false);
  });
});
