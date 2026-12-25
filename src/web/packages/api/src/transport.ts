const httpNoContent = 204;
const httpResetContent = 205;
const httpNotModified = 304;

/** A body whose progress is shown. */
export interface ApiUpload {
  body: Blob;
  onProgress: (sentBytes: number) => void;
}

/** How a request is sent: `fetch`, or with progress when `upload` is there. A wrapper passes `upload` on. */
export type ApiTransport = (request: Request, upload?: ApiUpload) => Promise<Response>;

const withoutBody: readonly number[] = [httpNoContent, httpResetContent, httpNotModified];

function responseOf(xhr: XMLHttpRequest): Response {
  const headers = new Headers();
  for (const line of xhr
    .getAllResponseHeaders()
    .trim()
    .split(/[\r\n]+/)) {
    const colon = line.indexOf(':');
    if (colon > 0) {
      headers.append(line.slice(0, colon), line.slice(colon + 1).trim());
    }
  }
  const body = withoutBody.includes(xhr.status) ? null : xhr.responseText;
  return new Response(body, { status: xhr.status, headers });
}

/** `fetch`, that also tells how much of `upload.body` is sent: `XMLHttpRequest`, as `fetch` cannot tell. */
export const fetchWithProgress: ApiTransport = (request, upload) =>
  upload ? sendWithProgress(request, upload) : globalThis.fetch(request);

function sendWithProgress(request: Request, { body, onProgress }: ApiUpload): Promise<Response> {
  return new Promise((resolve, reject) => {
    const { signal } = request;
    const stopped = () => new DOMException('The upload was stopped.', 'AbortError');
    if (signal.aborted) {
      reject(stopped());
      return;
    }

    const xhr = new XMLHttpRequest();
    const stop = () => {
      xhr.abort();
    };
    xhr.open(request.method, request.url);
    request.headers.forEach((value, name) => {
      xhr.setRequestHeader(name, value);
    });
    xhr.withCredentials = request.credentials === 'include';
    xhr.upload.onprogress = (event) => {
      onProgress(event.loaded);
    };
    xhr.onload = () => {
      resolve(responseOf(xhr));
    };
    xhr.onerror = () => {
      reject(new TypeError('Network error'));
    };
    xhr.onabort = () => {
      reject(stopped());
    };
    xhr.onloadend = () => {
      signal.removeEventListener('abort', stop);
    };
    signal.addEventListener('abort', stop);
    xhr.send(body);
  });
}
