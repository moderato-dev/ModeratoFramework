import { useUiEnvironment, type FileListProps } from '@moderato-dev/ui-contracts';
import { Button } from '../../actions/Button/Button.js';
import styles from '../data.module.css';
import { FileRow } from './FileRow.js';

export function FileList({ label, files, onRemove, testId }: FileListProps) {
  const { messages } = useUiEnvironment();
  const rowId = (part: string) => (testId ? `${testId}-${part}` : undefined);
  return (
    <ul aria-label={label} className={styles.files} data-testid={testId}>
      {files.map(({ id, name, size, downloadUrl, previewUrl }) => (
        <FileRow
          key={id}
          name={name}
          size={size}
          previewUrl={previewUrl}
          testId={rowId('file')}
          title={
            <a
              className={styles['file__link']}
              href={downloadUrl}
              download={name}
              data-testid={rowId('download')}
            >
              {name}
            </a>
          }
          actions={
            onRemove ? (
              <Button
                size="sm"
                variant="ghost"
                aria-label={`${messages.file.remove} ${name}`}
                {...(testId ? { testId: `${testId}-remove` } : {})}
                onPress={() => {
                  onRemove(id);
                }}
              >
                {messages.file.remove}
              </Button>
            ) : null
          }
        />
      ))}
    </ul>
  );
}
