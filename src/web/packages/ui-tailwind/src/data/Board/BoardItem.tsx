import { useUiEnvironment, type BoardCard } from '@moderato-dev/ui-contracts';
import { Button, GridListItem } from 'react-aria-components';
import { cx } from '../../shared/shared.js';
import styles from '../data.module.css';
import { useBoard } from './board-context.js';

export function BoardItem({ card }: { card: BoardCard }) {
  const { messages } = useUiEnvironment();
  const { isMovable, canOpen, latest, testId: boardTestId } = useBoard();
  const testId = boardTestId && `${boardTestId}-${card.id}`;
  return (
    <GridListItem
      id={card.id}
      textValue={card.label}
      className={cx(
        styles['board__card'],
        isMovable && styles['board__card--movable'],
        canOpen && styles['board__card--opens'],
      )}
      data-testid={testId}
    >
      <div className={styles['board__card-text']}>
        <span className={styles['board__card-label']}>{card.label}</span>
        {card.detail === undefined ? null : (
          <span className={styles['board__card-detail']}>{card.detail}</span>
        )}
      </div>
      {isMovable ? (
        <div className={styles['board__card-actions']}>
          <Button
            slot="drag"
            className={styles['board__button'] ?? ''}
            data-testid={testId && `${testId}-drag`}
          >
            <span aria-hidden="true">⠿</span>
          </Button>
          <Button
            aria-label={messages.board.move(card.label)}
            aria-haspopup="menu"
            className={styles['board__button'] ?? ''}
            onPress={({ target }) => {
              latest.current.openMenu(card.id, target);
            }}
            data-testid={testId && `${testId}-menu`}
          >
            <span aria-hidden="true">⋯</span>
          </Button>
        </div>
      ) : null}
    </GridListItem>
  );
}
