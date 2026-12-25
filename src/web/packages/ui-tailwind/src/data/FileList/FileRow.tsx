import type { ReactNode } from 'react';
import { useLocale } from 'react-aria-components';
import styles from '../data.module.css';
import { formatFileSize } from './file-size.js';

const maxExtensionLength = 4;

const extensionOf = (name: string) => (name.includes('.') ? name.split('.').pop() : '');

/** One file in a list: small image or type, name, size, and what the list adds. */
export function FileRow({
  name,
  size,
  previewUrl,
  title = name,
  children,
  actions,
  state,
  testId,
}: {
  name: string;
  size: number;
  previewUrl?: string | undefined;
  title?: ReactNode;
  children?: ReactNode;
  actions?: ReactNode;
  state?: string;
  testId?: string | undefined;
}) {
  const { locale } = useLocale();
  return (
    <li className={styles.file} data-state={state} data-testid={testId}>
      {previewUrl ? (
        <img className={styles['file__preview']} src={previewUrl} alt="" loading="lazy" />
      ) : (
        <span className={styles['file__preview']} aria-hidden="true">
          {extensionOf(name)?.slice(0, maxExtensionLength).toUpperCase()}
        </span>
      )}
      <div className={styles['file__text']}>
        <span className={styles['file__name']}>{title}</span>
        <span className={styles['file__size']}>{formatFileSize(size, locale)}</span>
        {children}
      </div>
      {actions ? <div className={styles['file__actions']}>{actions}</div> : null}
    </li>
  );
}
