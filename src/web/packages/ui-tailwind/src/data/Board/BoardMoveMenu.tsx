import {
  useUiEnvironment,
  type BoardCard,
  type BoardColumn,
  type BoardMove,
  type BoardRow,
} from '@moderato-dev/ui-contracts';
import { Header, Menu, MenuItem, MenuSection, Popover } from 'react-aria-components';
import overlayStyles from '../../overlays/overlays.module.css';
import { isInPlace, isSamePlace, moveTo, type BoardPlace } from './board-cards.js';

interface Choice {
  id: string;
  label: string;
  move: BoardMove;
}

/** One menu for all cards: with hundreds of cards, a menu for each would make the board slow. */
export function BoardMoveMenu({
  card,
  cards,
  button,
  columns,
  rows,
  mayMove,
  onMove,
  onClose,
  testId,
}: {
  card: BoardCard;
  cards: readonly BoardCard[];
  button: Element;
  columns: readonly BoardColumn[];
  rows: readonly BoardRow[] | undefined;
  mayMove: (move: BoardMove) => boolean;
  onMove: (move: BoardMove) => void;
  onClose: () => void;
  testId: string | undefined;
}) {
  const { messages } = useUiEnvironment();
  const place: BoardPlace = { columnId: card.columnId, rowId: rows ? (card.rowId ?? null) : null };
  const index = cards
    .filter((other) => isInPlace(other, place))
    .findIndex(({ id }) => id === card.id);
  const toEnd = (to: BoardPlace): BoardMove => moveTo(cards, card.id, to, cards.length);
  const sections: { id: string; title?: string; choices: Choice[] }[] = [
    {
      id: 'place',
      choices: [
        {
          id: 'up',
          label: messages.board.moveUp,
          move: moveTo(cards, card.id, place, Math.max(index - 1, 0)),
        },
        {
          id: 'down',
          label: messages.board.moveDown,
          move: moveTo(cards, card.id, place, index + 1),
        },
      ],
    },
    {
      id: 'columns',
      title: messages.board.toColumn,
      choices: columns
        .filter(({ id }) => id !== place.columnId)
        .map(({ id, label }) => ({
          id: `column-${id}`,
          label,
          move: toEnd({ ...place, columnId: id }),
        })),
    },
    {
      id: 'rows',
      title: messages.board.toRow,
      choices: (rows ?? [])
        .filter(({ id }) => id !== place.rowId)
        .map(({ id, label }) => ({ id: `row-${id}`, label, move: toEnd({ ...place, rowId: id }) })),
    },
  ];
  return (
    <Popover
      triggerRef={{ current: button }}
      isOpen
      onOpenChange={onClose}
      className={overlayStyles['menu-popover'] ?? ''}
    >
      <Menu
        aria-label={messages.board.move(card.label)}
        // eslint-disable-next-line jsx-a11y/no-autofocus -- the focus goes into a menu that opens
        autoFocus="first"
        onClose={onClose}
        className={overlayStyles.menu ?? ''}
      >
        {sections
          .filter(({ choices }) => choices.length > 0)
          .map(({ id, title, choices }) => (
            <MenuSection
              key={id}
              {...(title ? {} : { 'aria-label': messages.board.move(card.label) })}
            >
              {title ? <Header className={overlayStyles['menu__title']}>{title}</Header> : null}
              {choices.map((choice) => (
                <MenuItem
                  key={choice.id}
                  id={choice.id}
                  className={overlayStyles['menu__item'] ?? ''}
                  isDisabled={isSamePlace(cards, choice.move) || !mayMove(choice.move)}
                  onAction={() => {
                    onMove(choice.move);
                  }}
                  data-testid={testId && `${testId}-move-${choice.id}`}
                >
                  {choice.label}
                </MenuItem>
              ))}
            </MenuSection>
          ))}
      </Menu>
    </Popover>
  );
}
