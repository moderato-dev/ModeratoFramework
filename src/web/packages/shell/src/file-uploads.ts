import type { FileFieldState } from '@moderato-dev/ui-contracts';
import type { SendFileOptions, UploadStatus } from './send-file.js';

/** Why a file cannot be used: refused here, by the scan, or by a failed call (`error`). */
export type UploadProblem =
  'typeNotAllowed' | 'tooLarge' | 'empty' | 'infected' | 'scanFailed' | { error: unknown };

/** One file the user chose. */
export interface FileUpload {
  /** Only in this page; the server's ID is `fileId`. */
  id: string;
  file: File;
  state: FileFieldState;
  progress: number;
  /** Set once the file is `ready`. */
  fileId?: string;
  hasPreview: boolean;
  problem?: UploadProblem;
}

/** What the browser checks before it sends a file; the server checks again. */
export interface FileLimits {
  /** Extensions, lowercase without a dot. */
  types?: readonly string[] | undefined;
  /** Bytes. */
  maxSize?: number | undefined;
}

export interface FileUploads {
  subscribe: (listener: () => void) => () => void;
  current: () => readonly FileUpload[];
  add: (files: readonly File[], path: string, limits: FileLimits) => void;
  retry: (id: string, path: string) => void;
  remove: (id: string) => void;
  /** Forgets every file and stops what runs; the server cleans up what no action used. */
  clear: () => void;
}

function problemOf(file: File, { types, maxSize }: FileLimits): UploadProblem | undefined {
  const extension = /\.([^.]+)$/.exec(file.name)?.[1]?.toLowerCase() ?? '';
  if (types && !types.includes(extension)) {
    return 'typeNotAllowed';
  }
  if (file.size === 0) {
    return 'empty';
  }
  return maxSize !== undefined && file.size > maxSize ? 'tooLarge' : undefined;
}

/** The files of one field and their uploads, outside React: progress arrives between renders. */
export function createFileUploads(
  send: (options: SendFileOptions) => Promise<UploadStatus>,
): FileUploads {
  let uploads: readonly FileUpload[] = [];
  const running = new Map<string, AbortController>();
  const listeners = new Set<() => void>();

  const set = (next: readonly FileUpload[]) => {
    uploads = next;
    for (const listener of listeners) {
      listener();
    }
  };
  const change = (id: string, values: Partial<FileUpload>) => {
    set(uploads.map((upload) => (upload.id === id ? { ...upload, ...values } : upload)));
  };
  const stop = (id: string) => {
    running.get(id)?.abort();
    running.delete(id);
  };

  const start = async ({ id, file }: FileUpload, path: string) => {
    const controller = new AbortController();
    const { signal } = controller;
    running.set(id, controller);
    try {
      const status = await send({
        path,
        file,
        signal,
        onProgress: (progress) => {
          if (!signal.aborted) {
            change(id, { progress });
          }
        },
        onSent: () => {
          change(id, { state: 'checking' });
        },
      });
      if (status.state === 'Clean') {
        change(id, { state: 'ready', fileId: status.fileId, hasPreview: status.hasPreview });
      } else {
        const problem = status.state === 'Infected' ? 'infected' : 'scanFailed';
        change(id, { state: 'failed', problem });
      }
    } catch (error) {
      if (!signal.aborted) {
        change(id, { state: 'failed', problem: { error } });
      }
    }
  };

  return {
    subscribe: (listener) => {
      listeners.add(listener);
      return () => {
        listeners.delete(listener);
      };
    },
    current: () => uploads,
    add: (files, path, limits) => {
      const added = files.map((file): FileUpload => {
        const base = { id: crypto.randomUUID(), file, progress: 0, hasPreview: false };
        const problem = problemOf(file, limits);
        return problem ? { ...base, state: 'failed', problem } : { ...base, state: 'uploading' };
      });
      set([...uploads, ...added]);
      for (const upload of added) {
        if (upload.state === 'uploading') {
          void start(upload, path);
        }
      }
    },
    retry: (id, path) => {
      const failed = uploads.find((upload) => upload.id === id && canRetry(upload));
      if (failed) {
        change(id, { state: 'uploading', progress: 0 });
        void start(failed, path);
      }
    },
    remove: (id) => {
      stop(id);
      set(uploads.filter((upload) => upload.id !== id));
    },
    clear: () => {
      for (const id of [...running.keys()]) {
        stop(id);
      }
      if (uploads.length > 0) {
        set([]);
      }
    },
  };
}

/** Whether the same file can still succeed: after a failed call or a scan without an answer. */
export const canRetry = ({ state, problem }: FileUpload): boolean =>
  state === 'failed' && (typeof problem === 'object' || problem === 'scanFailed');

/** What the form keeps per file: its ID once it is ready, else `''`, so the form's schema can refuse it. */
export const fileIdsOf = (uploads: readonly FileUpload[]): string[] =>
  uploads.map((upload) => (upload.state === 'ready' ? (upload.fileId ?? '') : ''));
