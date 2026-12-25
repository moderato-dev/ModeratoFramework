import { ApiProblem, isApiProblem, type ApiFetch, type ApiTransport } from '@moderato-dev/api';

const percentDone = 100;
const backoffFactor = 1.5;

/** What `GET <path>/{fileId}` of `MapFileUpload` answers, as far as the browser needs it. */
export interface UploadStatus {
  fileId: string;
  state: 'Pending' | 'Scanning' | 'Clean' | 'Infected' | 'ScanFailed';
  hasPreview: boolean;
}

interface StartedUpload {
  fileId: string;
  location: string | null;
  headers: Record<string, string>;
}

export interface SendFileOptions {
  /** Where the module mapped the upload. */
  path: string;
  file: File;
  signal: AbortSignal;
  /** From 0 to 100. */
  onProgress: (percentage: number) => void;
  /** All bytes are in; the scan begins. */
  onSent: () => void;
}

/** How a file is sent; `fetch` for the API, `transport` for a signed link of the storage. */
export interface FileSender {
  fetch: ApiFetch;
  transport: ApiTransport;
}

const firstWait = 1000;
const longestWait = 10_000;

const wait = (milliseconds: number, signal: AbortSignal) =>
  new Promise<void>((resolve, reject) => {
    const stop = () => {
      clearTimeout(timer);
      reject(new DOMException('The upload was stopped.', 'AbortError'));
    };
    const timer = setTimeout(() => {
      signal.removeEventListener('abort', stop);
      resolve();
    }, milliseconds);
    signal.addEventListener('abort', stop, { once: true });
  });

// The scan goes on without the browser: a lost connection or an ended session only delays the answer.
const isPassing = (error: unknown) =>
  isApiProblem(error) && ['network', 'server', 'unauthorized'].includes(error.kind);

/** Starts the upload, sends the bytes and waits for the verdict of the scan (ADR-0059). */
export async function sendFile(
  { fetch, transport }: FileSender,
  { path, file, signal, onProgress, onSent }: SendFileOptions,
): Promise<UploadStatus> {
  const showProgress = (sent: number) => {
    onProgress(
      file.size === 0
        ? percentDone
        : Math.min(percentDone, Math.round((sent / file.size) * percentDone)),
    );
  };
  const started = await fetch<StartedUpload>(path, {
    method: 'POST',
    body: JSON.stringify({ fileName: file.name, size: file.size }),
    signal,
  });
  const upload = `${path}/${started.fileId}`;
  let status: UploadStatus;
  if (started.location === null) {
    status = await fetch<UploadStatus>(`${upload}/content`, {
      method: 'PUT',
      body: file,
      signal,
      onUploadProgress: showProgress,
    });
  } else {
    await sendToStorage(transport, started.location, started.headers, file, signal, showProgress);
    status = await fetch<UploadStatus>(`${upload}/complete`, { method: 'POST', signal });
  }

  onSent();
  for (
    let pause = firstWait;
    status.state === 'Pending' || status.state === 'Scanning';
    pause = Math.min(pause * backoffFactor, longestWait)
  ) {
    await wait(pause, signal);
    try {
      status = await fetch<UploadStatus>(upload, { signal });
    } catch (error) {
      if (!isPassing(error)) {
        throw error;
      }
    }
  }
  return status;
}

async function sendToStorage(
  transport: ApiTransport,
  location: string,
  headers: Record<string, string>,
  file: File,
  signal: AbortSignal,
  onProgress: (sent: number) => void,
): Promise<void> {
  // Never cookies: the link is the permission, and the storage is another site.
  const request = new Request(location, { method: 'PUT', headers, credentials: 'omit', signal });
  let response: Response;
  try {
    response = await transport(request, { body: file, onProgress });
  } catch (error) {
    if (signal.aborted) {
      throw error;
    }
    throw ApiProblem.network(error);
  }
  if (!response.ok) {
    throw ApiProblem.from(response.status, undefined, response);
  }
}
