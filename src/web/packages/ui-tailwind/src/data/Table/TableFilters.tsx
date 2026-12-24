import { useUiEnvironment } from '@moderato-dev/ui-contracts';
import { useRef, type ReactNode } from 'react';
import styles from '../data.module.css';
import { Button } from '../../actions/Button/Button.js';

export interface TableFiltersProps {
  children: ReactNode;
  onClear: (() => void) | undefined;
  testId: string | undefined;
}

const firstField = 'input:not([type="hidden"]), select, textarea, button';

/** The filter fields above a table and, while a filter is active, the button that clears them. */
export function TableFilters({ children, onClear, testId }: TableFiltersProps) {
  const { messages } = useUiEnvironment();
  const bar = useRef<HTMLDivElement>(null);
  return (
    <div ref={bar} role="group" aria-label={messages.table.filters} className={styles.filters}>
      {children}
      {onClear ? (
        <Button
          variant="ghost"
          {...(testId === undefined ? {} : { testId: `${testId}-clear-filters` })}
          onPress={() => {
            onClear();
            // The button goes away: the focus must not go with it.
            bar.current?.querySelector<HTMLElement>(firstField)?.focus();
          }}
        >
          {messages.table.clearFilters}
        </Button>
      ) : null}
    </div>
  );
}
