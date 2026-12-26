import { describe, expect, it, vi } from 'vitest';
import { loadRuntimeConfig, parseRuntimeConfig, RuntimeConfigError } from '../src/config.js';

describe('Runtime config', () => {
  it('applies defaults to what config.json leaves out', () => {
    expect(parseRuntimeConfig({ apiBaseUrl: '/api' })).toEqual({
      apiBaseUrl: '/api',
      bffBaseUrl: '',
    });
  });

  it('reads an empty config.json as same-origin API and BFF', () => {
    expect(parseRuntimeConfig({})).toEqual({ apiBaseUrl: '/', bffBaseUrl: '' });
  });

  it('keeps app-specific settings and trims a trailing slash from the BFF url', () => {
    expect(
      parseRuntimeConfig({ apiBaseUrl: '/api', bffBaseUrl: 'https://app.example/', support: 'x' }),
    ).toMatchObject({
      bffBaseUrl: 'https://app.example',
      support: 'x',
    });
  });

  it('names every problem at once', () => {
    expect(() => parseRuntimeConfig({ apiBaseUrl: '', bffBaseUrl: 3 })).toThrow(
      'Invalid config.json: apiBaseUrl must be a non-empty string; bffBaseUrl must be a string.',
    );
  });

  it('rejects anything but an object', () => {
    expect(() => parseRuntimeConfig([])).toThrow(RuntimeConfigError);
  });

  it('is loaded without the HTTP cache', async () => {
    const fetch = vi.fn(() => Promise.resolve(Response.json({ apiBaseUrl: '/api' })));
    await expect(loadRuntimeConfig('/config.json', fetch)).resolves.toMatchObject({
      apiBaseUrl: '/api',
    });
    expect(fetch).toHaveBeenCalledWith(
      '/config.json',
      expect.objectContaining({ cache: 'no-store' }),
    );
  });

  it('fails clearly when config.json is missing', async () => {
    await expect(
      loadRuntimeConfig('/config.json', () => Promise.resolve(new Response(null, { status: 404 }))),
    ).rejects.toThrow('Could not load /config.json: HTTP 404.');
  });
});
