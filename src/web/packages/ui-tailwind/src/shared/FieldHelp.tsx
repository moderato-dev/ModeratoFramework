import type { FieldIds } from './shared.js';
import styles from './shared.module.css';

export function FieldHelp({
  ids,
  description,
  error,
}: {
  ids: FieldIds;
  description?: string | undefined;
  error?: string | undefined;
}) {
  return (
    <>
      {description ? (
        <p id={ids.descriptionId} className={styles['field__description']}>
          {description}
        </p>
      ) : null}
      {error ? (
        <p id={ids.errorId} className={styles['field__error']}>
          {error}
        </p>
      ) : null}
    </>
  );
}
