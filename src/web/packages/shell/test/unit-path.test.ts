import { afterEach, describe, expect, it, vi } from 'vitest';
import { parseRuntimeConfig } from '../src/index.js';
import { pageAddress, siblingBase } from '../src/unit-path.js';
import { withUnitRename } from '../src/unit-rename.js';

const project = '/w/{workspace}/p/{project}';

describe('The unit in the path', () => {
  it.each([
    ['/t/acme/w/core/p/studio/items/7', '/t/acme', '/w/core/p/studio', '/items/7'],
    ['/t/acme/w/core/settings', '/t/acme', '/w/core', '/settings'],
    ['/t/acme/w/core/p/studio', '/t/acme', '/w/core/p/studio', '/'],
    ['/t/acme/items', '/t/acme', '', '/items'],
    ['/w/core/p/studio/items', '', '/w/core/p/studio', '/items'],
    ['/t/acme/w', '/t/acme', '', '/w'],
  ])('%s: tenant %j, unit %j, page %j', (path, tenantBase, unitBase, page) => {
    expect(pageAddress({ tenantPath: '/t/{tenant}', unitPaths: [project] }, path)).toEqual({
      tenantBase,
      unitBase,
      page,
    });
  });

  it('takes the format that names most levels', () => {
    const unitPaths = ['/w/{workspace}', project];

    expect(pageAddress({ unitPaths }, '/w/core/p/studio/items').unitBase).toBe('/w/core/p/studio');
  });

  it('leads to another unit on every level', () => {
    expect(siblingBase([project], '/w/core/p/studio', 1, 'website')).toBe('/w/core/p/website');
    expect(siblingBase([project], '/w/core/p/studio', 0, 'labs')).toBe('/w/labs');
  });

  it.each([project, ['w/{workspace}'], ['/{workspace}'], ['/w/{workspace}/p'], [7]])(
    'refuses the formats %j',
    (unitPaths) => {
      expect(() => parseRuntimeConfig({ apiBaseUrl: '/', unitPaths })).toThrow('unitPaths');
    },
  );
});

describe('A unit that was renamed', () => {
  const base = '/w/old-core';
  const respond = (url: string) => {
    const response = new Response();
    Object.defineProperties(response, { redirected: { value: true }, url: { value: url } });
    return Promise.resolve(response);
  };
  const call = (path: string) => new Request(`https://app.example${path}`);

  afterEach(() => {
    window.history.replaceState(null, '', '/');
  });

  it('reopens the page at its current address when the first call was redirected', async () => {
    window.history.replaceState(null, '', `${base}/items?page=2#top`);
    const open = vi.fn();
    const fetch = withUnitRename(
      base,
      true,
      () => respond('https://app.example/w/core/api/items'),
      open,
    );

    await fetch(call(`${base}/api/items`));

    expect(open).toHaveBeenCalledExactlyOnceWith('/w/core/items?page=2#top');
  });

  it('never reloads the page after the first call: the user may have typed something', async () => {
    const open = vi.fn();
    const answers = [
      () => Promise.resolve(new Response()),
      () => respond('https://app.example/w/core/api/items'),
    ];
    const fetch = withUnitRename(base, true, () => answers.shift()!(), open);

    await fetch(call(`${base}/api/items`));
    await fetch(call(`${base}/api/items`));

    expect(open).not.toHaveBeenCalled();
  });

  it('passes the body of an upload on, for its progress', async () => {
    const send = vi.fn(() => Promise.resolve(new Response()));
    const upload = { body: new Blob(['plan']), onProgress: vi.fn() };
    const request = call(`${base}/api/plans/1/content`);

    await withUnitRename(base, true, send)(request, upload);

    expect(send).toHaveBeenCalledWith(request, upload);
  });

  it('stays when the call was redirected to something else', async () => {
    const open = vi.fn();
    const fetch = withUnitRename(base, true, () => respond('https://files.example/7.pdf'), open);

    await fetch(call(`${base}/api/items/7/file`));

    expect(open).not.toHaveBeenCalled();
  });
});
