import { useUiEnvironment } from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';
import styles from '../data.module.css';
import { Spinner } from '../../feedback/Spinner/Spinner.js';

interface TableEmptyProps {
  isLoading: boolean | undefined;
  children: ReactNode;
}

export function TableEmpty({ isLoading, children }: TableEmptyProps) {
  const { messages } = useUiEnvironment();
  return (
    <div className={styles['table__empty']}>
      {isLoading ? <Spinner label={messages.table.loading} /> : children}
    </div>
  );
}
