import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createApiFetch } from '../src/index.js';

class FakeXhr {
  static last: FakeXhr;
  upload: { onprogress?: (event: { loaded: number }) => void } = {};
  onload?: () => void;
  onerror?: () => void;
  onabort?: () => void;
  onloadend?: () => void;
  status = 0;
  responseText = '';
  withCredentials = false;
  sent: unknown;
  readonly headers = new Headers();

  constructor() {
    FakeXhr.last = this;
  }

  open = vi.fn();
  setRequestHeader = (name: string, value: string) => {
    this.headers.set(name, value);
  };
  getAllResponseHeaders = () => 'content-type: application/json\r\nmoderato-app-version: 7\r\n';
  send = (body: unknown) => {
    this.sent = body;
  };
  abort = () => {
    this.onabort?.();
  };
  answer(status: number, body: string) {
    this.status = status;
    this.responseText = body;
    this.onload?.();
    this.onloadend?.();
  }
}

const file = new File(['%PDF-plan'], 'plan.pdf');
const apiFetch = createApiFetch({ baseUrl: 'https://app.test' });

const upload = (onUploadProgress: (sent: number) => void, signal?: AbortSignal) =>
  apiFetch('/plan', { method: 'PUT', body: file, onUploadProgress, ...(signal ? { signal } : {}) });

describe('A call with upload progress', () => {
  beforeEach(() => {
    vi.stubGlobal('XMLHttpRequest', FakeXhr);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('tells how much is sent and gives the answer, with the headers of every call', async () => {
    const progress = vi.fn();
    const call = upload(progress);

    FakeXhr.last.upload.onprogress?.({ loaded: 4 });
    FakeXhr.last.answer(200, '{"state":"Scanning"}');

    await expect(call).resolves.toEqual({ state: 'Scanning' });
    expect(progress).toHaveBeenCalledWith(4);
    expect(FakeXhr.last.open).toHaveBeenCalledWith('PUT', 'https://app.test/plan');
    expect(FakeXhr.last.headers.get('X-CSRF')).toBe('1');
    expect(FakeXhr.last.sent).toBe(file);
  });

  it('fails with the problem of the server', async () => {
    const call = upload(vi.fn());
    FakeXhr.last.answer(400, '{"status":400,"code":"files.content-mismatch"}');
    await expect(call).rejects.toMatchObject({ code: 'files.content-mismatch' });
  });

  it('fails as a network problem without an answer', async () => {
    const call = upload(vi.fn());
    FakeXhr.last.onerror?.();
    await expect(call).rejects.toMatchObject({ kind: 'network' });
  });

  it('stops when the caller aborts, which is no problem of the network', async () => {
    const controller = new AbortController();
    const call = upload(vi.fn(), controller.signal);
    controller.abort();
    await expect(call).rejects.toMatchObject({ name: 'AbortError' });
  });
});
