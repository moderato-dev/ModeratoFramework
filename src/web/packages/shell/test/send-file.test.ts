import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sendFile, type FileSender } from '../src/send-file.js';

const file = new File(['concert'], 'concert.mp4');
const location = 'https://storage.example/uploads/1';

function setup(storage: Response) {
  const fetch = vi.fn((url: string) =>
    Promise.resolve(
      url === '/upload'
        ? { fileId: '1', location, headers: { 'x-ms-blob-type': 'BlockBlob' } }
        : { fileId: '1', state: url.endsWith('complete') ? 'Scanning' : 'Clean' },
    ),
  );
  const transport = vi.fn<FileSender['transport']>((_, upload) => {
    upload?.onProgress(4);
    return Promise.resolve(storage);
  });
  const options = {
    path: '/upload',
    file,
    signal: new AbortController().signal,
    onProgress: vi.fn(),
    onSent: vi.fn(),
  };
  const sender = { fetch: fetch as unknown as FileSender['fetch'], transport };
  return { fetch, transport, options, send: () => sendFile(sender, options) };
}

describe('A file that goes straight to the storage', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });
  afterEach(() => {
    vi.useRealTimers();
  });

  it('is sent with the signed headers and without cookies, then the app checks it', async () => {
    const { fetch, transport, options, send } = setup(new Response(null, { status: 201 }));
    const sent = send();
    await vi.runAllTimersAsync();

    await expect(sent).resolves.toMatchObject({ state: 'Clean' });
    const [request, upload] = transport.mock.calls[0]!;
    expect(request.url).toBe(location);
    expect(request.method).toBe('PUT');
    expect(request.credentials).toBe('omit');
    expect(request.headers.get('x-ms-blob-type')).toBe('BlockBlob');
    expect(request.headers.has('X-CSRF')).toBe(false);
    expect(upload?.body).toBe(file);
    expect(options.onProgress).toHaveBeenCalledWith(57);
    expect(options.onSent).toHaveBeenCalledOnce();
    expect(fetch.mock.calls.map(([url]) => url)).toEqual([
      '/upload',
      '/upload/1/complete',
      '/upload/1',
    ]);
  });

  it('fails when the storage refuses it, and the app is not told it is complete', async () => {
    const { fetch, send } = setup(new Response('<Error/>', { status: 403 }));
    await expect(send()).rejects.toMatchObject({ status: 403, kind: 'server' });
    expect(fetch).toHaveBeenCalledOnce();
  });
});
