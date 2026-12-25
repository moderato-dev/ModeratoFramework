import { fetchWithProgress } from '@moderato-dev/api';
import { useMessageKeyFormatter } from '@moderato-dev/i18n';
import type { FileFieldItem, FileFieldProps } from '@moderato-dev/ui-contracts';
import { useEffect, useRef, useState, useSyncExternalStore } from 'react';
import { apiUrl, appFetch } from './api.js';
import { useShell } from './context.js';
import {
  canRetry,
  createFileUploads,
  fileIdsOf,
  type FileLimits,
  type FileUpload,
} from './file-uploads.js';
import { describeError } from './describe-error.js';
import { sendFile } from './send-file.js';

export interface UseFileUploadsOptions extends FileLimits {
  path: string;
  allowsMultiple: boolean;
  /** What the form holds now; empty again after a reset. */
  fileIds: readonly string[];
  onChange: (fileIds: string[]) => void;
}

type FileFieldBinding = Pick<
  FileFieldProps,
  'files' | 'onSelect' | 'onRemove' | 'onRetry' | 'allowsMultiple'
>;

const createUploads = () =>
  createFileUploads((options) =>
    sendFile({ fetch: appFetch, transport: fetchWithProgress }, options),
  );

/** Uploads what the user chooses in a `FileField` and reports the IDs of the files. */
export function useFileUploads({
  path,
  types,
  maxSize,
  allowsMultiple,
  fileIds,
  onChange,
}: UseFileUploadsOptions): FileFieldBinding {
  const { messages } = useShell();
  const formatKey = useMessageKeyFormatter();
  const [store] = useState(createUploads);
  const uploads = useSyncExternalStore(store.subscribe, store.current);
  const reported = useRef<readonly string[]>([]);
  const onChangeRef = useRef(onChange);
  // An OpenAPI path can end with the slash of its route.
  const base = path.replace(/\/$/, '');
  const isEmpty = fileIds.length === 0;

  useEffect(() => {
    onChangeRef.current = onChange;
  }, [onChange]);

  useEffect(() => {
    const unsubscribe = store.subscribe(() => {
      const next = fileIdsOf(store.current());
      if (next.join() !== reported.current.join() || next.length !== reported.current.length) {
        reported.current = next;
        onChangeRef.current(next);
      }
    });
    return () => {
      unsubscribe();
      store.clear();
    };
  }, [store]);

  // Emptied from outside: the form was reset.
  useEffect(() => {
    if (isEmpty && reported.current.length > 0) {
      reported.current = [];
      store.clear();
    }
  }, [isEmpty, store]);

  const textOf = ({ problem }: FileUpload) =>
    typeof problem === 'object'
      ? describeError(problem.error, messages, formatKey)
      : problem && messages.file[problem];

  const itemOf = (upload: FileUpload): FileFieldItem => {
    const error = upload.state === 'failed' ? textOf(upload) : undefined;
    return {
      id: upload.id,
      name: upload.file.name,
      size: upload.file.size,
      state: upload.state,
      progress: upload.progress,
      canRetry: canRetry(upload),
      ...(error === undefined ? {} : { error }),
      ...(upload.hasPreview && upload.fileId
        ? { previewUrl: apiUrl(`${base}/${upload.fileId}/preview`) }
        : {}),
    };
  };

  return {
    files: uploads.map(itemOf),
    allowsMultiple,
    onSelect: (files) => {
      if (!allowsMultiple) {
        store.clear();
      }
      store.add(files, base, { types, maxSize });
    },
    onRemove: store.remove,
    onRetry: (id) => {
      store.retry(id, base);
    },
  };
}
