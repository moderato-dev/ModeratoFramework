import { useUiEnvironment, type BoardRow } from '@moderato-dev/ui-contracts';
import styles from '../data.module.css';

export function BoardRowHeader({
  row,
  count,
  isFolded,
  onToggle,
  testId,
}: {
  row: BoardRow;
  count: number;
  isFolded: boolean;
  onToggle: () => void;
  testId: string | undefined;
}) {
  const { messages } = useUiEnvironment();
  return (
    <div className={styles['board__row']}>
      <div className={styles['board__row-name']}>
        <button
          type="button"
          className={styles['board__fold']}
          aria-expanded={!isFolded}
          onClick={onToggle}
          data-row={row.id}
          data-testid={testId}
        >
          <span aria-hidden="true">{isFolded ? '▸' : '▾'}</span>
          <span className={styles['board__label']}>{row.label}</span>
        </button>
        <span className={styles['board__detail']}>{messages.board.cards(count)}</span>
        {row.detail === undefined ? null : (
          <span className={styles['board__detail']}>{row.detail}</span>
        )}
      </div>
    </div>
  );
}
