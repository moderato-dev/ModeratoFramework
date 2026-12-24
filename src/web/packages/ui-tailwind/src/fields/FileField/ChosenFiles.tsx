import {
  useUiEnvironment,
  type FileFieldItem,
  type FileFieldProps,
} from '@moderato-dev/ui-contracts';
import { Button } from '../../actions/Button/Button.js';
import { FileRow } from '../../data/FileList/FileRow.js';
import dataStyles from '../../data/data.module.css';
import { VisuallyHidden } from '../../shared/VisuallyHidden.js';
import { fieldStyles as f } from '../../shared/shared.js';
import styles from '../fields.module.css';

/** The files of a `FileField`, each with its state, and one live region that tells the changes. */
export function ChosenFiles({
  label,
  files,
  onRemove,
  onRetry,
  isDisabled,
  isReadOnly,
  testId,
}: FileFieldProps) {
  const { messages } = useUiEnvironment();
  const textOf = ({ state, error }: FileFieldItem) =>
    state === 'failed' ? error : messages.file[state];
  const idOf = (part: string) => (testId ? { testId: `${testId}-${part}` } : {});

  return (
    <>
      <VisuallyHidden>
        <span role="status">
          {files.map((file) => `${file.name}: ${textOf(file) ?? ''}`).join('. ')}
        </span>
      </VisuallyHidden>
      {files.length > 0 ? (
        <ul aria-label={label} className={dataStyles.files}>
          {files.map((file) => (
            <FileRow
              key={file.id}
              name={file.name}
              size={file.size}
              previewUrl={file.previewUrl}
              state={file.state}
              {...idOf('file')}
              actions={
                isDisabled || isReadOnly ? null : (
                  <>
                    {file.canRetry && onRetry ? (
                      <Button
                        size="sm"
                        aria-label={`${messages.file.retry} ${file.name}`}
                        {...idOf('retry')}
                        onPress={() => {
                          onRetry(file.id);
                        }}
                      >
                        {messages.file.retry}
                      </Button>
                    ) : null}
                    <Button
                      size="sm"
                      variant="ghost"
                      aria-label={`${messages.file.remove} ${file.name}`}
                      {...idOf('remove')}
                      onPress={() => {
                        onRemove(file.id);
                      }}
                    >
                      {messages.file.remove}
                    </Button>
                  </>
                )
              }
            >
              <span
                className={file.state === 'failed' ? f['field__error'] : dataStyles['file__size']}
              >
                {textOf(file)}
              </span>
              {file.state === 'uploading' || file.state === 'checking' ? (
                <progress
                  className={styles['file-progress']}
                  aria-label={file.name}
                  max={100}
                  {...(file.state === 'uploading' ? { value: file.progress ?? 0 } : {})}
                />
              ) : null}
            </FileRow>
          ))}
        </ul>
      ) : null}
    </>
  );
}
