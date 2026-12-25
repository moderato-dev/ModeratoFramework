import { useUiEnvironment, type BoardColumn } from '@moderato-dev/ui-contracts';
import styles from '../data.module.css';

export function BoardColumnHeader({ column, count }: { column: BoardColumn; count: number }) {
  const { messages } = useUiEnvironment();
  return (
    <div className={styles['board__column']}>
      <span className={styles['board__label']} title={column.label}>
        {column.label}
      </span>
      <span className={styles['board__detail']}>{messages.board.cards(count)}</span>
      {column.detail === undefined ? null : (
        <span className={styles['board__detail']}>{column.detail}</span>
      )}
    </div>
  );
}
