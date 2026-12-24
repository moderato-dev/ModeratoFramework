import type { FileFieldProps } from '@moderato-dev/ui-contracts';
import { FileField } from '@moderato-dev/ui-contracts/components';
import { useFileUploads } from './use-file-uploads.js';

/** A `FileField` that uploads by itself; what it does with the files is its own business. */
export type UploadFieldProps = Omit<
  FileFieldProps,
  'files' | 'onSelect' | 'onRemove' | 'onRetry' | 'allowsMultiple'
> & {
  /** Where the module mapped the upload: `getStartEventsFloorplanUploadUrl(id)` of the API client. */
  path: string;
};

export interface FileUploadFieldProps extends UploadFieldProps {
  /** `null`: no file; `''`: not ready or refused; else the file ID for the action. */
  value: string | null;
  onChange: (value: string | null) => void;
}

/**
 * One file in a form: uploads it (`MapFileUpload`), shows progress and virus check, and gives its ID to the form.
 * `<FileUploadField label={…} path={…} types={['pdf']} maxSize={…} {...bindField<string | null>(field)} />`
 */
export function FileUploadField({ value, onChange, path, ...field }: FileUploadFieldProps) {
  const uploads = useFileUploads({
    path,
    types: field.types,
    maxSize: field.maxSize,
    allowsMultiple: false,
    fileIds: value === null ? [] : [value],
    onChange: (ids) => {
      onChange(ids[0] ?? null);
    },
  });
  return <FileField {...field} {...uploads} />;
}
