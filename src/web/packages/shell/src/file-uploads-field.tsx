import { FileField } from '@moderato-dev/ui-contracts/components';
import type { UploadFieldProps } from './file-upload-field.js';
import { useFileUploads } from './use-file-uploads.js';

export interface FileUploadsFieldProps extends UploadFieldProps {
  /** One entry per file: its ID for the action, or `''` while it is not ready or refused. */
  value: readonly string[];
  onChange: (value: string[]) => void;
}

/** More files in a form: `FileUploadField` for a list of file IDs. */
export function FileUploadsField({ value, onChange, path, ...field }: FileUploadsFieldProps) {
  const uploads = useFileUploads({
    path,
    types: field.types,
    maxSize: field.maxSize,
    allowsMultiple: true,
    fileIds: value,
    onChange,
  });
  return <FileField {...field} {...uploads} />;
}
